using BankPilot.Data;
using BankPilot.Profile.Entity;
using Microsoft.EntityFrameworkCore;

namespace BankPilot.Profile.Repository;

public class ProfileRepository(BankPilotDbContext db) : IProfileRepository
{
    public Entity.Profile? FindById(Guid id) => db.Set<Entity.Profile>().Find(id);

    public bool ExistsById(Guid id) => db.Set<Entity.Profile>().Any(p => p.ProfileId == id);

    public Entity.Profile Save(Entity.Profile profile)
    {
        if (db.Entry(profile).State == EntityState.Detached)
        {
            db.Set<Entity.Profile>().Add(profile);
        }

        db.SaveChanges();
        return profile;
    }

    public long Count() => db.Set<Entity.Profile>().LongCount();
}

public class LinkedProductRepository(BankPilotDbContext db) : ILinkedProductRepository
{
    public LinkedProduct Save(LinkedProduct link)
    {
        if (db.Entry(link).State == EntityState.Detached)
        {
            db.Set<LinkedProduct>().Add(link);
        }

        db.SaveChanges();
        return link;
    }

    public LinkedProduct? FindById(Guid id) => db.Set<LinkedProduct>().Find(id);

    public List<LinkedProduct> FindByProfileIdOrderByCreatedAtAsc(Guid profileId) =>
        db.Set<LinkedProduct>().Where(l => l.ProfileId == profileId).AsEnumerable().OrderBy(l => l.CreatedAt).ToList();

    public List<LinkedProduct> FindByProfileIdAndProductTypeOrderByCreatedAtAsc(Guid profileId,
        LinkedProductType productType) =>
        db.Set<LinkedProduct>().Where(l => l.ProfileId == profileId && l.ProductType == productType)
            .AsEnumerable().OrderBy(l => l.CreatedAt).ToList();
}
