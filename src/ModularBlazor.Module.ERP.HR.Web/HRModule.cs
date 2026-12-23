using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using soft.square.net.WebApi.Contracts;
using ModularBlazor.Module.ERP.HR.Web.Configurations;

namespace ModularBlazor.Module.ERP.HR.Web;

public sealed class HRModule : IRuntimeModule
{
    public ModuleManifest Manifest { get; } = new("erp-hr", "Human resources", "0.2.0", "erp-hr")
    {
        Description = "ERP human resources: a company's employees, their departments (Organization units) and managers. Leave and attendance follow.",
        DefaultSettings = new Dictionary<string, string?> { ["HR:ApiBaseUrl"] = "" },
        Permissions = HRPermissions.All,
        Subscriptions = HREvents.Subscriptions
    };

    public void ConfigureServices(IServiceCollection services, IConfiguration settings) => services.AddServiceConfigs(settings);
}
