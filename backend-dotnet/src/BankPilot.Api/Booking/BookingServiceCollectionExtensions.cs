using BankPilot.Booking.Repository;
using BankPilot.Booking.Service;
using BankPilot.Common;

namespace BankPilot.Booking;

public static class BookingServiceCollectionExtensions
{
    public static IServiceCollection AddBookingModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IBookingRepository, BookingRepository>();
        services.AddScoped<IBranchRepository, BranchRepository>();
        services.AddScoped<IFeedbackRepository, FeedbackRepository>();
        services.AddScoped<IOfficerRepository, OfficerRepository>();
        services.AddScoped<IOfficerSlotRepository, OfficerSlotRepository>();
        services.AddSingleton<MeetingLinkGenerator>();
        services.AddScoped<IBookingService, BookingServiceImpl>();
        services.AddScoped<IBranchService, BranchServiceImpl>();
        services.AddScoped<IFeedbackService, FeedbackServiceImpl>();
        services.AddScoped<IOfficerService, OfficerServiceImpl>();
        services.AddScoped<IDataSeeder, BookingDataSeeder>();
        return services;
    }
}
