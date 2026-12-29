using BankPilot.Profile.Entity;

namespace BankPilot.Profile.Repository;

public interface IProfileRepository
{
    Entity.Profile? FindById(Guid id);

    bool ExistsById(Guid id);

    Entity.Profile Save(Entity.Profile profile);

    long Count();
}

public interface ILinkedProductRepository
{
    LinkedProduct Save(LinkedProduct link);

    LinkedProduct? FindById(Guid id);

    List<LinkedProduct> FindByProfileIdOrderByCreatedAtAsc(Guid profileId);

    List<LinkedProduct> FindByProfileIdAndProductTypeOrderByCreatedAtAsc(Guid profileId, LinkedProductType productType);
}
