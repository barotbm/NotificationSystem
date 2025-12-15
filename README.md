# High-Scale Notification & Reminder System (.NET 8)

A production-grade notification delivery system designed to handle millions of users with at-least-once delivery guarantees, built with reliability and scalability patterns.

## 🏗️ Architecture

### System Components

```
┌─────────────────┐      ┌──────────────────┐      ┌─────────────────┐
│  Notification   │─────▶│  Azure Service   │─────▶│  Email Worker   │
│      API        │      │      Bus         │      │                 │
└─────────────────┘      │  (Message Queue) │      └─────────────────┘
                         │                  │      
┌─────────────────┐      │   ┌──────────┐   │      ┌─────────────────┐
│   Scheduler     │─────▶│   │  Email   │   │─────▶│   SMS Worker    │
│    Service      │      │   │   SMS    │   │      │                 │
└─────────────────┘      │   │   Push   │   │      └─────────────────┘
                         │   └──────────┘   │      
                         └──────────────────┘      ┌─────────────────┐
                                                   │  Push Worker    │
                                                   │                 │
                                                   └─────────────────┘
```

### Project Structure

```
NotificationSystem/
├── src/
│   ├── NotificationSystem.Domain/          # Core entities & interfaces
│   │   ├── Entities/                       # Notification, DeliveryAttempt, etc.
│   │   └── Interfaces/                     # IEmailProvider, IMessageQueue, etc.
│   ├── NotificationSystem.Application/     # Business logic & use cases
│   │   ├── DTOs/                          # Request/Response models
│   │   └── UseCases/                      # CreateNotification, ProcessNotification
│   ├── NotificationSystem.Infrastructure/  # External services implementation
│   │   ├── Providers/                     # SendGrid, Twilio, Firebase
│   │   ├── Services/                      # Redis, ServiceBus, CircuitBreaker
│   │   └── Repositories/                  # Database access
│   ├── NotificationSystem.Api/            # REST API (ASP.NET Core)
│   ├── NotificationSystem.Scheduler/      # Background scheduler worker
│   ├── NotificationSystem.Workers/        # Channel-specific workers
│   └── NotificationSystem.Shared/         # Constants, extensions
└── tests/                                 # Unit & integration tests
```

## 🎯 Key Features & Patterns

### 1. **At-Least-Once Delivery**
- Messages queued to Azure Service Bus with persistence
- Auto-retry on transient failures
- Dead-letter queue for poison messages after max retries

### 2. **Idempotency Enforcement**
- Redis-based idempotency keys prevent duplicate processing
- Even with at-least-once delivery, process only once
- 24-hour TTL for automatic cleanup

### 3. **Exponential Backoff with Jitter**
```csharp
// Formula: min(max_delay, base * 2^attempt) + random_jitter
// Attempts: 2s → 4s → 8s → 16s → 32s → 60s (capped)
```
- Prevents thundering herd problem
- Spreads retry load over time

### 4. **Circuit Breaker Pattern**
- Protects against cascading failures
- States: Closed → Open → Half-Open
- Per-provider circuit breakers (SendGrid, Twilio, Firebase)

### 5. **Rate Limiting**
```csharp
// Sliding window algorithm in Redis
// Per-user: 10 emails/min, 5 SMS/min, 20 push/min
// Per-provider: SendGrid 100/s, Twilio 50/s, Firebase 200/s
```

### 6. **Separate Queues Per Channel**
- `notifications-email` → Email workers
- `notifications-sms` → SMS workers
- `notifications-push` → Push workers
- **Benefits**: Isolation, independent scaling, failure containment

### 7. **Structured Logging with CorrelationId**
```csharp
// Every request gets a CorrelationId for distributed tracing
_logger.LogInformation(
    "Processing notification. NotificationId: {NotificationId}, CorrelationId: {CorrelationId}",
    notification.Id, correlationId);
```

## 🚀 Getting Started

### Prerequisites
- .NET 8 SDK
- Docker (for Redis and Azure Service Bus emulator)
- PostgreSQL or SQL Server (for persistence)

### Configuration

Update `appsettings.json` in each project:

```json
{
  "Azure": {
    "ServiceBus": {
      "ConnectionString": "YOUR_SERVICE_BUS_CONNECTION_STRING"
    }
  },
  "Redis": {
    "ConnectionString": "localhost:6379"
  },
  "Database": {
    "ConnectionString": "YOUR_DATABASE_CONNECTION_STRING"
  }
}
```

