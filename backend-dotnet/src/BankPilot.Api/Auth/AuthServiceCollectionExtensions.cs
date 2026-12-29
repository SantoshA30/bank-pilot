using BankPilot.Auth.Repository;
using BankPilot.Auth.Security;
using BankPilot.Auth.Service;

namespace BankPilot.Auth;

public static class AuthServiceCollectionExtensions
{
    public static IServiceCollection AddAuthModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<IPasswordEncoder, BCryptPasswordEncoder>();
        services.AddSingleton<ApiKeyGenerator>();
        services.AddSingleton<ApiKeyHasher>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IAuthService, AuthServiceImpl>();
        services.AddScoped<BankPilot.Common.IDataSeeder, DemoUserSeeder>();
        return services;
    }
}
