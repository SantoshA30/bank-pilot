using BankPilot.Data;
using BankPilot.Profile.Entity;
using BankPilot.Profile.Repository;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ProfileEntity = BankPilot.Profile.Entity.Profile;

namespace BankPilot.Tests.Profile;

public sealed class ProfileRepositoryTests : IDisposable
{
    private static readonly DateTime T0 = new(2026, 12, 7, 10, 0, 0, DateTimeKind.Utc);

    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly BankPilotDbContext _db;
    private readonly ProfileRepository _profiles;
    private readonly LinkedProductRepository _links;

    public ProfileRepositoryTests()
    {
        _connection.Open();
        _db = new BankPilotDbContext(new DbContextOptionsBuilder<BankPilotDbContext>().UseSqlite(_connection).Options);
        _db.Database.EnsureCreated();
        _profiles = new ProfileRepository(_db);
        _links = new LinkedProductRepository(_db);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    private static LinkedProduct Link(Guid profileId, LinkedProductType type, string number, Guid? applicationId,
        DateTime createdAt) => new()
    {
        ProfileId = profileId,
        ProductType = type,
        ProductNumber = number,
        ApplicationId = applicationId,
        Status = LinkedProductStatus.ACTIVE,
        Balance = 0d,
        Currency = "INR",
        CreatedAt = createdAt,
    };

    [Fact]
    public void SavesAndReadsBackProfile()
    {
        var saved = _profiles.Save(new ProfileEntity
        {
            ProfileType = ProfileType.INDIVIDUAL,
            Name = "Priya Sharma",
            Email = "priya@example.com",
            Phone = "+919876543210",
            Tier = Tier.STANDARD,
            CreatedAt = DateTime.UtcNow,
        });
        _db.ChangeTracker.Clear();

        Assert.NotEqual(Guid.Empty, saved.ProfileId);
        var found = _profiles.FindById(saved.ProfileId)!;
        Assert.Equal(ProfileType.INDIVIDUAL, found.ProfileType);
        Assert.Equal(Tier.STANDARD, found.Tier);
        Assert.Equal("Priya Sharma", found.Name);
        Assert.Equal("priya@example.com", found.Email);
        Assert.Equal("+919876543210", found.Phone);
        Assert.Equal(DateTimeKind.Utc, found.CreatedAt.Kind);
        Assert.True(_profiles.ExistsById(saved.ProfileId));
        Assert.False(_profiles.ExistsById(Guid.NewGuid()));
    }

    [Fact]
    public void SavesAndReadsBackLinkWithGeneratedIdAndNullApplicationId()
    {
        var profileId = Guid.NewGuid();
        var saved = _links.Save(Link(profileId, LinkedProductType.ACCOUNT, "AC-1", null, T0));
        _db.ChangeTracker.Clear();

        Assert.NotEqual(Guid.Empty, saved.LinkId);
        var found = _links.FindById(saved.LinkId)!;
        Assert.Equal(profileId, found.ProfileId);
        Assert.Equal(LinkedProductType.ACCOUNT, found.ProductType);
        Assert.Equal("AC-1", found.ProductNumber);
        Assert.Null(found.ApplicationId);
        Assert.Equal(LinkedProductStatus.ACTIVE, found.Status);
        Assert.Equal(0d, found.Balance);
        Assert.Equal("INR", found.Currency);
        Assert.Equal(T0, found.CreatedAt);
        Assert.Equal(DateTimeKind.Utc, found.CreatedAt.Kind);
    }

    [Fact]
    public void PersistsApplicationIdForDisbursedLoans()
    {
        var applicationId = Guid.NewGuid();
        var saved = _links.Save(Link(Guid.NewGuid(), LinkedProductType.LOAN, "LN-1", applicationId, T0));
        _db.ChangeTracker.Clear();

        Assert.Equal(applicationId, _links.FindById(saved.LinkId)!.ApplicationId);
    }

    [Fact]
    public void ListIsScopedToProfileAndOrderedByCreationTime()
    {
        var profileId = Guid.NewGuid();
        _links.Save(Link(profileId, LinkedProductType.CARD, "second", null, T0.AddSeconds(10)));
        _links.Save(Link(profileId, LinkedProductType.ACCOUNT, "first", null, T0));
        _links.Save(Link(profileId, LinkedProductType.LOAN, "third", null, T0.AddSeconds(20)));
        _links.Save(Link(Guid.NewGuid(), LinkedProductType.ACCOUNT, "other", null, T0));

        Assert.Equal(["first", "second", "third"],
            _links.FindByProfileIdOrderByCreatedAtAsc(profileId).Select(l => l.ProductNumber));
    }

    [Fact]
    public void ProductTypeFilterReturnsOnlyMatchingLinksOfTheProfile()
    {
        var profileId = Guid.NewGuid();
        _links.Save(Link(profileId, LinkedProductType.LOAN, "LN-1", null, T0));
        _links.Save(Link(profileId, LinkedProductType.ACCOUNT, "AC-1", null, T0.AddSeconds(1)));
        _links.Save(Link(profileId, LinkedProductType.LOAN, "LN-2", null, T0.AddSeconds(2)));
        _links.Save(Link(Guid.NewGuid(), LinkedProductType.LOAN, "LN-other", null, T0));

        Assert.Equal(["LN-1", "LN-2"],
            _links.FindByProfileIdAndProductTypeOrderByCreatedAtAsc(profileId, LinkedProductType.LOAN)
                .Select(l => l.ProductNumber));
        Assert.Empty(_links.FindByProfileIdAndProductTypeOrderByCreatedAtAsc(profileId, LinkedProductType.CARD));
    }

    [Fact]
    public void DuplicateProductNumbersForOneProfileAreAllowed()
    {
        var profileId = Guid.NewGuid();
        _links.Save(Link(profileId, LinkedProductType.ACCOUNT, "DUP-1", null, T0));
        _links.Save(Link(profileId, LinkedProductType.ACCOUNT, "DUP-1", null, T0.AddSeconds(1)));

        Assert.Equal(2, _links.FindByProfileIdOrderByCreatedAtAsc(profileId).Count);
    }

    [Fact]
    public void ProfileWithoutLinksYieldsEmptyList() =>
        Assert.Empty(_links.FindByProfileIdOrderByCreatedAtAsc(Guid.NewGuid()));
}
