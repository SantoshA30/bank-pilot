using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BankPilot.Notification.Entity;

/// <summary>Extras of an urgent flag (reason, deadline); the priority value itself lives on the loan application.</summary>
public class PriorityDetail
{
    /// <summary>Same as the loan application id; assigned, not generated.</summary>
    public Guid ApplicationId { get; set; }

    public string? Reason { get; set; }

    public DateOnly? Deadline { get; set; }

    public DateTime UpdatedAt { get; set; }
}

public class PriorityDetailConfiguration : IEntityTypeConfiguration<PriorityDetail>
{
    public void Configure(EntityTypeBuilder<PriorityDetail> builder)
    {
        builder.ToTable("application_priority_details");
        builder.HasKey(p => p.ApplicationId);
        builder.Property(p => p.ApplicationId).HasColumnName("application_id").ValueGeneratedNever();
        builder.Property(p => p.Reason).HasColumnName("reason").HasMaxLength(255);
        builder.Property(p => p.Deadline).HasColumnName("deadline");
        builder.Property(p => p.UpdatedAt).HasColumnName("updated_at").IsRequired()
            .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
    }
}
