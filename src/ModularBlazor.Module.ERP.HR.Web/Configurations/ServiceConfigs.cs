using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.HR.Infrastructure;
using ModularBlazor.Module.ERP.HR.UseCases;
using ModularBlazor.Module.ERP.HR.UseCases.Companies;
using ModularBlazor.Module.ERP.HR.UseCases.Attendance;
using ModularBlazor.Module.ERP.HR.UseCases.Employees;
using ModularBlazor.Module.ERP.HR.UseCases.Leave;

namespace ModularBlazor.Module.ERP.HR.Web.Configurations;

public static class ServiceConfigs
{
    public static IServiceCollection AddServiceConfigs(this IServiceCollection services, IConfiguration settings)
    {
        services.Configure<HROptions>(settings.GetSection("HR"));
        services.AddInfrastructureServices();
        services.AddScoped<CompanyDirectory>();
        services.AddScoped<WorkingCalendar>();
        services.AddScoped<UnpaidLeaveCalculator>();
        services.TryAddSingleton(TimeProvider.System);

        // Integration event handlers, by pattern; the same patterns are the manifest's Subscriptions.
        services.AddIntegrationHandler<CompanyChangedHandler>(HREvents.CompanyChanged);
        services.AddIntegrationHandler<UnitMovedHandler>(HREvents.UnitMoved);

        services.AddMediatorSourceGen();
        return services;
    }
}
