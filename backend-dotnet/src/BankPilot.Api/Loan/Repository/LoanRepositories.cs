using BankPilot.Data;
using BankPilot.Loan.Entity;
using Microsoft.EntityFrameworkCore;

namespace BankPilot.Loan.Repository;

public interface ILoanApplicationRepository
{
    LoanApplication Save(LoanApplication application);

    LoanApplication? FindById(Guid applicationId);

    bool ExistsById(Guid applicationId);

    long Count();

    bool ExistsByLoanAccountNumber(string loanAccountNumber);

    List<LoanApplication> FindByStatusIn(IEnumerable<ApplicationStatus> statuses);
}

public interface ILoanDocumentRepository
{
    LoanDocument Save(LoanDocument document);

    LoanDocument? FindById(Guid documentId);

    List<LoanDocument> FindByApplicationIdOrderByUploadedAtAsc(Guid applicationId);

    bool ExistsByApplicationIdAndDocumentType(Guid applicationId, DocumentType documentType);

    List<DocumentType> FindDistinctDocumentTypesByApplicationId(Guid applicationId);
}

public interface ILoanProductRepository
{
    LoanProduct Save(LoanProduct product);

    List<LoanProduct> SaveAll(IEnumerable<LoanProduct> products);

    LoanProduct? FindById(string productId);

    long Count();

    List<LoanProduct> FindByCategoryOrderByProductIdAsc(LoanCategory category);

    List<LoanProduct> FindAllByOrderByProductIdAsc();
}

/// <summary>Runs several saves (and event handlers writing through the same context) atomically, like Spring's @Transactional.</summary>
public interface ILoanTransaction
{
    T Execute<T>(Func<T> action);
}

public sealed class LoanApplicationRepository(BankPilotDbContext db) : ILoanApplicationRepository
{
    public LoanApplication Save(LoanApplication application)
    {
        if (application.ApplicationId == Guid.Empty)
        {
            application.ApplicationId = Guid.NewGuid();
        }

        var entry = db.Entry(application);
        if (entry.State == EntityState.Detached)
        {
            db.Add(application);
        }
        else
        {
            db.ChangeTracker.DetectChanges();
            if (entry.State == EntityState.Modified)
            {
                application.Version++;
            }
        }

        db.SaveChanges();
        return application;
    }

    public LoanApplication? FindById(Guid applicationId) => db.Set<LoanApplication>().Find(applicationId);

    public bool ExistsById(Guid applicationId) =>
        db.Set<LoanApplication>().Any(a => a.ApplicationId == applicationId);

    public long Count() => db.Set<LoanApplication>().LongCount();

    public bool ExistsByLoanAccountNumber(string loanAccountNumber) =>
        db.Set<LoanApplication>().Any(a => a.LoanAccountNumber == loanAccountNumber);

    public List<LoanApplication> FindByStatusIn(IEnumerable<ApplicationStatus> statuses)
    {
        var wanted = statuses.ToList();
        return db.Set<LoanApplication>().Where(a => wanted.Contains(a.Status)).ToList();
    }
}

public sealed class LoanDocumentRepository(BankPilotDbContext db) : ILoanDocumentRepository
{
    public LoanDocument Save(LoanDocument document)
    {
        if (document.DocumentId == Guid.Empty)
        {
            document.DocumentId = Guid.NewGuid();
        }

        if (db.Entry(document).State == EntityState.Detached)
        {
            db.Add(document);
        }

        db.SaveChanges();
        return document;
    }

    public LoanDocument? FindById(Guid documentId) => db.Set<LoanDocument>().Find(documentId);

    public List<LoanDocument> FindByApplicationIdOrderByUploadedAtAsc(Guid applicationId) =>
        db.Set<LoanDocument>().Where(d => d.ApplicationId == applicationId).AsEnumerable()
            .OrderBy(d => d.UploadedAt).ToList();

    public bool ExistsByApplicationIdAndDocumentType(Guid applicationId, DocumentType documentType) =>
        db.Set<LoanDocument>().Any(d => d.ApplicationId == applicationId && d.DocumentType == documentType);

    public List<DocumentType> FindDistinctDocumentTypesByApplicationId(Guid applicationId) =>
        db.Set<LoanDocument>().Where(d => d.ApplicationId == applicationId)
            .Select(d => d.DocumentType).Distinct().ToList();
}

public sealed class LoanProductRepository(BankPilotDbContext db) : ILoanProductRepository
{
    public LoanProduct Save(LoanProduct product)
    {
        if (db.Entry(product).State == EntityState.Detached)
        {
            if (db.Set<LoanProduct>().Any(p => p.ProductId == product.ProductId))
            {
                db.Update(product);
            }
            else
            {
                db.Add(product);
            }
        }

        db.SaveChanges();
        return product;
    }

    public List<LoanProduct> SaveAll(IEnumerable<LoanProduct> products)
    {
        var list = products.ToList();
        foreach (var product in list)
        {
            if (db.Entry(product).State == EntityState.Detached)
            {
                if (db.Set<LoanProduct>().Any(p => p.ProductId == product.ProductId))
                {
                    db.Update(product);
                }
                else
                {
                    db.Add(product);
                }
            }
        }

        db.SaveChanges();
        return list;
    }

    public LoanProduct? FindById(string productId) => db.Set<LoanProduct>().Find(productId);

    public long Count() => db.Set<LoanProduct>().LongCount();

    public List<LoanProduct> FindByCategoryOrderByProductIdAsc(LoanCategory category) =>
        db.Set<LoanProduct>().Where(p => p.Category == category).AsEnumerable()
            .OrderBy(p => p.ProductId, StringComparer.Ordinal).ToList();

    public List<LoanProduct> FindAllByOrderByProductIdAsc() =>
        db.Set<LoanProduct>().AsEnumerable().OrderBy(p => p.ProductId, StringComparer.Ordinal).ToList();
}

public sealed class LoanTransaction(BankPilotDbContext db) : ILoanTransaction
{
    public T Execute<T>(Func<T> action)
    {
        if (db.Database.CurrentTransaction is not null)
        {
            return action();
        }

        using var transaction = db.Database.BeginTransaction();
        var result = action();
        transaction.Commit();
        return result;
    }
}
