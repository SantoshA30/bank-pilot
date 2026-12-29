using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BankPilot.Auth.Entity;

public class User
{
    public const string UsernameUniqueConstraint = "uk_users_username";

    public Guid Id { get; set; }

    public UserType UserType { get; set; }

    public string Name { get; set; } = "";

    public string Email { get; set; } = "";

    public string Phone { get; set; } = "";

    public string Username { get; set; } = "";

    public string PasswordHash { get; set; } = "";

    public string? EmployeeId { get; set; }

    public Guid? ProfileId { get; set; }

    public string? ApiKeyHash { get; set; }
}

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users");
        builder.HasKey(u => u.Id);
        builder.Property(u => u.Id).HasColumnName("id").ValueGeneratedOnAdd();
        builder.Property(u => u.UserType).HasColumnName("user_type").IsRequired();
        builder.Property(u => u.Name).HasColumnName("name").IsRequired();
        builder.Property(u => u.Email).HasColumnName("email").IsRequired();
        builder.Property(u => u.Phone).HasColumnName("phone").IsRequired();
        builder.Property(u => u.Username).HasColumnName("username").IsRequired();
        builder.Property(u => u.PasswordHash).HasColumnName("password_hash").IsRequired();
        builder.Property(u => u.EmployeeId).HasColumnName("employee_id");
        builder.Property(u => u.ProfileId).HasColumnName("profile_id");
        builder.Property(u => u.ApiKeyHash).HasColumnName("api_key_hash");
        builder.HasIndex(u => u.Username).IsUnique().HasDatabaseName(User.UsernameUniqueConstraint);
        builder.HasIndex(u => u.ApiKeyHash).IsUnique();
    }
}
