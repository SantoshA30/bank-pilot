using BankPilot.Auth.Entity;
using BankPilot.Auth.Repository;
using BankPilot.Data;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace BankPilot.Tests.Auth;

public sealed class UserRepositoryTests : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly BankPilotDbContext _db;
    private readonly UserRepository _repository;

    public UserRepositoryTests()
    {
        _connection.Open();
        _db = new BankPilotDbContext(new DbContextOptionsBuilder<BankPilotDbContext>().UseSqlite(_connection).Options);
        _db.Database.EnsureCreated();
        _repository = new UserRepository(_db);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    private static User NewUser(string username, string? apiKeyHash) => new()
    {
        UserType = UserType.CUSTOMER,
        Name = "Priya Sharma",
        Email = "priya@example.com",
        Phone = "+919876543210",
        Username = username,
        PasswordHash = "bcrypt-hash",
        ApiKeyHash = apiKeyHash,
    };

    [Fact]
    public void SavesAndFindsByUsernameAndKeyHash()
    {
        var saved = _repository.SaveAndFlush(NewUser("alice", "hash-1"));

        Assert.NotEqual(Guid.Empty, saved.Id);
        Assert.Equal(saved.Id, _repository.FindByUsername("alice")!.Id);
        Assert.NotNull(_repository.FindByApiKeyHash("hash-1"));
        Assert.True(_repository.ExistsByUsername("alice"));
    }

    [Fact]
    public void UnknownUsernameAndKeyHashAreNotFound()
    {
        Assert.Null(_repository.FindByUsername("nobody"));
        Assert.Null(_repository.FindByApiKeyHash("missing"));
        Assert.False(_repository.ExistsByUsername("nobody"));
    }

    [Fact]
    public void DuplicateUsernameIsRejected()
    {
        _repository.SaveAndFlush(NewUser("alice", "hash-1"));

        var ex = Assert.Throws<DbUpdateException>(() => _repository.SaveAndFlush(NewUser("alice", "hash-2")));
        Assert.Contains("users.username", ex.InnerException!.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void UsernameIsCaseSensitive()
    {
        _repository.SaveAndFlush(NewUser("alice", "hash-1"));
        _repository.SaveAndFlush(NewUser("Alice", "hash-2"));

        Assert.NotNull(_repository.FindByUsername("alice"));
        Assert.NotNull(_repository.FindByUsername("Alice"));
        Assert.Null(_repository.FindByUsername("ALICE"));
    }

    [Fact]
    public void ReplacedKeyHashNoLongerResolves()
    {
        var user = _repository.SaveAndFlush(NewUser("alice", "old-hash"));
        user.ApiKeyHash = "new-hash";
        _repository.SaveAndFlush(user);

        Assert.Null(_repository.FindByApiKeyHash("old-hash"));
        Assert.NotNull(_repository.FindByApiKeyHash("new-hash"));
    }

    [Fact]
    public void RollsBackWhenTransactionIsNotCommitted()
    {
        using (_repository.BeginTransaction())
        {
            _repository.SaveAndFlush(NewUser("temp", "h"));
        }

        Assert.False(_repository.ExistsByUsername("temp"));
    }

    [Fact]
    public void EntityExposesAllStoredFields()
    {
        var user = NewUser("emp", "hash");
        user.UserType = UserType.BANK_EMPLOYEE;
        user.EmployeeId = "EMP-1";
        _repository.SaveAndFlush(user);
        _db.ChangeTracker.Clear();

        var found = _repository.FindByUsername("emp")!;
        Assert.Equal(UserType.BANK_EMPLOYEE, found.UserType);
        Assert.Equal("EMP-1", found.EmployeeId);
        Assert.Null(found.ProfileId);
        Assert.Equal("Priya Sharma", found.Name);
        Assert.Equal("priya@example.com", found.Email);
        Assert.Equal("+919876543210", found.Phone);
        Assert.Equal("bcrypt-hash", found.PasswordHash);
    }
}
