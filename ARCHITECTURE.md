# Architecture Decision Records

## ADR-001: At-Least-Once Delivery with Idempotency

**Status:** Accepted

**Context:**
Need to ensure reliable notification delivery at scale. Must choose between at-most-once, at-least-once, or exactly-once delivery semantics.

**Decision:**
Implement at-least-once delivery using message queues with idempotency enforcement.

**Rationale:**
- **At-most-once**: Simple but can lose messages (unacceptable for notifications)
- **Exactly-once**: Theoretically impossible in distributed systems, expensive to approximate
- **At-least-once + Idempotency**: Best balance of reliability and practicality

**Consequences:**
✅ No lost messages
✅ Simpler infrastructure (no distributed transactions)
✅ Works with standard message queues
❌ Requires idempotency key management
❌ Must store idempotency records (Redis cost)

---

## ADR-002: Separate Queues Per Channel

**Status:** Accepted

**Context:**
Should we use a single queue with message routing or separate queues per notification channel?

**Decision:**
Use separate queues: `notifications-email`, `notifications-sms`, `notifications-push`

**Rationale:**
- **Isolation**: Email provider outage doesn't block SMS
- **Independent scaling**: Can scale email workers independently
- **Simpler worker logic**: No routing logic in workers
- **Performance**: Each worker type optimized for its provider

**Consequences:**
✅ Better fault isolation
✅ Easier scaling and monitoring
✅ Simpler codebase
❌ More queues to manage
❌ Higher infrastructure cost

**Alternatives Considered:**
- Single queue with message routing: Rejected due to cross-channel interference
- Topic-based pub/sub: Over-engineered for this use case

---

## ADR-003: Redis for Idempotency and Rate Limiting

**Status:** Accepted

**Context:**
Need fast, distributed state for idempotency checks and rate limiting. Options: Database, Redis, In-Memory.

**Decision:**
Use Redis for both idempotency and rate limiting.

**Rationale:**
- **Speed**: < 1ms latency typical, critical for high throughput
- **TTL support**: Automatic cleanup of old keys
- **Atomic operations**: SET NX for lock acquisition, sorted sets for rate limiting
- **Distributed**: Works across multiple API/worker instances

**Consequences:**
✅ Very fast lookups
✅ Automatic memory management (TTL)
✅ Battle-tested for this use case
❌ Additional infrastructure dependency
❌ Redis is single point of failure (mitigate with Redis Cluster)
❌ Memory cost at scale

**Alternatives Considered:**
- Database: Too slow (10-50ms latency)
- In-memory cache: Doesn't work across instances

---

## ADR-004: Circuit Breaker Per Provider

**Status:** Accepted

**Context:**
Need to prevent cascading failures when external providers (SendGrid, Twilio) experience outages.

**Decision:**
Implement circuit breaker pattern with separate circuits per provider.

**Rationale:**
- Fail fast when provider is down (better UX than timeout)
- Give provider time to recover
- Prevent overwhelming a struggling provider
- Separate circuits prevent cross-provider impact

**Consequences:**
✅ Prevents cascading failures
✅ Faster failure detection
✅ Better user experience (fail fast vs timeout)
❌ All requests fail during open circuit (acceptable tradeoff)
❌ Risk of false positives (transient issues open circuit)

**Configuration:**
- Failure threshold: 5 consecutive failures
- Timeout: 30 seconds before testing recovery
- Success threshold: 2 successes to close circuit

---

## ADR-005: Exponential Backoff with Jitter

**Status:** Accepted

**Context:**
Need retry strategy for transient failures without overwhelming providers or creating thundering herd.

**Decision:**
Use exponential backoff with random jitter: `min(max_delay, base * 2^attempt) + random(0, 0.25 * delay)`

**Rationale:**
- **Exponential**: Gives system time to recover
- **Jitter**: Prevents synchronized retries (thundering herd)
- **Cap**: Prevents unbounded delays

**Consequences:**
✅ Handles transient failures gracefully
✅ Avoids thundering herd problem
✅ Spreads retry load over time
❌ Can take several minutes for max retries
❌ User might experience delay

**Configuration:**
- Base delay: 2 seconds
- Max delay: 5 minutes
- Max attempts: 5
- Jitter factor: 25%

**Retry Timeline:**
1. Immediate
2. ~2s
3. ~4s
4. ~8s
5. ~16s
After 5: Dead Letter Queue

---

## ADR-006: Scheduler Service vs Scheduled Messages

**Status:** Accepted

**Context:**
Need to support scheduled notifications (send at specific time). Options: DB polling vs queue scheduled delivery.

**Decision:**
Use dedicated Scheduler Service that polls database and publishes to queues.

**Rationale:**
- **Flexibility**: Can reschedule, cancel, or modify before delivery
- **Visibility**: Easy to query pending scheduled notifications
- **Provider agnostic**: Works with any message queue
- **Batch efficiency**: Can publish 100s of scheduled messages at once

**Consequences:**
✅ Full control over scheduling
✅ Can modify scheduled notifications
✅ Works with any queue provider
❌ Additional service to run
❌ Polling creates database load (mitigated by indexes)

**Alternatives Considered:**
- Azure Service Bus scheduled messages: Less flexible, can't cancel
- Quartz.NET: Over-engineered for periodic polling

---

## ADR-007: Pseudo-Implementations for Reference

**Status:** Accepted

**Context:**
Should we implement full provider integrations or pseudo-implementations?

**Decision:**
Provide pseudo-implementations with clear TODOs for production code.

**Rationale:**
- Focus on reliability patterns, not provider-specific details
- Each team will have different providers (SendGrid vs AWS SES)
- Easier to understand core patterns without API noise
- Production implementation requires API keys and testing

**Consequences:**
✅ Clear architecture and patterns
✅ Easy to understand and modify
✅ Not tied to specific providers
❌ Requires implementation work before production use
❌ Can't test actual provider behavior

**Guidance:**
- Replace `// TODO:` comments with actual provider SDK calls
- Refer to provider documentation for error codes and retry logic
- Test against provider sandbox environments

---

## Future Considerations

### Multi-Region Deployment
- Deploy workers in multiple regions for lower latency
- Use geo-distributed Redis and queues
- Consider regional provider differences (email deliverability)

### Provider Fallback
- Primary SendGrid → Fallback AWS SES
- Requires provider abstraction with multiple implementations
- Circuit breaker per provider enables automatic fallback

### Analytics & ML
- Track delivery patterns to optimize send times
- Predict delivery failures based on historical data
- Personalized notification preferences

### Webhook Support
- Allow clients to receive delivery status callbacks
- Requires secure webhook endpoint and retry logic
- Store webhook URLs securely
