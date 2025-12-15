# Quick Start Guide

## Prerequisites Checklist

- [ ] .NET 8 SDK installed
- [ ] Docker Desktop installed (for local development)
- [ ] Azure Service Bus connection string OR RabbitMQ
- [ ] Redis instance OR use Docker
- [ ] PostgreSQL OR SQL Server

## 5-Minute Local Setup

### 1. Start Infrastructure Services

```bash
# Navigate to project root
cd C:\TFS\NotificationSystem

# Start Redis and PostgreSQL with Docker Compose
docker-compose up -d

# Verify services are running
docker ps
```

### 2. Configure Connection Strings

Update `appsettings.json` in all three projects (API, Scheduler, Workers):

```json
{
  "Azure": {
    "ServiceBus": {
      "ConnectionString": "Endpoint=sb://your-namespace.servicebus.windows.net/;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=YOUR_KEY"
    }
  },
  "Redis": {
    "ConnectionString": "localhost:6379"
  },
  "Database": {
    "ConnectionString": "Host=localhost;Database=notifications;Username=notificationuser;Password=Dev_Password_123"
  }
}
```

### 3. Run the Services

**Terminal 1 - API:**
```bash
cd src\NotificationSystem.Api
dotnet run
```

**Terminal 2 - Scheduler:**
```bash
cd src\NotificationSystem.Scheduler
dotnet run
```

**Terminal 3 - Workers:**
```bash
cd src\NotificationSystem.Workers
dotnet run
```

### 4. Test with Swagger

1. Open browser: `https://localhost:5001/swagger`
2. Try the `POST /api/notifications` endpoint:

```json
{
  "userId": "user_123",
  "channel": 1,
  "recipient": "test@example.com",
  "subject": "Test Notification",
  "body": "This is a test",
  "idempotencyKey": "test-001",
  "scheduledAt": null
}
```

3. Check worker logs to see it being processed!

## Project File Structure

```
NotificationSystem/
├── src/
│   ├── NotificationSystem.Domain/
│   │   ├── Entities/
│   │   │   ├── Notification.cs              # Core notification entity
│   │   │   ├── DeliveryAttempt.cs          # Delivery tracking
│   │   │   └── IdempotencyRecord.cs        # Deduplication
│   │   └── Interfaces/
│   │       ├── IEmailProvider.cs           # Email provider abstraction
│   │       ├── ISmsProvider.cs             # SMS provider abstraction
│   │       ├── IPushProvider.cs            # Push provider abstraction
│   │       ├── IIdempotencyService.cs      # Idempotency logic
│   │       ├── IRateLimiter.cs             # Rate limiting
│   │       ├── ICircuitBreaker.cs          # Circuit breaker
│   │       └── IMessageQueue.cs            # Queue abstraction
│   │
│   ├── NotificationSystem.Application/
│   │   ├── DTOs/
│   │   │   └── NotificationDtos.cs         # Request/Response models
│   │   └── UseCases/
│   │       ├── CreateNotificationUseCase.cs    # API entry point
│   │       ├── ProcessNotificationUseCase.cs   # Worker processing
│   │       └── ScheduleNotificationsUseCase.cs # Scheduled delivery
│   │
│   ├── NotificationSystem.Infrastructure/
│   │   ├── Providers/
│   │   │   ├── SendGridEmailProvider.cs    # Email implementation
│   │   │   ├── TwilioSmsProvider.cs        # SMS implementation
│   │   │   └── FirebasePushProvider.cs     # Push implementation
│   │   ├── Services/
│   │   │   ├── RedisIdempotencyService.cs  # Redis idempotency
│   │   │   ├── RedisRateLimiter.cs         # Redis rate limiting
│   │   │   ├── CircuitBreakerService.cs    # Circuit breaker impl
│   │   │   └── AzureServiceBusQueue.cs     # Queue impl
│   │   └── Repositories/
│   │       ├── NotificationRepository.cs   # DB access
│   │       └── DeliveryAttemptRepository.cs
│   │
│   ├── NotificationSystem.Api/             # REST API
│   │   ├── Controllers/
│   │   │   └── NotificationsController.cs  # API endpoints
│   │   ├── Program.cs                      # DI configuration
│   │   └── appsettings.json
│   │
│   ├── NotificationSystem.Scheduler/       # Background scheduler
│   │   ├── SchedulerWorker.cs              # Periodic job
│   │   └── Program.cs
│   │
│   ├── NotificationSystem.Workers/         # Channel workers
│   │   ├── EmailWorker.cs                  # Email queue consumer
│   │   ├── SmsWorker.cs                    # SMS queue consumer
│   │   ├── PushWorker.cs                   # Push queue consumer
│   │   └── Program.cs
│   │
│   └── NotificationSystem.Shared/
│       ├── Constants/
│       │   └── SystemConstants.cs          # Shared constants
│       └── Extensions/
│           └── CommonExtensions.cs         # Helper methods
│
├── scripts/
│   └── init-db.sql                         # Database schema
│
├── docker-compose.yml                      # Local infrastructure
├── .gitignore
├── README.md                               # Main documentation
├── ARCHITECTURE.md                         # Design decisions
├── RUNBOOK.md                              # Operations guide
└── QUICKSTART.md                           # This file
```

