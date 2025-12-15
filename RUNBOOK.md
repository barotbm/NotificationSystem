# Notification System - Runbook

## Service Health Checks

### Check API Health
```bash
curl https://your-api-domain/health
# Expected: { "status": "healthy", "timestamp": "..." }
```

### Check Workers Status
```bash
# View running pods (Kubernetes)
kubectl get pods -n notification-system

# Check logs
kubectl logs -f deployment/email-worker -n notification-system
kubectl logs -f deployment/sms-worker -n notification-system
kubectl logs -f deployment/push-worker -n notification-system
```

### Check Queue Depth
```bash
# Azure Service Bus
az servicebus queue show \
  --resource-group <resource-group> \
  --namespace-name <namespace> \
  --name notifications-email \
  --query "messageCount"
```

## Common Issues & Solutions

### Issue: High Dead Letter Queue Count

**Symptoms:**
- DLQ has > 100 messages
- Notifications failing permanently

**Diagnosis:**
```bash
# View DLQ messages
az servicebus queue show \
  --name notifications-email-dlq \
  --query "messageCount"
  
# Peek messages
az servicebus queue peek --queue-name notifications-email-dlq --count 10
```

**Root Causes:**
1. **Invalid recipients** (malformed emails, inactive device tokens)
2. **Provider API changes** (breaking changes)
3. **Configuration issues** (wrong API keys)

**Resolution:**
1. Investigate error messages in logs:
   ```kusto
   traces
   | where message contains "failed permanently"
   | summarize count() by ErrorMessage
   | order by count_ desc
   ```

2. For invalid recipients: Update validation logic
3. For provider issues: Check provider status page, update SDK
4. **Reprocess manually** (if issue is fixed):
   ```csharp
   // Move messages back to main queue for retry
   // Use Service Bus Explorer or custom tool
   ```

---

### Issue: Circuit Breaker Open for Provider

**Symptoms:**
- All notifications failing fast for a channel
- Logs show "Circuit breaker is OPEN"

**Diagnosis:**
```bash
# Check circuit state via API or internal endpoint
curl https://your-api-domain/internal/circuit-breakers

# Check provider status
# SendGrid: https://status.sendgrid.com/
# Twilio: https://status.twilio.com/
```

**Root Causes:**
1. Provider outage
2. Rate limit exceeded
3. Invalid credentials

**Resolution:**
1. **Wait for auto-recovery** (30s default)
2. **Manual reset** (if provider is healthy):
   ```csharp
   // Via API or admin tool
   POST /internal/circuit-breakers/email/reset
   ```
3. **Check credentials**:
   ```bash
   # Verify API keys in configuration
   az keyvault secret show --name SendGridApiKey --vault-name <vault>
   ```

---

### Issue: Queue Growing Unbounded

**Symptoms:**
- Queue depth increasing continuously
- Notifications delayed significantly

**Diagnosis:**
```bash
# Check queue metrics
az monitor metrics list \
  --resource <servicebus-resource-id> \
  --metric "ActiveMessages" \
  --interval PT1M
```

**Root Causes:**
1. Workers not processing fast enough
2. Worker crashed/stuck
3. Provider rate limiting

**Resolution:**
1. **Scale workers**:
   ```bash
   kubectl scale deployment email-worker --replicas=20
   ```

2. **Check worker logs** for errors:
   ```bash
   kubectl logs deployment/email-worker --tail=100
   ```

3. **Verify provider limits**:
   - SendGrid: 100 req/s typical
   - Twilio: 50 req/s typical
   - Check rate limit headers in logs

4. **Temporary rate increase** (if available from provider)

---

### Issue: High Latency (P95 > 10s)

**Symptoms:**
- Notifications taking > 10s to deliver
- Users complaining about delays

**Diagnosis:**
```kusto
traces
| where customDimensions.ResponseTimeMs > 10000
| summarize avg(todouble(customDimensions.ResponseTimeMs)) by ProviderId
```

**Root Causes:**
1. Provider slowness
2. Circuit breaker triggering frequently (open/close cycling)
3. Too many retries

**Resolution:**
1. **Check provider performance**:
   - View provider dashboard
   - Compare with baseline metrics

2. **Adjust circuit breaker**:
   ```csharp
   // Increase failure threshold if too sensitive
   CircuitBreakerFailureThreshold = 10 // from 5
   ```

3. **Optimize retry strategy**:
   ```csharp
   // Reduce max delay if acceptable
   MaxRetryDelaySeconds = 60 // from 300
   ```

---

### Issue: Redis Connection Failures

**Symptoms:**
- Idempotency checks failing
- Rate limiting not working
- Duplicate notifications sent

**Diagnosis:**
```bash
# Test Redis connection
redis-cli -h <redis-host> PING
# Expected: PONG

# Check Redis memory
redis-cli -h <redis-host> INFO memory
```

**Root Causes:**
1. Redis server down
2. Connection string misconfigured
3. Redis out of memory

**Resolution:**
1. **Restart Redis** (Azure Redis):
   ```bash
   az redis restart --name <redis-name> --resource-group <group>
   ```

