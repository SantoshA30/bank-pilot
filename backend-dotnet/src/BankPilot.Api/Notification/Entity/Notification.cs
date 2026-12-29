using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BankPilot.Notification.Entity;

public class Notification
{
    public Guid NotificationId { get; set; }

    /// <summary>Plain column: the notification capability does not link to profile entities.</summary>
    public Guid ProfileId { get; set; }

    public NotificationType Type { get; set; }

    public string Title { get; set; } = "";

    public string Message { get; set; } = "";

    public Guid? ApplicationId { get; set; }

    public bool Read { get; set; }

    public DateTime CreatedAt { get; set; }

    /// <summary>Strictly increasing tie-breaker for notifications created in the same instant.</summary>
    public long Seq { get; set; }

    /// <summary>Internal de-duplication key (for example DOC:SALARY_SLIP); never exposed through the API.</summary>
    public string? ReferenceKey { get; set; }
}

public class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("notifications");
        builder.HasKey(n => n.NotificationId);
        builder.Property(n => n.NotificationId).HasColumnName("notification_id").ValueGeneratedNever();
        builder.Property(n => n.ProfileId).HasColumnName("profile_id").IsRequired();
        builder.Property(n => n.Type).HasColumnName("notification_type").IsRequired();
        builder.Property(n => n.Title).HasColumnName("title").HasMaxLength(255).IsRequired();
        builder.Property(n => n.Message).HasColumnName("message").HasMaxLength(1000).IsRequired();
        builder.Property(n => n.ApplicationId).HasColumnName("application_id");
        builder.Property(n => n.Read).HasColumnName("is_read").IsRequired();
        builder.Property(n => n.CreatedAt).HasColumnName("created_at").IsRequired()
            .HasConversion(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
        builder.Property(n => n.Seq).HasColumnName("seq").IsRequired();
        builder.Property(n => n.ReferenceKey).HasColumnName("reference_key").HasMaxLength(255);
        builder.HasIndex(n => n.ProfileId).HasDatabaseName("ix_notifications_profile");
    }
}
