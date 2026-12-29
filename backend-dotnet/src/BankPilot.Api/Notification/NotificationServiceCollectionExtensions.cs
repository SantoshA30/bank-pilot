using BankPilot.Common;
using BankPilot.Loan.Event;
using BankPilot.Notification.Repository;
using BankPilot.Notification.Service;

namespace BankPilot.Notification;

public static class NotificationServiceCollectionExtensions
{
    public static IServiceCollection AddNotificationModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<IPriorityDetailRepository, PriorityDetailRepository>();
        services.AddSingleton<INotificationSequence, NotificationSequence>();
        services.AddScoped<INotificationService, NotificationServiceImpl>();
        services.AddScoped<IApplicationStatusService, ApplicationStatusServiceImpl>();
        services.AddScoped<IApplicationPriorityService, ApplicationPriorityServiceImpl>();
        services.AddScoped<NotificationEventListener>();
        services.AddScoped<IEventHandler<ApplicationStatusChangedEvent>>(sp => sp.GetRequiredService<NotificationEventListener>());
        services.AddScoped<IEventHandler<DocumentUploadedEvent>>(sp => sp.GetRequiredService<NotificationEventListener>());
        services.AddHostedService<StatusProgressionJob>();
        return services;
    }
}