2. **Scale Redis** (if out of memory):
   ```bash
   az redis update --name <redis-name> --sku Premium --vm-size P1
   ```

3. **Check connection string**:
   ```bash
   az keyvault secret show --name RedisConnectionString --vault-name <vault>
   ```

4. **Implement fallback**: If Redis is critical, use database for idempotency (slower but reliable)

---

### Issue: Database Deadlocks

**Symptoms:**
- Notifications stuck in "Pending" status
- Logs show "Deadlock detected"

**Diagnosis:**
```sql
-- Check for locks (SQL Server)
SELECT * FROM sys.dm_tran_locks
WHERE resource_type = 'OBJECT'

-- Check for blocking (PostgreSQL)
SELECT * FROM pg_stat_activity WHERE wait_event_type IS NOT NULL
```

**Root Causes:**
1. Concurrent updates to same notification
2. Missing indexes causing table locks
3. Long-running transactions

**Resolution:**
1. **Add optimistic locking**:
   ```csharp
   // Use version field to detect conflicts
   UPDATE Notifications 
   SET Status = @Status, Version = Version + 1
   WHERE Id = @Id AND Version = @ExpectedVersion
   ```

2. **Add missing indexes**:
   ```sql
   CREATE INDEX IX_Notifications_Status_ScheduledAt 
   ON Notifications(Status, ScheduledAt)
   ```

3. **Reduce transaction scope**: Commit frequently

---

## Monitoring Dashboards

### Key Metrics to Display

1. **Delivery Success Rate** (per channel)
   ```
   successful_deliveries / total_deliveries * 100
   ```

2. **Queue Depth** (current vs threshold)
   ```
   Active messages in queue / Max capacity * 100
   ```

3. **P95 Latency** (time from queue → delivery)
   ```
   Percentile(delivery_time, 95)
   ```

4. **Circuit Breaker State** (per provider)
   ```
   Count of open circuits
   ```

5. **Dead Letter Queue Size**
   ```
   Messages in DLQ / Total messages * 100
   ```

### Alert Thresholds

| Metric | Warning | Critical |
|--------|---------|----------|
| Success Rate | < 98% | < 95% |
| P95 Latency | > 5s | > 10s |
| Queue Depth | > 1000 | > 5000 |
| DLQ Size | > 50 | > 100 |
| Circuit Open | > 1 min | > 5 min |

---

## Emergency Procedures

### Complete System Outage

1. **Check dependencies**:
   - Azure Service Bus status
   - Redis availability
   - Database connectivity

2. **Rollback recent changes** (if any)

3. **Scale to zero if necessary**:
   ```bash
   kubectl scale deployment --all --replicas=0 -n notification-system
   ```

4. **Investigate root cause** in logs

5. **Gradual restart**:
   ```bash
   # Start one worker to test
   kubectl scale deployment email-worker --replicas=1
   
   # Monitor for 5 minutes
   
   # Scale up gradually
   kubectl scale deployment email-worker --replicas=10
   ```

### Provider Credentials Compromised

1. **Rotate API keys immediately**:
   ```bash
   # Update in Azure Key Vault
   az keyvault secret set --vault-name <vault> --name SendGridApiKey --value <new-key>
   ```

2. **Restart affected workers** to pick up new credentials

3. **Audit logs** for unauthorized usage

4. **Notify provider** of potential compromise

---

## Useful Commands

### View Logs
```bash
# Kubernetes
kubectl logs -f pod/<pod-name> -n notification-system

# Docker
docker logs -f <container-id>

# Azure App Insights
az monitor app-insights query \
  --app <app-name> \
  --analytics-query "traces | where timestamp > ago(1h)"
```

### Database Queries
```sql
-- Find stuck notifications
SELECT * FROM Notifications 
WHERE Status = 1 -- Pending
AND CreatedAt < NOW() - INTERVAL '1 hour'

-- Check retry distribution
SELECT RetryCount, COUNT(*) 
FROM Notifications 
GROUP BY RetryCount

-- Top error messages
SELECT ErrorMessage, COUNT(*) as Count
FROM Notifications
WHERE Status = 3 -- Failed
GROUP BY ErrorMessage
ORDER BY Count DESC
```

### Manual Notification Reprocessing
```bash
# Move DLQ message back to main queue
# Use Service Bus Explorer or custom script
```

---

## Maintenance Windows

### Weekly Maintenance Tasks
- [ ] Review DLQ messages, categorize errors
- [ ] Archive old notifications (> 90 days)
- [ ] Check Redis memory usage, evict old keys if needed
- [ ] Review rate limit violations, adjust if needed
- [ ] Update provider SDKs/credentials if necessary

### Monthly Maintenance Tasks
- [ ] Review and update circuit breaker thresholds
- [ ] Analyze delivery patterns, optimize send times
- [ ] Review database indexes, add missing ones
- [ ] Load test new features
- [ ] Update runbook with new learnings

---

## Contact Information

- **On-Call**: pagerduty.com/notification-system
- **Slack**: #notification-system-alerts
- **Provider Support**:
  - SendGrid: support@sendgrid.com
  - Twilio: help.twilio.com
  - Firebase: firebase.google.com/support
