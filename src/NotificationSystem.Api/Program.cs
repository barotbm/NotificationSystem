using NotificationSystem.Application.UseCases;
using NotificationSystem.Domain.Interfaces;
using NotificationSystem.Infrastructure.Providers;
using NotificationSystem.Infrastructure.Repositories;
using NotificationSystem.Infrastructure.Services;
using Azure.Messaging.ServiceBus;
using StackExchange.Redis;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new() { 
        Title = "Notification System API", 
        Version = "v1",
        Description = "High-scale notification delivery system with at-least-once delivery guarantees"
    });
});

// Configure logging
builder.Logging.AddConsole();
builder.Logging.AddDebug();

// Register Azure Service Bus
builder.Services.AddSingleton(sp =>
{
    var connectionString = builder.Configuration["Azure:ServiceBus:ConnectionString"] 
        ?? "Endpoint=sb://localhost;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=fake";
    return new ServiceBusClient(connectionString);
});

// Register Redis
builder.Services.AddSingleton<IConnectionMultiplexer>(sp =>
{
    var connectionString = builder.Configuration["Redis:ConnectionString"] ?? "localhost:6379";
    return ConnectionMultiplexer.Connect(connectionString);
});

// Register HttpClient for providers
builder.Services.AddHttpClient("SendGrid", client =>
{
    client.BaseAddress = new Uri("https://api.sendgrid.com");
    client.DefaultRequestHeaders.Add("Accept", "application/json");
});

builder.Services.AddHttpClient("Twilio", client =>
{
    client.BaseAddress = new Uri("https://api.twilio.com");
});

builder.Services.AddHttpClient("Firebase", client =>
{
    client.BaseAddress = new Uri("https://fcm.googleapis.com");
});

// Register repositories
builder.Services.AddScoped<INotificationRepository, NotificationRepository>();
builder.Services.AddScoped<IDeliveryAttemptRepository, DeliveryAttemptRepository>();

// Register domain services
builder.Services.AddSingleton<IIdempotencyService, RedisIdempotencyService>();
builder.Services.AddSingleton<IRateLimiter, RedisRateLimiter>();
builder.Services.AddSingleton<ICircuitBreaker, CircuitBreakerService>();

// Register message queue
builder.Services.AddSingleton<IMessageQueue, AzureServiceBusQueue>();

// Register providers
builder.Services.AddScoped<IEmailProvider, SendGridEmailProvider>();
builder.Services.AddScoped<ISmsProvider, TwilioSmsProvider>();
builder.Services.AddScoped<IPushProvider, FirebasePushProvider>();

// Register use cases
builder.Services.AddScoped<CreateNotificationUseCase>();

// Add health checks
builder.Services.AddHealthChecks()
    .AddCheck("self", () => Microsoft.Extensions.Diagnostics.HealthChecks.HealthCheckResult.Healthy());

var app = builder.Build();

// Configure the HTTP request pipeline
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseAuthorization();
app.MapControllers();
app.MapHealthChecks("/health");

app.Logger.LogInformation("Notification API starting...");

app.Run();
