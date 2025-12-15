using NotificationSystem.Application.UseCases;
using NotificationSystem.Domain.Interfaces;
using NotificationSystem.Infrastructure.Repositories;
using NotificationSystem.Infrastructure.Services;
using NotificationSystem.Scheduler;
using Azure.Messaging.ServiceBus;

var builder = Host.CreateApplicationBuilder(args);

// Register Azure Service Bus
builder.Services.AddSingleton(sp =>
{
    var connectionString = builder.Configuration["Azure:ServiceBus:ConnectionString"] 
        ?? "Endpoint=sb://localhost;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=fake";
    return new ServiceBusClient(connectionString);
});

// Register repositories
builder.Services.AddScoped<INotificationRepository, NotificationRepository>();

// Register message queue
builder.Services.AddSingleton<IMessageQueue, AzureServiceBusQueue>();

// Register use cases
builder.Services.AddScoped<ScheduleNotificationsUseCase>();

// Register worker
builder.Services.AddHostedService<SchedulerWorker>();

var host = builder.Build();
host.Run();
