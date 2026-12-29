using Microsoft.EntityFrameworkCore;

namespace BankPilot.Data;

/// <summary>
/// Single context for all modules. Each module contributes entities through IEntityTypeConfiguration classes
/// (picked up by ApplyConfigurationsFromAssembly) and reaches them through Set&lt;T&gt;().
/// </summary>
public class BankPilotDbContext(DbContextOptions<BankPilotDbContext> options) : DbContext(options)
{
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(BankPilotDbContext).Assembly);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<Enum>().HaveConversion<string>().HaveMaxLength(64);
    }
}
