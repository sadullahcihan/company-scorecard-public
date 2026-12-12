using System.Reflection;
using CompanyScorecard.Application.Common.Exceptions;
using CompanyScorecard.Application.Features.Customers.Constants;
using CompanyScorecard.Application.Features.ExpenseCategories.Constants;
using CompanyScorecard.Application.Features.Expenses.Constants;
using CompanyScorecard.Application.Features.Jobs.Constants;
using CompanyScorecard.Application.Features.Organizations.Constants;
using CompanyScorecard.Application.Features.Quotes.Constants;
using CompanyScorecard.Application.Features.Targets.Constants;
using CompanyScorecard.Application.Features.Users.Constants;
using CompanyScorecard.Application.Services;
using CompanyScorecard.Domain.Common;
using CompanyScorecard.Domain.Entities;
using CompanyScorecard.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;
using NArchitecture.Core.CrossCuttingConcerns.Exception.Types;
using Npgsql;

namespace CompanyScorecard.Persistence.Contexts;

public class ScorecardDbContext : DbContext
{
    /// <summary>Turkish ICU collation (tr-TR): <c>lower(x COLLATE turkish_icu)</c> folds İ/i and I/ı (AC-3, AC-8).</summary>
    public const string TurkishCollation = "turkish_icu";

    private const string UniqueViolation = "23505";
    private const string ForeignKeyViolation = "23503";

    private static readonly MethodInfo _applyTenantFilterMethod =
        typeof(ScorecardDbContext).GetMethod(nameof(ApplyTenantFilter), BindingFlags.NonPublic | BindingFlags.Instance)!;

    private readonly ICurrentUser _currentUser;
    private readonly TimeProvider _timeProvider;

    public ScorecardDbContext(DbContextOptions<ScorecardDbContext> options, ICurrentUser currentUser, TimeProvider timeProvider)
        : base(options)
    {
        _currentUser = currentUser;
        _timeProvider = timeProvider;
    }

    public DbSet<Organization> Organizations => Set<Organization>();

    public DbSet<User> Users => Set<User>();

    public DbSet<Customer> Customers => Set<Customer>();

    public DbSet<Quote> Quotes => Set<Quote>();

    public DbSet<QuoteRevision> QuoteRevisions => Set<QuoteRevision>();

    public DbSet<EventLog> EventLogs => Set<EventLog>();

    public DbSet<QuoteNumberCounter> QuoteNumberCounters => Set<QuoteNumberCounter>();

    public DbSet<Job> Jobs => Set<Job>();

    public DbSet<PlanItem> PlanItems => Set<PlanItem>();

    public DbSet<Invoice> Invoices => Set<Invoice>();

    public DbSet<Collection> Collections => Set<Collection>();

    public DbSet<JobNumberCounter> JobNumberCounters => Set<JobNumberCounter>();

    public DbSet<Expense> Expenses => Set<Expense>();

    public DbSet<ExpenseCategory> ExpenseCategories => Set<ExpenseCategory>();

    public DbSet<TargetYear> TargetYears => Set<TargetYear>();

    public DbSet<Target> Targets => Set<Target>();

    public DbSet<SignInThrottle> SignInThrottles => Set<SignInThrottle>();

