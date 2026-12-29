using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BankPilot.Profile.Entity;

public enum ProfileType
{
    INDIVIDUAL,
    JOINT,
    SMALL_BUSINESS
}

public enum Tier
{
    STANDARD,
    PREMIUM
}

public enum LinkedProductType
{
    ACCOUNT,
    LOAN,
    CARD
}

public enum LinkedProductStatus
{
    ACTIVE,
    CLOSED
}

public class Profile
{
    public Guid ProfileId { get; set; }

    public ProfileType ProfileType { get; set; }

    public string Name { get; set; } = "";

    public string Email { get; set; } = "";

    public string Phone { get; set; } = "";

    public Tier Tier { get; set; }

    public DateTime CreatedAt { get; set; }
}

public class LinkedProduct
{
    public Guid LinkId { get; set; }

    public Guid ProfileId { get; set; }

    public LinkedProductType ProductType { get; set; }

    public string ProductNumber { get; set; } = "";

    public Guid? ApplicationId { get; set; }

    public LinkedProductStatus Status { get; set; }

    public double Balance { get; set; }

    public string Currency { get; set; } = "";

    /// <summary>Internal column used only to give list results a stable order; not exposed by the API.</summary>
    public DateTime CreatedAt { get; set; }
}

internal static class UtcConversion
{
    // SQLite returns DateTime with Kind=Unspecified; restore UTC so JSON output carries the 'Z' (Instant semantics).
    internal static PropertyBuilder<DateTime> AsUtcInstant(this PropertyBuilder<DateTime> property) =>
        property.HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
}

public class ProfileConfiguration : IEntityTypeConfiguration<Profile>
{
    public void Configure(EntityTypeBuilder<Profile> builder)
    {
        builder.ToTable("profiles");
        builder.HasKey(p => p.ProfileId);
        builder.Property(p => p.ProfileId).HasColumnName("profile_id").ValueGeneratedOnAdd();
        builder.Property(p => p.ProfileType).HasColumnName("profile_type").IsRequired();
        builder.Property(p => p.Name).HasColumnName("name").IsRequired();
        builder.Property(p => p.Email).HasColumnName("email").IsRequired();
        builder.Property(p => p.Phone).HasColumnName("phone").IsRequired();
        builder.Property(p => p.Tier).HasColumnName("tier").IsRequired();
        builder.Property(p => p.CreatedAt).HasColumnName("created_at").IsRequired().AsUtcInstant();
    }
}

public class LinkedProductConfiguration : IEntityTypeConfiguration<LinkedProduct>
{
    public void Configure(EntityTypeBuilder<LinkedProduct> builder)
    {
        builder.ToTable("linked_products");
        builder.HasKey(p => p.LinkId);
        builder.Property(p => p.LinkId).HasColumnName("link_id").ValueGeneratedOnAdd();
        builder.Property(p => p.ProfileId).HasColumnName("profile_id").IsRequired();
        builder.Property(p => p.ProductType).HasColumnName("product_type").IsRequired();
        builder.Property(p => p.ProductNumber).HasColumnName("product_number").IsRequired();
        builder.Property(p => p.ApplicationId).HasColumnName("application_id");
        builder.Property(p => p.Status).HasColumnName("status").IsRequired();
        builder.Property(p => p.Balance).HasColumnName("balance").IsRequired();
        builder.Property(p => p.Currency).HasColumnName("currency").IsRequired();
        builder.Property(p => p.CreatedAt).HasColumnName("created_at").IsRequired().AsUtcInstant();
    }
}
