using Carter;
using ModularBlazor.Module.ERP.HR.Web.Endpoints;

namespace ModularBlazor.Module.ERP.HR.Web;

public sealed class HRRoutes : ICarterModule
{
    public void AddRoutes(IEndpointRouteBuilder app)
    {
        // Problem details for domain rules and lost races, on the module's own groups (module code, unloads with it).
        // One tag keeps one typed client (HRClient) for the module.
        EmployeeEndpoints.Map(app.MapGroup("/employees").WithTags("HR").AddEndpointFilter<HRProblemsFilter>());
        ContractEndpoints.Map(app.MapGroup("/contracts").WithTags("HR").AddEndpointFilter<HRProblemsFilter>());
        LeaveSetupEndpoints.Map(app.MapGroup("/leave-setup").WithTags("HR").AddEndpointFilter<HRProblemsFilter>());
        LeaveEndpoints.Map(app.MapGroup("/leave").WithTags("HR").AddEndpointFilter<HRProblemsFilter>());
        AttendanceEndpoints.Map(app.MapGroup("/attendance").WithTags("HR").AddEndpointFilter<HRProblemsFilter>());
    }
}
