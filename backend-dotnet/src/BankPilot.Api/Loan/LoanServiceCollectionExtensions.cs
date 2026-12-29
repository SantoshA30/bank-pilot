using BankPilot.Common;
using BankPilot.Loan.Repository;
using BankPilot.Loan.Service;

namespace BankPilot.Loan;

public static class LoanServiceCollectionExtensions
{
    public static IServiceCollection AddLoanModule(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<ILoanApplicationRepository, LoanApplicationRepository>();
        services.AddScoped<ILoanDocumentRepository, LoanDocumentRepository>();
        services.AddScoped<ILoanProductRepository, LoanProductRepository>();
        services.AddScoped<ILoanTransaction, LoanTransaction>();

        services.AddScoped<ILoanApplicationService, LoanApplicationServiceImpl>();
        services.AddScoped<ILoanDocumentService, LoanDocumentServiceImpl>();
        services.AddScoped<ILoanNeedAnalysisService, LoanNeedAnalysisServiceImpl>();
        services.AddScoped<ILoanProductService, LoanProductServiceImpl>();

        services.AddSingleton<IDocumentValidator, MockDocumentValidator>();
        services.AddSingleton<ILoanAccountNumberGenerator>(sp =>
            new RandomLoanAccountNumberGenerator(sp.GetRequiredService<TimeProvider>()));

        services.AddScoped<IDataSeeder, LoanProductSeeder>();
        return services;
    }
}
