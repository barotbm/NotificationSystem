-- Database initialization script for PostgreSQL

-- Create Notifications table
CREATE TABLE IF NOT EXISTS Notifications (
    Id UUID PRIMARY KEY,
    UserId VARCHAR(100) NOT NULL,
    Channel INT NOT NULL,
    Recipient VARCHAR(255) NOT NULL,
    Subject VARCHAR(500),
    Body TEXT NOT NULL,
    Metadata JSONB,
    IdempotencyKey VARCHAR(255) NOT NULL UNIQUE,
    ScheduledAt TIMESTAMP NOT NULL,
    SentAt TIMESTAMP,
    Status INT NOT NULL,
    ErrorMessage TEXT,
    CorrelationId VARCHAR(100) NOT NULL,
    RetryCount INT DEFAULT 0,
    CreatedAt TIMESTAMP NOT NULL DEFAULT NOW(),
    UpdatedAt TIMESTAMP NOT NULL DEFAULT NOW()
);

-- Create indexes
CREATE INDEX IF NOT EXISTS IX_Notifications_Status_ScheduledAt ON Notifications(Status, ScheduledAt);
CREATE INDEX IF NOT EXISTS IX_Notifications_UserId ON Notifications(UserId);
CREATE INDEX IF NOT EXISTS IX_Notifications_CorrelationId ON Notifications(CorrelationId);
CREATE INDEX IF NOT EXISTS IX_Notifications_IdempotencyKey ON Notifications(IdempotencyKey);

-- Create DeliveryAttempts table
CREATE TABLE IF NOT EXISTS DeliveryAttempts (
    Id UUID PRIMARY KEY,
    NotificationId UUID NOT NULL REFERENCES Notifications(Id),
    AttemptNumber INT NOT NULL,
    AttemptedAt TIMESTAMP NOT NULL,
    IsSuccess BOOLEAN NOT NULL,
    ErrorMessage TEXT,
    ProviderResponse TEXT,
    ProviderId VARCHAR(100) NOT NULL,
    ResponseTimeMs INT NOT NULL,
    CorrelationId VARCHAR(100) NOT NULL
);

-- Create indexes for DeliveryAttempts
CREATE INDEX IF NOT EXISTS IX_DeliveryAttempts_NotificationId ON DeliveryAttempts(NotificationId);
CREATE INDEX IF NOT EXISTS IX_DeliveryAttempts_AttemptedAt ON DeliveryAttempts(AttemptedAt);
CREATE INDEX IF NOT EXISTS IX_DeliveryAttempts_ProviderId_IsSuccess ON DeliveryAttempts(ProviderId, IsSuccess);

-- Insert sample data for testing (optional)
-- INSERT INTO Notifications VALUES (
--     gen_random_uuid(),
--     'user_123',
--     1,
--     'test@example.com',
--     'Test Notification',
--     'This is a test notification',
--     '{}',
--     'test_' || gen_random_uuid()::text,
--     NOW(),
--     NULL,
--     1,
--     NULL,
--     'test-correlation-' || gen_random_uuid()::text,
--     0,
--     NOW(),
--     NOW()
-- );