### Running Locally

#### 1. Start Infrastructure (Docker)
```bash
# Redis
docker run -d -p 6379:6379 redis:latest

# Azure Service Bus (Emulator - requires Windows/WSL)
# Or use Azure Service Bus in cloud for testing
```

#### 2. Start API
```bash
cd src/NotificationSystem.Api
dotnet run
```
Access Swagger UI at: `https://localhost:5001/swagger`

#### 3. Start Scheduler
```bash
cd src/NotificationSystem.Scheduler
dotnet run
```

#### 4. Start Workers
```bash
cd src/NotificationSystem.Workers
dotnet run
```

### API Usage

#### Create Notification
```bash
POST /api/notifications
Content-Type: application/json
X-Idempotency-Key: order_12345

{
  "userId": "user_123",
  "channel": 1,  // 1=Email, 2=SMS, 3=Push
  "recipient": "user@example.com",
  "subject": "Order Confirmation",
  "body": "Your order #12345 has been confirmed!",
  "idempotencyKey": "order_12345",
  "scheduledAt": "2025-12-15T10:00:00Z"
}
```

#### Response
```json
{
  "notificationId": "3fa85f64-5717-4562-b3fc-2c963f66afa6",
  "status": 1,  // 1=Pending
  "message": "Notification queued successfully"
}
```

## 🔧 Reliability Patterns Explained

### Retry Strategy
```
Attempt 1: Immediate
Attempt 2: ~2s delay
Attempt 3: ~4s delay
Attempt 4: ~8s delay
Attempt 5: ~16s delay
After 5 failures: Move to Dead Letter Queue
```

**Tradeoffs:**
- ✅ Handles transient failures (network, rate limits, temporary outages)
- ✅ Exponential backoff reduces load during outages
- ❌ Permanent failures retry unnecessarily (mitigated by DLQ)
- ❌ Maximum delay impacts user experience (mitigated by circuit breaker)

### Circuit Breaker
```
Closed (Normal) 
  ↓ (5 consecutive failures)
Open (Fail Fast)
  ↓ (30s timeout)
Half-Open (Test Recovery)
  ↓ (2 successes)
Closed (Recovered)
```

**Tradeoffs:**
- ✅ Prevents cascading failures
- ✅ Fast failure improves user experience
- ✅ Automatic recovery detection
- ❌ Might open prematurely during brief issues
- ❌ All requests fail during open state

### Idempotency
**Why Redis?**
- Fast lookups (< 1ms typical)
- Automatic TTL for cleanup
- Distributed consistency

**Tradeoffs:**
- ✅ Prevents duplicate sends
- ✅ Client can safely retry API calls
- ❌ Redis is a single point of failure (use Redis Cluster)
- ❌ Memory cost (~1KB per key × millions)

### Separate Queues
**Why not one queue?**
- ✅ **Isolation**: Email provider down doesn't block SMS
- ✅ **Independent scaling**: Scale email workers without SMS
- ✅ **Priority**: Can prioritize critical channels (SMS > Email)
- ❌ More queues to monitor and manage
- ❌ Higher infrastructure cost

## 📊 Database Schema (SQL)

```sql
-- Notifications table
CREATE TABLE Notifications (
    Id UUID PRIMARY KEY,
    UserId VARCHAR(100) NOT NULL,
    Channel INT NOT NULL,  -- 1=Email, 2=SMS, 3=Push
    Recipient VARCHAR(255) NOT NULL,
    Subject VARCHAR(500),
    Body TEXT NOT NULL,
    Metadata JSONB,
    IdempotencyKey VARCHAR(255) NOT NULL UNIQUE,
    ScheduledAt TIMESTAMP NOT NULL,
    SentAt TIMESTAMP,
    Status INT NOT NULL,  -- 1=Pending, 2=Sent, 3=Failed, 4=DeadLettered
    ErrorMessage TEXT,
    CorrelationId VARCHAR(100) NOT NULL,
    RetryCount INT DEFAULT 0,
    CreatedAt TIMESTAMP NOT NULL DEFAULT NOW(),
    UpdatedAt TIMESTAMP NOT NULL DEFAULT NOW()
);

CREATE INDEX IX_Notifications_Status_ScheduledAt ON Notifications(Status, ScheduledAt);
CREATE INDEX IX_Notifications_UserId ON Notifications(UserId);
CREATE INDEX IX_Notifications_CorrelationId ON Notifications(CorrelationId);

-- Delivery Attempts table (for observability)
CREATE TABLE DeliveryAttempts (
    Id UUID PRIMARY KEY,
    NotificationId UUID NOT NULL REFERENCES Notifications(Id),
    AttemptNumber INT NOT NULL,
    AttemptedAt TIMESTAMP NOT NULL,
    IsSuccess BOOLEAN NOT NULL,
    ErrorMessage TEXT,
    ProviderId VARCHAR(100) NOT NULL,
    ResponseTimeMs INT NOT NULL,
    CorrelationId VARCHAR(100) NOT NULL
);

CREATE INDEX IX_DeliveryAttempts_NotificationId ON DeliveryAttempts(NotificationId);
```

