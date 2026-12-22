using ModularBlazor.Module.ERP.HR.UseCases.Leave;

namespace ModularBlazor.Module.ERP.HR.Web.Endpoints;

/// <summary>Leave types and their entitlement, the weekly days off, and public holidays of a company.</summary>
public static class LeaveSetupEndpoints
{
    public sealed record NewLeaveType(string Code, LeaveTypeInput Input);
    public sealed record LeaveTypeEdit(int Version, LeaveTypeInput Input, bool IsActive);
    public sealed record SettingsEdit(int Version, IReadOnlyList<int> DaysOff);
    public sealed record NewHoliday(DateOnly Date, string? NameEn, string? NameAr);

    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/{company}/types", ListTypesAsync).RequirePermission(HRPermissions.LeaveRead).WithName("HR_ListLeaveTypes");
        group.MapPost("/{company}/types", CreateTypeAsync).RequirePermission(HRPermissions.LeaveManage).WithName("HR_CreateLeaveType");
        group.MapPut("/{company}/types/{code}", UpdateTypeAsync).RequirePermission(HRPermissions.LeaveManage).WithName("HR_UpdateLeaveType");
        group.MapGet("/{company}/settings", GetSettingsAsync).RequirePermission(HRPermissions.LeaveRead).WithName("HR_GetLeaveSettings");
        group.MapPut("/{company}/settings", UpdateSettingsAsync).RequirePermission(HRPermissions.LeaveManage).WithName("HR_UpdateLeaveSettings");
        group.MapGet("/{company}/holidays", ListHolidaysAsync).RequirePermission(HRPermissions.LeaveRead).WithName("HR_ListHolidays");
        group.MapPost("/{company}/holidays", AddHolidayAsync).RequirePermission(HRPermissions.LeaveManage).WithName("HR_AddHoliday");
        group.MapDelete("/{company}/holidays/{date}", RemoveHolidayAsync).RequirePermission(HRPermissions.LeaveManage).WithName("HR_RemoveHoliday");
    }

    private static async Task<Results<Ok<IReadOnlyList<LeaveTypeDto>>, ProblemHttpResult>> ListTypesAsync(string company, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ListLeaveTypesQuery(company), ct)).ToOkResult();

    private static async Task<Results<Created<LeaveTypeDto>, ProblemHttpResult>> CreateTypeAsync(string company, NewLeaveType b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new CreateLeaveTypeCommand(company, b.Code, b.Input), ct)).ToCreatedResult(t => $"leave-setup/{t.CompanyCode}/types/{t.Code}");

    private static async Task<Results<Ok<LeaveTypeDto>, ProblemHttpResult>> UpdateTypeAsync(string company, string code, LeaveTypeEdit b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new UpdateLeaveTypeCommand(company, code, b.Version, b.Input, b.IsActive), ct)).ToOkResult();

    private static async Task<Results<Ok<LeaveSettingsDto>, ProblemHttpResult>> GetSettingsAsync(string company, ISender sender, CancellationToken ct) =>
        (await sender.Send(new GetLeaveSettingsQuery(company), ct)).ToOkResult();

    private static async Task<Results<Ok<LeaveSettingsDto>, ProblemHttpResult>> UpdateSettingsAsync(string company, SettingsEdit b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new UpdateLeaveSettingsCommand(company, b.Version, b.DaysOff), ct)).ToOkResult();

    private static async Task<Results<Ok<IReadOnlyList<HolidayDto>>, ProblemHttpResult>> ListHolidaysAsync(string company, int year, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ListHolidaysQuery(company, year), ct)).ToOkResult();

    private static async Task<Results<Ok<HolidayDto>, ProblemHttpResult>> AddHolidayAsync(string company, NewHoliday b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new AddHolidayCommand(company, b.Date, b.NameEn, b.NameAr), ct)).ToOkResult();

    private static async Task<Results<NoContent, ProblemHttpResult>> RemoveHolidayAsync(string company, DateOnly date, ISender sender, CancellationToken ct) =>
        (await sender.Send(new RemoveHolidayCommand(company, date), ct)).ToNoContentResult();
}
