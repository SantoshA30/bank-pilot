using BankPilot.Data;
using BankPilot.Notification.Entity;
using Microsoft.EntityFrameworkCore;

namespace BankPilot.Notification.Repository;

public class NotificationRepository(BankPilotDbContext db) : INotificationRepository
{
    public Entity.Notification? FindById(Guid id) => db.Set<Entity.Notification>().Find(id);

    public List<Entity.Notification> FindByProfileId(Guid profileId) =>
        db.Set<Entity.Notification>().Where(n => n.ProfileId == profileId).ToList();

    public bool ExistsByApplicationIdAndTypeAndReferenceKeyAndReadFalse(Guid applicationId, NotificationType type,
        string referenceKey) =>
        db.Set<Entity.Notification>().Any(n => n.ApplicationId == applicationId && n.Type == type
            && n.ReferenceKey == referenceKey && !n.Read);

    public long FindMaxSeq() =>
        db.Set<Entity.Notification>().Max(n => (long?)n.Seq) ?? 0L;

    public Entity.Notification Save(Entity.Notification notification)
    {
        if (db.Entry(notification).State == EntityState.Detached)
        {
            if (notification.NotificationId == Guid.Empty)
            {
                notification.NotificationId = Guid.NewGuid();
            }

            db.Set<Entity.Notification>().Add(notification);
        }

        db.SaveChanges();
        return notification;
    }
}

public class PriorityDetailRepository(BankPilotDbContext db) : IPriorityDetailRepository
{
    public PriorityDetail? FindById(Guid applicationId) => db.Set<PriorityDetail>().Find(applicationId);

    public PriorityDetail Save(PriorityDetail detail)
    {
        if (db.Entry(detail).State == EntityState.Detached)
        {
            var existing = db.Set<PriorityDetail>().Find(detail.ApplicationId);
            if (existing is null)
            {
                db.Set<PriorityDetail>().Add(detail);
            }
            else
            {
                db.Entry(existing).CurrentValues.SetValues(detail);
                detail = existing;
            }
        }

        db.SaveChanges();
        return detail;
    }

    public void DeleteById(Guid applicationId)
    {
        var existing = db.Set<PriorityDetail>().Find(applicationId);
        if (existing is not null)
        {
            db.Set<PriorityDetail>().Remove(existing);
            db.SaveChanges();
        }
    }
}
