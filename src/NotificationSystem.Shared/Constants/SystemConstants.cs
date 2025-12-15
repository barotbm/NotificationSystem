namespace NotificationSystem.Shared.Constants;

/// <summary>
/// Queue names for different notification channels.
/// Centralized to ensure consistency across services.
/// </summary>
public static class QueueNames
{
    public const string EmailQueue = "notifications-email";
    public const string SmsQueue = "notifications-sms";
    public const string PushQueue = "notifications-push";
    
    public const string EmailDeadLetterQueue = "notifications-email-dlq";
    public const string SmsDeadLetterQueue = "notifications-sms-dlq";
    public const string PushDeadLetterQueue = "notifications-push-dlq";
}

/// <summary>
/// Configuration keys for consistent access to settings.
/// </summary>
public static class ConfigurationKeys
{
    public const string ServiceBusConnection = "Azure:ServiceBus:ConnectionString";
    public const string RedisConnection = "Redis:ConnectionString";
    public const string DatabaseConnection = "Database:ConnectionString";
    
    public const string SendGridApiKey = "Providers:SendGrid:ApiKey";
    public const string TwilioAccountSid = "Providers:Twilio:AccountSid";
    public const string TwilioAuthToken = "Providers:Twilio:AuthToken";
    public const string FirebaseServerKey = "Providers:Firebase:ServerKey";
}

/// <summary>
/// Rate limiting configurations.
/// Centralized to ensure consistent limits across workers.
/// </summary>
public static class RateLimits
{
    // Per-user limits to prevent abuse
    public const int EmailPerUserPerMinute = 10;
    public const int SmsPerUserPerMinute = 5;
    public const int PushPerUserPerMinute = 20;
    
    // Provider-level limits (based on provider SLAs)
    public const int SendGridPerSecond = 100;
    public const int TwilioPerSecond = 50;
    public const int FirebasePerSecond = 200;
}

/// <summary>
/// Retry and circuit breaker configurations.
/// </summary>
public static class ReliabilitySettings
{
    public const int MaxRetryAttempts = 5;
    public const int BaseRetryDelaySeconds = 2;
    public const int MaxRetryDelaySeconds = 300; // 5 minutes
    
    public const int CircuitBreakerFailureThreshold = 5;
    public const int CircuitBreakerSuccessThreshold = 2;
    public const int CircuitBreakerOpenTimeoutSeconds = 30;
    
    public const int IdempotencyTtlSeconds = 86400; // 24 hours
}
