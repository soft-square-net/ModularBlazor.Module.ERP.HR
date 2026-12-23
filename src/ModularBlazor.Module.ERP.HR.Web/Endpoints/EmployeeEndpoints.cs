using ModularBlazor.Module.ERP.HR.UseCases.Employees;

namespace ModularBlazor.Module.ERP.HR.Web.Endpoints;

public static class EmployeeEndpoints
{
    public sealed record NewEmployee(string Number, EmployeeInput Input);
    public sealed record EmployeeEdit(int Version, EmployeeInput Input);

    /// <param name="Status">"active", "on-leave" or "left".</param>
    public sealed record StatusChange(int Version, string Status, DateOnly? LeftOn, string? Reason);

    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/{company}", ListAsync).RequirePermission(HRPermissions.EmployeesRead).WithName("HR_ListEmployees");
        group.MapGet("/{company}/{number}", GetAsync).RequirePermission(HRPermissions.EmployeesRead).WithName("HR_GetEmployee");
        group.MapPost("/{company}", CreateAsync).RequirePermission(HRPermissions.EmployeesWrite).WithName("HR_CreateEmployee");
        group.MapPut("/{company}/{number}", UpdateAsync).RequirePermission(HRPermissions.EmployeesWrite).WithName("HR_UpdateEmployee");
        group.MapPost("/{company}/{number}/status", ChangeStatusAsync).RequirePermission(HRPermissions.EmployeesWrite).WithName("HR_ChangeEmployeeStatus");
        group.MapPost("/{company}/replay", ReplayAsync).RequirePermission(HRPermissions.Replay).WithName("HR_ReplayEmployees");
    }

    private static async Task<Results<Ok<EmployeePage>, ProblemHttpResult>> ListAsync(
        string company, ISender sender, CancellationToken ct, string? search = null, string? status = null, int page = 1, int pageSize = 20) =>
        (await sender.Send(new ListEmployeesQuery(company, search, status, page, pageSize), ct)).ToOkResult();

    private static async Task<Results<Ok<EmployeeDto>, ProblemHttpResult>> GetAsync(string company, string number, ISender sender, CancellationToken ct) =>
        (await sender.Send(new GetEmployeeQuery(company, number), ct)).ToOkResult();

    private static async Task<Results<Created<EmployeeDto>, ProblemHttpResult>> CreateAsync(string company, NewEmployee b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new CreateEmployeeCommand(company, b.Number, b.Input), ct)).ToCreatedResult(e => $"employees/{e.CompanyCode}/{e.Number}");

    private static async Task<Results<Ok<EmployeeDto>, ProblemHttpResult>> UpdateAsync(string company, string number, EmployeeEdit b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new UpdateEmployeeCommand(company, number, b.Version, b.Input), ct)).ToOkResult();

    private static async Task<Results<Ok<EmployeeDto>, ProblemHttpResult>> ChangeStatusAsync(string company, string number, StatusChange b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ChangeEmployeeStatusCommand(company, number, b.Version, b.Status, b.LeftOn, b.Reason), ct)).ToOkResult();

    private static async Task<Results<Ok<ReplayDto>, ProblemHttpResult>> ReplayAsync(string company, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ReplayEmployeesCommand(company), ct)).ToOkResult();
}
