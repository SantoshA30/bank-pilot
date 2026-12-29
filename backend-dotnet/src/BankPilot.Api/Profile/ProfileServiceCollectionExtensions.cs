using BankPilot.Profile.Repository;
using BankPilot.Profile.Service;

namespace BankPilot.Profile;

public static class ProfileServiceCollectionExtensions
{
    public static IServiceCollection AddProfileModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IProfileRepository, ProfileRepository>();
        services.AddScoped<ILinkedProductRepository, LinkedProductRepository>();
        services.AddScoped<IProfileService, ProfileServiceImpl>();
        return services;
    }
}