    /// <summary>
    /// The tenant every query is restricted to. No signed-in user → <see cref="Guid.Empty"/>, which matches
    /// no row: tenant data is invisible by default.
    /// </summary>
    private Guid CurrentOrganizationId => _currentUser.OrganizationId ?? Guid.Empty;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ScorecardDbContext).Assembly);

        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (typeof(ITenantOwned).IsAssignableFrom(entityType.ClrType))
            {
                _applyTenantFilterMethod.MakeGenericMethod(entityType.ClrType).Invoke(this, [modelBuilder]);
            }
        }

        modelBuilder.HasCollation(TurkishCollation, locale: "tr-TR", provider: "icu", deterministic: true);
        modelBuilder.UseSnakeCaseNames();
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        PrepareChanges();
        try
        {
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }
        catch (DbUpdateException exception) when (Translate(exception) is { } translated)
        {
            throw translated;
        }
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        PrepareChanges();
        try
        {
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }
        catch (DbUpdateException exception) when (Translate(exception) is { } translated)
        {
            throw translated;
        }
    }

    /// <summary>
    /// A stale or concurrent quote, job or organization-profile write (<see cref="DbUpdateConcurrencyException"/>, or a duplicate revision
    /// number) → <see cref="ConcurrencyConflictException"/> (409, AC-7); a duplicate customer title
    /// that slipped past the rule check → <see cref="BusinessException"/> (400, AC-3). The details
    /// stay in the inner exception, never in the message.
    /// </summary>
    private static Exception? Translate(DbUpdateException exception)
    {
        if (exception is DbUpdateConcurrencyException concurrency)
        {
            var entities = concurrency.Entries.Select(entry => entry.Entity).ToList();
            var message = entities.Any(entity => entity is Organization) ? OrganizationsMessages.ConcurrencyConflict
                : entities.Any(entity => entity is User) ? UsersMessages.ConcurrencyConflict
                : entities.Any(entity => entity is Job) ? JobsMessages.ConcurrencyConflict
                : entities.Any(entity => entity is Expense) ? ExpensesMessages.ConcurrencyConflict
                : entities.Any(entity => entity is ExpenseCategory) ? ExpenseCategoriesMessages.ConcurrencyConflict
                : entities.Any(entity => entity is TargetYear or Target) ? TargetsMessages.ConcurrencyConflict
                : QuotesMessages.ConcurrencyConflict;
            return new ConcurrencyConflictException(message, concurrency);
        }

        if (exception.InnerException is PostgresException { SqlState: UniqueViolation } violation)
        {
            return violation.ConstraintName switch
            {
                QuoteRevisionConfiguration.NumberIndexName => new ConcurrencyConflictException(QuotesMessages.ConcurrencyConflict, exception),
                CustomerConfiguration.TitleIndexName => new BusinessException(CustomersMessages.TitleAlreadyExists),
                InvoiceConfiguration.ActivePlanItemIndexName => new ConcurrencyConflictException(JobsMessages.ConcurrencyConflict, exception),
                InvoiceConfiguration.NumberIndexName => new ValidationException(
                [
                    new ValidationExceptionModel { Property = "number", Errors = [JobsMessages.InvoiceNumberAlreadyUsed] },
                ]),
                JobConfiguration.NumberIndexName or JobConfiguration.QuoteIndexName => new ConcurrencyConflictException(JobsMessages.ConcurrencyConflict, exception),
                UserConfiguration.EmailKeyIndexName or UserConfiguration.EmailIndexName => new ValidationException(
                [
                    new ValidationExceptionModel { Property = "Email", Errors = [UsersMessages.EmailInUse] },
                ]),
                TargetYearConfiguration.UniqueIndexName or TargetConfiguration.UniqueIndexName => new ConcurrencyConflictException(TargetsMessages.ConcurrencyConflict, exception),
                ExpenseCategoryConfiguration.NameIndexName => new ValidationException(
                [
                    new ValidationExceptionModel { Property = "Name", Errors = [ExpenseCategoriesMessages.NameAlreadyExists] },
                ]),
                _ => null,
            };
        }

        // A category referenced by an expense cannot be deleted even when the request raced a concurrent create (AC-11);
        // an expense written against a category that vanished meanwhile is a validation error on the category field.
        if (exception.InnerException is PostgresException { SqlState: ForeignKeyViolation, ConstraintName: ExpenseConfiguration.CategoryForeignKeyName })
        {
            return exception.Entries.Any(entry => entry.Entity is ExpenseCategory)
                ? new BusinessException(ExpenseCategoriesMessages.CategoryInUse)
                : new ValidationException([new ValidationExceptionModel { Property = "categoryId", Errors = [ExpensesMessages.CategoryNotFound] }]);
        }

        return null;
    }

    /// <summary>Global tenant filter on every <see cref="ITenantOwned"/> entity (docs/architecture.md, Multi-tenancy).</summary>
    private void ApplyTenantFilter<TEntity>(ModelBuilder modelBuilder)
        where TEntity : class, ITenantOwned
    {
        modelBuilder.Entity<TEntity>().HasQueryFilter(entity => entity.OrganizationId == CurrentOrganizationId);
    }

    /// <summary>
    /// Invoices and collections are facts (spec 0009 requirement 12): never deleted, and updated only once, to set
    /// the three cancel columns on a row that is not cancelled yet. The database trigger is the second layer.
    /// </summary>
    private void RefuseFactEdits()
    {
        foreach (var entry in ChangeTracker.Entries().Where(e => e.Entity is Invoice or Collection))
        {
            if (entry.State == EntityState.Deleted)
            {
                throw new InvalidOperationException($"A {entry.Entity.GetType().Name} is a fact and cannot be deleted.");
            }

            if (entry.State != EntityState.Modified)
            {
                continue;
            }

            var alreadyCancelled = entry.Property(nameof(Invoice.CancelledAt)).OriginalValue is not null;
            var editsAnythingElse = entry.Properties.Any(p => p.IsModified && !_factCancelColumns.Contains(p.Metadata.Name));
            if (alreadyCancelled || editsAnythingElse)
            {
                throw new InvalidOperationException($"A {entry.Entity.GetType().Name} is a fact: only its one cancellation may be saved.");
            }
        }
    }

    private static readonly HashSet<string> _factCancelColumns =
        [nameof(Invoice.CancelledAt), nameof(Invoice.CancelledByUserId), nameof(Invoice.CancelReason), nameof(Entity.UpdatedAt)];

    private void PrepareChanges()
    {
        // Append-only guard (AC-9, BR-3, BR-14): the second layer next to the database triggers.
        foreach (var entry in ChangeTracker.Entries<IAppendOnly>())
        {
            if (entry.State is EntityState.Modified or EntityState.Deleted)
            {
                throw new InvalidOperationException(
                    $"A {entry.Entity.GetType().Name} is append-only and cannot be changed or deleted.");
            }
        }

        RefuseFactEdits();

        var now = _timeProvider.GetUtcNow();
        var currentOrganizationId = _currentUser.OrganizationId;

        foreach (var entry in ChangeTracker.Entries<Entity>())
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    if (entry.Entity.Id == Guid.Empty)
                    {
                        entry.Entity.Id = Guid.CreateVersion7(now);
                    }

                    // Application code never sets it; only seeders backdate demo data.
                    if (entry.Entity.CreatedAt == default)
                    {
                        entry.Entity.CreatedAt = now;
                    }

                    break;
                case EntityState.Modified:
                    entry.Entity.UpdatedAt = now;
                    entry.Property(e => e.CreatedAt).IsModified = false;
                    break;
            }
        }

        foreach (var entry in ChangeTracker.Entries<ITenantOwned>())
        {
            switch (entry.State)
            {
                case EntityState.Added:
                    if (currentOrganizationId is { } organizationId)
                    {
                        // Stamped from the token; any value a caller supplied is overwritten.
                        entry.Entity.OrganizationId = organizationId;
                    }
                    else if (entry.Entity.OrganizationId == Guid.Empty)
                    {
                        throw new InvalidOperationException(
                            $"A {entry.Entity.GetType().Name} cannot be saved without an organization.");
                    }

                    break;
                case EntityState.Modified:
                    var organizationProperty = entry.Property(e => e.OrganizationId);
                    if (organizationProperty.IsModified && organizationProperty.CurrentValue != organizationProperty.OriginalValue)
                    {
                        throw new InvalidOperationException(
                            $"The organization of a {entry.Entity.GetType().Name} cannot be changed.");
                    }

                    organizationProperty.IsModified = false;
                    break;
            }
        }
    }
}
