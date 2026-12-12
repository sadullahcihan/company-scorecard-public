using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Services.Repositories;
using CompanyScorecard.Persistence.Contexts;
using CompanyScorecard.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CompanyScorecard.Persistence;

public static class PersistenceServiceRegistration
{
    public static IServiceCollection AddPersistenceServices(this IServiceCollection services, string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddDbContext<ScorecardDbContext>(options => options.UseNpgsql(connectionString));
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<ISignInThrottleRepository, SignInThrottleRepository>();
        services.AddScoped<IUserAdminLock, UserAdminLock>();
        services.AddScoped<IOrganizationRepository, OrganizationRepository>();
        services.AddScoped<ICustomerRepository, CustomerRepository>();
        services.AddScoped<IQuoteRepository, QuoteRepository>();
        services.AddScoped<IEventLogRepository, EventLogRepository>();
        services.AddScoped<IQuoteNumberAllocator, QuoteNumberAllocator>();
        services.AddScoped<IScorecardRepository, ScorecardRepository>();
        services.AddScoped<IJobRepository, JobRepository>();
        services.AddScoped<IJobNumberAllocator, JobNumberAllocator>();
        services.AddScoped<IExpenseRepository, ExpenseRepository>();
        services.AddScoped<ITargetRepository, TargetRepository>();
        services.AddScoped<IExpenseCategoryRepository, ExpenseCategoryRepository>();
        return services;
    }
}
