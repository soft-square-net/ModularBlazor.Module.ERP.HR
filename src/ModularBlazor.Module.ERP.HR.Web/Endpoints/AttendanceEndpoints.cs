using ModularBlazor.Module.ERP.HR.UseCases.Attendance;

namespace ModularBlazor.Module.ERP.HR.Web.Endpoints;

/// <summary>Monthly attendance totals: see a month, enter or import them, close the month (which sends them to Payroll) or reopen it.</summary>
public static class AttendanceEndpoints
{
    public sealed record AttendanceEdit(int? Version, AttendanceInput Input);
    public sealed record AttendanceImport(IReadOnlyList<AttendanceImportRow> Rows);

    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/{company}/{year:int}/{month:int}", GetAsync).RequirePermission(HRPermissions.AttendanceRead).WithName("HR_GetAttendanceMonth");
        group.MapPut("/{company}/{year:int}/{month:int}/{employee}", SaveAsync).RequirePermission(HRPermissions.AttendanceWrite).WithName("HR_SaveAttendance");
        group.MapPost("/{company}/{year:int}/{month:int}/import", ImportAsync).RequirePermission(HRPermissions.AttendanceWrite).WithName("HR_ImportAttendance");
        group.MapPost("/{company}/{year:int}/{month:int}/close", CloseAsync).RequirePermission(HRPermissions.AttendanceClose).WithName("HR_CloseAttendance");
        group.MapPost("/{company}/{year:int}/{month:int}/reopen", ReopenAsync).RequirePermission(HRPermissions.AttendanceClose).WithName("HR_ReopenAttendance");
    }

    private static async Task<Results<Ok<AttendanceMonthDto>, ProblemHttpResult>> GetAsync(string company, int year, int month, ISender sender, CancellationToken ct) =>
        (await sender.Send(new GetAttendanceMonthQuery(company, year, month), ct)).ToOkResult();

    private static async Task<Results<Ok<AttendanceRowDto>, ProblemHttpResult>> SaveAsync(
        string company, int year, int month, string employee, AttendanceEdit b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new SaveAttendanceCommand(company, year, month, employee, b.Version, b.Input), ct)).ToOkResult();

    private static async Task<Results<Ok<AttendanceImportDto>, ProblemHttpResult>> ImportAsync(
        string company, int year, int month, AttendanceImport b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ImportAttendanceCommand(company, year, month, b.Rows), ct)).ToOkResult();

    private static async Task<Results<Ok<AttendancePeriodDto>, ProblemHttpResult>> CloseAsync(string company, int year, int month, ISender sender, CancellationToken ct) =>
        (await sender.Send(new CloseAttendanceCommand(company, year, month), ct)).ToOkResult();

    private static async Task<Results<Ok<AttendancePeriodDto>, ProblemHttpResult>> ReopenAsync(string company, int year, int month, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ReopenAttendanceCommand(company, year, month), ct)).ToOkResult();
}
