using CompanyScorecard.Application.Features.Auth.Rules;
using CompanyScorecard.Application.Features.Customers.Profiles;
using CompanyScorecard.Application.Features.Customers.Rules;
using CompanyScorecard.Application.Features.ExpenseCategories;
using CompanyScorecard.Application.Features.ExpenseCategories.Rules;
using CompanyScorecard.Application.Features.Expenses;
using CompanyScorecard.Application.Features.Expenses.Profiles;
using CompanyScorecard.Application.Features.Expenses.Rules;
using CompanyScorecard.Application.Features.Jobs;
using CompanyScorecard.Application.Features.Jobs.Profiles;
using CompanyScorecard.Application.Features.Jobs.Rules;
using CompanyScorecard.Application.Features.Organizations;
using CompanyScorecard.Application.Features.Quotes;
using CompanyScorecard.Application.Features.Quotes.Profiles;
using CompanyScorecard.Application.Features.Quotes.Rules;
using CompanyScorecard.Application.Features.Targets;
using CompanyScorecard.Application.Features.Users;
using CompanyScorecard.Application.Features.Users.Rules;
using CompanyScorecard.Application.Pipelines;
using CompanyScorecard.Application.Services;
using CompanyScorecard.Application.Services.AfterCommit;
using CompanyScorecard.Application.Services.SignIn;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NArchitecture.Core.Application.Pipelines.Validation;
using NArchitecture.Core.Mediator.DependencyInjection;

namespace CompanyScorecard.Application;

public static class ApplicationServiceRegistration
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddMediator(configuration =>
        {
            configuration.Lifetime = ServiceLifetime.Scoped;
            configuration.RegisterServicesFromAssembly(typeof(ApplicationServiceRegistration).Assembly);

            // Fixed order (known trap T-6; asserted by an architecture test): registration order is
            // execution order, outermost first. Not AddNArchitecturePipelines(): its order is
            // authorization → caching → logging → validation → transaction.
            configuration.AddOpenBehavior(typeof(AuthorizationBehavior<,>));
            configuration.AddOpenBehavior(typeof(RequestValidationBehavior<,>));
            configuration.AddOpenBehavior(typeof(TransactionBehavior<,>));
            configuration.AddOpenBehavior(typeof(LoggingBehavior<,>));
        });

        services.AddValidatorsFromAssembly(typeof(ApplicationServiceRegistration).Assembly, ServiceLifetime.Scoped);
        services.AddScoped<ISessionValidator, SessionValidator>();
        services.AddScoped<AuthBusinessRules>();
        services.AddScoped<ISignInThrottle, SignInThrottle>();
        services.AddScoped<IAfterCommitActions, AfterCommitActions>();
        services.AddScoped<CustomerBusinessRules>();
        services.AddSingleton<CustomerMapper>();
        services.AddScoped<QuoteBusinessRules>();
        services.AddSingleton<QuoteMapper>();
        services.AddScoped<QuoteReader>();
        services.AddScoped<QuoteEventWriter>();
        services.AddScoped<JobBusinessRules>();
        services.AddSingleton<JobMapper>();
        services.AddScoped<JobAccessScope>();
        services.AddScoped<JobReader>();
        services.AddScoped<JobEventWriter>();
        services.AddScoped<ExpenseBusinessRules>();
        services.AddScoped<ExpenseCategoryBusinessRules>();
        services.AddSingleton<ExpenseMapper>();
        services.AddScoped<ExpenseReader>();
        services.AddScoped<ExpenseCategoryReader>();
        services.AddScoped<ExpenseEventWriter>();
        services.AddScoped<OrganizationEventWriter>();
        services.AddScoped<TargetEventWriter>();
        services.AddScoped<TargetYearReader>();
        services.AddScoped<UserAdminRules>();
        services.AddScoped<UserEventWriter>();
        services.AddScoped<UserListReader>();
        services.AddScoped<IOrganizationCalendar, OrganizationCalendar>();
        services.TryAddSingleton(TimeProvider.System);
        return services;
    }
}
