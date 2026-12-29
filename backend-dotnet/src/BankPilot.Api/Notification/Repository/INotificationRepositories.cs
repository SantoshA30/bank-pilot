using BankPilot.Notification.Entity;

namespace BankPilot.Notification.Repository;

public interface INotificationRepository
{
    Entity.Notification? FindById(Guid id);

    List<Entity.Notification> FindByProfileId(Guid profileId);

    bool ExistsByApplicationIdAndTypeAndReferenceKeyAndReadFalse(Guid applicationId, NotificationType type,
        string referenceKey);

    long FindMaxSeq();

    Entity.Notification Save(Entity.Notification notification);
}

public interface IPriorityDetailRepository
{
    PriorityDetail? FindById(Guid applicationId);

    PriorityDetail Save(PriorityDetail detail);

    void DeleteById(Guid applicationId);
}