## Understanding the Flow

### 1. **Creating a Notification (API)**

```
Client Request → API → CreateNotificationUseCase
    ↓
Check Idempotency (Redis)
    ↓
Save to Database
    ↓
Publish to Queue (Channel-specific)
    ↓
Return 200 OK
```

### 2. **Processing a Notification (Worker)**

```
Message from Queue → Worker → ProcessNotificationUseCase
    ↓
Check Idempotency (prevent duplicate)
    ↓
Check Rate Limit (Redis)
    ↓
Check Circuit Breaker (is provider healthy?)
    ↓
Call Provider (SendGrid/Twilio/Firebase)
    ↓
Record Delivery Attempt (database)
    ↓
On Success: Complete message
On Failure: Retry with exponential backoff
After Max Retries: Move to Dead Letter Queue
```

### 3. **Scheduled Notifications (Scheduler)**

```
Every 1 minute:
    ↓
Query Database for (ScheduledAt <= NOW AND Status = Pending)
    ↓
Publish to appropriate queues
    ↓
Workers pick up and process
```

## Key Configuration Points

### Rate Limits (in SystemConstants.cs)
```csharp
EmailPerUserPerMinute = 10
SmsPerUserPerMinute = 5
PushPerUserPerMinute = 20
```

### Retry Strategy (in ReliabilitySettings)
```csharp
MaxRetryAttempts = 5
BaseRetryDelaySeconds = 2
MaxRetryDelaySeconds = 300  // 5 minutes
```

### Circuit Breaker (in ReliabilitySettings)
```csharp
CircuitBreakerFailureThreshold = 5    // Open after 5 failures
CircuitBreakerOpenTimeoutSeconds = 30 // Test recovery after 30s
CircuitBreakerSuccessThreshold = 2    // Close after 2 successes
```

## Common Development Tasks

### Add a New Notification Channel

1. **Add enum value:**
```csharp
// In Notification.cs
public enum NotificationChannel
{
    Email = 1,
    Sms = 2,
    Push = 3,
    Webhook = 4  // <-- New channel
}
```

2. **Create provider interface & implementation:**
```csharp
// Domain/Interfaces/IWebhookProvider.cs
public interface IWebhookProvider
{
    Task<ProviderResult> SendWebhookAsync(...);
}

// Infrastructure/Providers/WebhookProvider.cs
public class WebhookProvider : IWebhookProvider { ... }
```

3. **Create worker:**
```csharp
// Workers/WebhookWorker.cs
public class WebhookWorker : BackgroundService { ... }
```

4. **Register in DI:**
```csharp
// In Program.cs of Workers
builder.Services.AddScoped<IWebhookProvider, WebhookProvider>();
builder.Services.AddHostedService<WebhookWorker>();
```

### Add Real Provider Integration

Replace pseudo-implementation:

```csharp
// FROM: Pseudo-implementation
await Task.Delay(Random.Shared.Next(50, 200), cancellationToken);
var isSuccess = Random.Shared.Next(100) < 95;

// TO: Real SendGrid API
var client = new SendGridClient(_apiKey);
var msg = MailHelper.CreateSingleEmail(from, to, subject, plainText, htmlContent);
var response = await client.SendEmailAsync(msg, cancellationToken);
var isSuccess = response.IsSuccessStatusCode;
```

### Add Database Implementation

Replace pseudo-repository:

```csharp
// Use Dapper or EF Core
public async Task<Notification?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
{
    using var connection = new NpgsqlConnection(_connectionString);
    return await connection.QuerySingleOrDefaultAsync<Notification>(
        "SELECT * FROM Notifications WHERE Id = @Id",
        new { Id = id });
}
```

## Troubleshooting

### "Connection refused" errors
- Check if Docker services are running: `docker ps`
- Check connection strings in appsettings.json

### Notifications not being processed
- Check worker logs: `docker logs <worker-container-id>`
- Verify queue has messages: Check Azure Service Bus portal
- Check circuit breaker isn't open

### Duplicate notifications being sent
- Check Redis is running: `redis-cli ping`
- Verify idempotency keys are unique per logical notification

## Next Steps

1. **Read [ARCHITECTURE.md](ARCHITECTURE.md)** for design decisions
2. **Read [RUNBOOK.md](RUNBOOK.md)** for operations guide
3. **Implement real provider integrations** (replace pseudo-code)
4. **Add comprehensive tests**
5. **Set up monitoring & alerting**
6. **Deploy to staging environment**

## Need Help?

- Check inline code comments (explain tradeoffs)
- Review [README.md](README.md) for detailed architecture
- Search for `TODO:` comments for implementation guidance
