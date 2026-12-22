using Microsoft.Extensions.DependencyInjection;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.HR.Infrastructure.Data;
using ModularBlazor.Module.ERP.HR.Infrastructure.Http;
using ModularBlazor.Module.ERP.HR.UseCases;

namespace ModularBlazor.Module.ERP.HR.Infrastructure;

public static class InfrastructureServiceExtensions
{
    /// <summary>
    /// The module's data access, in the module's own container: the tenant DbContext, and through it
    /// <c>IRepository&lt;T&gt;</c> / <c>IReadRepository&lt;T&gt;</c> for every aggregate root, and the integration events
    /// (outbox to publish, inbox the host delivers subscribed events to). The connection comes from the tenant.
    /// </summary>
    public static IServiceCollection AddInfrastructureServices(this IServiceCollection services)
    {
        services.AddTenantDbContext<HRDbContext>();
        services.AddIntegrationEvents<HRDbContext>(o => o.Source = "erp-hr");
        services.AddHttpContextAccessor();
        services.AddHttpClient<ICompanyLookup, MasterDataCompanyLookup>();
        services.AddHttpClient<IUnitLookup, OrganizationUnitLookup>();
        return services;
    }
}
