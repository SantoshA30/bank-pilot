using BankPilot.Auth.Entity;

namespace BankPilot.Auth.Repository;

/// <summary>Scope that rolls back on Dispose unless <see cref="Commit"/> was called (replaces @Transactional).</summary>
public interface IRepositoryTransaction : IDisposable
{
    void Commit();
}

public interface IUserRepository
{
    User? FindByUsername(string username);

    User? FindByApiKeyHash(string apiKeyHash);

    User? FindById(Guid id);

    bool ExistsByUsername(string username);

    User Save(User user);

    User SaveAndFlush(User user);

    long Count();

    IRepositoryTransaction BeginTransaction();
}
