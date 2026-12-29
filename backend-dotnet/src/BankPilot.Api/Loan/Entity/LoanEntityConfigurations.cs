using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace BankPilot.Loan.Entity;

internal static class LoanMapping
{
    // SQLite returns DateTime with Kind=Unspecified; force UTC so JSON carries the trailing Z like a Java Instant.
    public static readonly ValueConverter<DateTime, DateTime> Utc =
        new(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

    public static readonly ValueConverter<DateTime?, DateTime?> NullableUtc =
        new(v => v, v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);

    public static PropertyBuilder<List<DocumentType>> AsDocumentTypeList(this PropertyBuilder<List<DocumentType>> property)
    {
        property.HasConversion(
            v => string.Join(',', v),
            v => string.IsNullOrEmpty(v)
                ? new List<DocumentType>()
                : v.Split(',', StringSplitOptions.None).Select(Enum.Parse<DocumentType>).ToList(),
            new ValueComparer<List<DocumentType>>(
                (a, b) => a!.SequenceEqual(b!),
                v => v.Aggregate(0, (h, x) => HashCode.Combine(h, x)),
                v => v.ToList()));
        property.HasMaxLength(1024);
        return property;
    }

    public static PropertyBuilder<List<string>> AsJsonStringList(this PropertyBuilder<List<string>> property)
    {
        property.HasConversion(
            v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
            v => JsonSerializer.Deserialize<List<string>>(v, (JsonSerializerOptions?)null) ?? new List<string>(),
            new ValueComparer<List<string>>(
                (a, b) => a!.SequenceEqual(b!),
                v => v.Aggregate(0, (h, x) => HashCode.Combine(h, x)),
                v => v.ToList()));
        return property;
    }
}

public sealed class LoanApplicationConfiguration : IEntityTypeConfiguration<LoanApplication>
{
    public void Configure(EntityTypeBuilder<LoanApplication> builder)
    {
        builder.ToTable("loan_applications");
        builder.HasKey(x => x.ApplicationId);
        builder.Property(x => x.ApplicationId).ValueGeneratedNever();
        builder.Property(x => x.ProfileId).IsRequired();
        builder.Property(x => x.ProductId).IsRequired().HasMaxLength(255);
        builder.Property(x => x.RequestedAmount).IsRequired().HasPrecision(15, 2);
        builder.Property(x => x.TenureMonths).IsRequired();
        builder.Property(x => x.Purpose).HasMaxLength(255);
        builder.Property(x => x.Status).IsRequired();
        builder.Property(x => x.Priority).IsRequired();
        builder.Property(x => x.LoanAccountNumber).HasMaxLength(255);
        builder.Property(x => x.RequiredDocuments).IsRequired().AsDocumentTypeList();
        builder.Property(x => x.CreatedAt).IsRequired().HasConversion(LoanMapping.Utc);
        builder.Property(x => x.UpdatedAt).HasConversion(LoanMapping.NullableUtc);
        builder.Property(x => x.Version).IsConcurrencyToken();
        builder.HasIndex(x => x.LoanAccountNumber).IsUnique().HasDatabaseName("uk_loan_applications_account_number");
    }
}

public sealed class LoanDocumentConfiguration : IEntityTypeConfiguration<LoanDocument>
{
    public void Configure(EntityTypeBuilder<LoanDocument> builder)
    {
        builder.ToTable("loan_documents");
        builder.HasKey(x => x.DocumentId);
        builder.Property(x => x.DocumentId).ValueGeneratedNever();
        builder.Property(x => x.ApplicationId).IsRequired();
        builder.Property(x => x.DocumentType).IsRequired();
        builder.Property(x => x.FileName).IsRequired().HasMaxLength(255);
        builder.Property(x => x.ContentType).HasMaxLength(255);
        builder.Property(x => x.SizeBytes).IsRequired();
        builder.Property(x => x.ValidationStatus).IsRequired();
        builder.Property(x => x.Issues).IsRequired().AsJsonStringList();
        builder.Property(x => x.UploadedAt).IsRequired().HasConversion(LoanMapping.Utc);
        builder.HasIndex(x => x.ApplicationId);
    }
}

public sealed class LoanProductConfiguration : IEntityTypeConfiguration<LoanProduct>
{
    public void Configure(EntityTypeBuilder<LoanProduct> builder)
    {
        builder.ToTable("loan_products");
        builder.HasKey(x => x.ProductId);
        builder.Property(x => x.ProductId).ValueGeneratedNever().HasMaxLength(255);
        builder.Property(x => x.Name).IsRequired().HasMaxLength(255);
        builder.Property(x => x.Category).IsRequired();
        builder.Property(x => x.MinAmount).IsRequired().HasPrecision(15, 2);
        builder.Property(x => x.MaxAmount).IsRequired().HasPrecision(15, 2);
        builder.Property(x => x.InterestRateFrom).IsRequired().HasPrecision(5, 2);
        builder.Property(x => x.InterestRateTo).IsRequired().HasPrecision(5, 2);
        builder.Property(x => x.ProcessingFeePercent).IsRequired().HasPrecision(5, 2);
        builder.Property(x => x.PrepaymentTerms).IsRequired().HasMaxLength(255);
        builder.Property(x => x.CollateralRequired).IsRequired();
        builder.Property(x => x.MinMonthlyIncome).IsRequired().HasPrecision(15, 2);
        builder.Property(x => x.RequiredDocuments).IsRequired().AsDocumentTypeList();
    }
}
