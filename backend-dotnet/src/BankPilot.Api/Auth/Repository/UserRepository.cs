using BankPilot.Auth.Entity;
using BankPilot.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace BankPilot.Auth.Repository;

public class UserRepository(BankPilotDbContext db) : IUserRepository
{
    public User? FindByUsername(string username) => db.Set<User>().FirstOrDefault(u => u.Username == username);

    public User? FindByApiKeyHash(string apiKeyHash) =>
        db.Set<User>().FirstOrDefault(u => u.ApiKeyHash == apiKeyHash);

    public User? FindById(Guid id) => db.Set<User>().Find(id);

    public bool ExistsByUsername(string username) => db.Set<User>().Any(u => u.Username == username);

    public User Save(User user)
    {
        if (db.Entry(user).State == EntityState.Detached)
        {
            db.Set<User>().Add(user);
        }

        db.SaveChanges();
        return user;
    }

    public User SaveAndFlush(User user) => Save(user);

    public long Count() => db.Set<User>().LongCount();

    public IRepositoryTransaction BeginTransaction() =>
        db.Database.CurrentTransaction is not null ? new NoOpTransaction() : new EfTransaction(db.Database.BeginTransaction());

    private sealed class EfTransaction(IDbContextTransaction tx) : IRepositoryTransaction
    {
        public void Commit() => tx.Commit();

        public void Dispose() => tx.Dispose();
    }

    private sealed class NoOpTransaction : IRepositoryTransaction
    {
        public void Commit()
        {
        }

        public void Dispose()
        {
        }
    }
}