## 🔍 Monitoring & Observability

### Key Metrics to Track

1. **Delivery Success Rate**
   - `successful_deliveries / total_deliveries` per channel
   - Alert if < 95%

2. **Processing Latency**
   - Time from queue → delivery
   - P50, P95, P99 latencies
   - Alert if P95 > 10s

3. **Circuit Breaker State**
   - Track open/closed transitions
   - Alert on provider-specific failures

4. **Queue Depth**
   - Monitor pending messages per queue
   - Alert if growing unbounded

5. **Dead Letter Queue Size**
   - Indicates systemic issues
   - Alert if > 100 messages

### Log Queries (Example - Application Insights/CloudWatch)

```kusto
// Find all notifications for a user
traces
| where customDimensions.UserId == "user_123"
| project timestamp, message, customDimensions.NotificationId, customDimensions.Status

// Find failed deliveries
traces
| where message contains "failed"
| where customDimensions.NotificationId != ""
| summarize count() by ProviderId, ErrorMessage
```

## 🧪 Testing Strategy

### Unit Tests
- Domain logic (retry calculation, exponential backoff)
- Use case orchestration
- Provider error mapping

### Integration Tests
- API endpoints with in-memory queue
- Worker message processing
- Idempotency verification

### Load Tests
- Simulate 10,000 notifications/second
- Verify queue doesn't overflow
- Check circuit breaker triggers correctly

## 📈 Scaling Considerations

### Horizontal Scaling
```
# Scale workers independently
kubectl scale deployment email-worker --replicas=10
kubectl scale deployment sms-worker --replicas=5
kubectl scale deployment push-worker --replicas=15
```

### Database Optimization
- Partition by date (monthly/quarterly)
- Archive old notifications (> 90 days)
- Use read replicas for analytics

### Redis Optimization
- Use Redis Cluster for high availability
- Separate instances for idempotency vs rate limiting
- Monitor memory usage, evict old keys

## 🔒 Security Considerations

1. **API Keys in Secrets Manager** (Azure Key Vault, AWS Secrets Manager)
2. **TLS for all external communication**
3. **Rate limiting at API gateway level**
4. **Input validation** (email format, phone numbers)
5. **RBAC** for admin operations (view DLQ, reset circuits)

## 📚 Production Checklist

- [ ] Configure connection strings (Service Bus, Redis, Database)
- [ ] Set up provider API keys (SendGrid, Twilio, Firebase)
- [ ] Configure monitoring & alerting
- [ ] Set up log aggregation (ELK, Splunk, Application Insights)
- [ ] Configure auto-scaling policies
- [ ] Test disaster recovery (Redis failover, queue failure)
- [ ] Document runbooks (circuit breaker reset, DLQ processing)
- [ ] Set up backup & retention policies
- [ ] Configure health checks for Kubernetes/load balancer
- [ ] Implement provider fallback (primary SendGrid → fallback AWS SES)

## 🤝 Contributing

This is a reference implementation. To adapt for production:

1. Replace pseudo-implementations with real provider SDKs
2. Implement actual database repository (Dapper/EF Core)
3. Add comprehensive error handling and validation
4. Implement authentication & authorization
5. Add OpenTelemetry for distributed tracing
6. Configure provider-specific options (SMTP settings, API versions)

## 📄 License

MIT License - Free to use and modify for your projects.

## 📞 Support

For questions about patterns and design decisions, refer to inline code comments which explain tradeoffs and alternatives.

---

**Built with ❤️ for production reliability**
