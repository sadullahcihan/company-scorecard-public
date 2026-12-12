using Microsoft.Extensions.DependencyInjection;

namespace CompanyScorecard.Infrastructure;

/// <summary>Adapters for outside services (e-mail, Excel import, background jobs) register here; none yet (plan 0005).</summary>
public static class InfrastructureServiceRegistration
{
    public static IServiceCollection AddInfrastructureServices(this IServiceCollection services) => services;
}
