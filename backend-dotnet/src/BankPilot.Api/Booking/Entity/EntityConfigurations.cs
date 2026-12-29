using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using BookingEntity = BankPilot.Booking.Entity.Booking;

namespace BankPilot.Booking.Entity;

internal static class BookingMappings
{
    /// <summary>SQLite returns DateTime with Kind=Unspecified; force UTC so JSON output keeps the trailing Z.</summary>
    public static readonly ValueConverter<DateTime, DateTime> Utc = new(
        v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

    public static PropertyBuilder<List<T>> AsJsonList<T>(this PropertyBuilder<List<T>> property)
    {
        property.HasConversion(
            v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
            v => JsonSerializer.Deserialize<List<T>>(v, (JsonSerializerOptions?)null) ?? new List<T>(),
            new ValueComparer<List<T>>(
                (a, b) => a != null && b != null && a.SequenceEqual(b),
                v => v.Aggregate(0, (h, e) => HashCode.Combine(h, e)),
                v => v.ToList()));
        return property;
    }
}

public class BookingConfiguration : IEntityTypeConfiguration<BookingEntity>
{
    public void Configure(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<BookingEntity> b)
    {
        b.ToTable("bookings");
        b.HasKey(x => x.BookingId);
        b.Property(x => x.BookingId).HasColumnName("booking_id").ValueGeneratedNever();
        b.Property(x => x.ProfileId).HasColumnName("profile_id").IsRequired();
        b.Property(x => x.OfficerId).HasColumnName("officer_id").IsRequired();
        b.Property(x => x.ApplicationId).HasColumnName("application_id");
        b.Property(x => x.Mode).HasColumnName("booking_mode").IsRequired();
        b.Property(x => x.SlotStart).HasColumnName("slot_start").HasConversion(BookingMappings.Utc).IsRequired();
        b.Property(x => x.Status).HasColumnName("booking_status").IsRequired();
        b.Property(x => x.MeetingLink).HasColumnName("meeting_link");
        b.Property(x => x.BranchId).HasColumnName("branch_id");
        b.Property(x => x.Topic).HasColumnName("topic");
        b.HasIndex(x => new { x.OfficerId, x.SlotStart }).IsUnique().HasDatabaseName("uk_booking_officer_slot");
    }
}

public class BranchConfiguration : IEntityTypeConfiguration<Branch>
{
    public void Configure(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<Branch> b)
    {
        b.ToTable("branches");
        b.HasKey(x => x.BranchId);
        b.Property(x => x.BranchId).HasColumnName("branch_id").ValueGeneratedNever();
        b.Property(x => x.Name).HasColumnName("name").IsRequired();
        b.Property(x => x.LocationType).HasColumnName("location_type").IsRequired();
        b.Property(x => x.Address).HasColumnName("address").IsRequired();
        b.Property(x => x.PinCode).HasColumnName("pin_code").IsRequired();
        b.Property(x => x.Latitude).HasColumnName("latitude").IsRequired();
        b.Property(x => x.Longitude).HasColumnName("longitude").IsRequired();
        b.Property(x => x.WorkingHours).HasColumnName("working_hours");
        b.Property(x => x.Services).HasColumnName("services").AsJsonList();
        b.HasIndex(x => x.PinCode).HasDatabaseName("ix_branches_pin_code");
    }
}

public class FeedbackConfiguration : IEntityTypeConfiguration<Feedback>
{
    public void Configure(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<Feedback> b)
    {
        b.ToTable("feedback");
        b.HasKey(x => x.FeedbackId);
        b.Property(x => x.FeedbackId).HasColumnName("feedback_id").ValueGeneratedNever();
        b.Property(x => x.ProfileId).HasColumnName("profile_id").IsRequired();
        b.Property(x => x.TargetType).HasColumnName("target_type").IsRequired();
        b.Property(x => x.TargetId).HasColumnName("target_id").IsRequired();
        b.Property(x => x.Rating).HasColumnName("rating").IsRequired();
        b.Property(x => x.Comment).HasColumnName("comment_text").HasMaxLength(1000);
        b.Property(x => x.CreatedAt).HasColumnName("created_at").HasConversion(BookingMappings.Utc).IsRequired();
    }
}

public class OfficerConfiguration : IEntityTypeConfiguration<Officer>
{
    public void Configure(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<Officer> b)
    {
        b.ToTable("officers");
        b.HasKey(x => x.OfficerId);
        b.Property(x => x.OfficerId).HasColumnName("officer_id").ValueGeneratedNever();
        b.Property(x => x.Name).HasColumnName("name").IsRequired();
        b.Property(x => x.Role).HasColumnName("officer_role").IsRequired();
        b.Property(x => x.Specializations).HasColumnName("specializations").AsJsonList();
        b.Property(x => x.BranchId).HasColumnName("branch_id").IsRequired();
        b.Property(x => x.Email).HasColumnName("email").IsRequired();
        b.Property(x => x.Phone).HasColumnName("phone").IsRequired();
    }
}

public class OfficerSlotConfiguration : IEntityTypeConfiguration<OfficerSlot>
{
    public void Configure(Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<OfficerSlot> b)
    {
        b.ToTable("officer_slots");
        b.HasKey(x => x.SlotId);
        b.Property(x => x.SlotId).HasColumnName("slot_id").ValueGeneratedNever();
        b.Property(x => x.OfficerId).HasColumnName("officer_id").IsRequired();
        b.Property(x => x.SlotStart).HasColumnName("slot_start").HasConversion(BookingMappings.Utc).IsRequired();
        b.HasIndex(x => new { x.OfficerId, x.SlotStart }).IsUnique().HasDatabaseName("uk_officer_slot");
    }
}
