using ModularBlazor.Module.ERP.HR.UseCases.Leave;

namespace ModularBlazor.Module.ERP.HR.Web.Endpoints;

/// <summary>Leave requests: make, submit, approve or reject, cancel; an employee's balances; the approval queue and the calendar.</summary>
public static class LeaveEndpoints
{
    public sealed record NewLeaveRequest(LeaveInput Input);
    public sealed record LeaveRequestEdit(int Version, LeaveInput Input);
    public sealed record VersionOnly(int Version);
    public sealed record Decision(int Version, string? Note);

    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/{company}/pending", PendingAsync).RequirePermission(HRPermissions.LeaveRead).WithName("HR_ListPendingLeave");
        group.MapGet("/{company}/calendar", CalendarAsync).RequirePermission(HRPermissions.LeaveRead).WithName("HR_LeaveCalendar");
        group.MapGet("/{company}/{employee}/balances", BalancesAsync).RequirePermission(HRPermissions.LeaveRead).WithName("HR_LeaveBalances");
        group.MapGet("/{company}/{employee}", ListAsync).RequirePermission(HRPermissions.LeaveRead).WithName("HR_ListLeaveRequests");
        group.MapPost("/{company}/{employee}", CreateAsync).RequirePermission(HRPermissions.LeaveRequest).WithName("HR_CreateLeaveRequest");
        group.MapPut("/{company}/{employee}/{sequence:int}", UpdateAsync).RequirePermission(HRPermissions.LeaveRequest).WithName("HR_UpdateLeaveRequest");
        group.MapPost("/{company}/{employee}/{sequence:int}/submit", SubmitAsync).RequirePermission(HRPermissions.LeaveRequest).WithName("HR_SubmitLeaveRequest");
        group.MapPost("/{company}/{employee}/{sequence:int}/cancel", CancelAsync).RequirePermission(HRPermissions.LeaveRequest).WithName("HR_CancelLeaveRequest");
        group.MapPost("/{company}/{employee}/{sequence:int}/approve", ApproveAsync).RequirePermission(HRPermissions.LeaveApprove).WithName("HR_ApproveLeaveRequest");
        group.MapPost("/{company}/{employee}/{sequence:int}/reject", RejectAsync).RequirePermission(HRPermissions.LeaveApprove).WithName("HR_RejectLeaveRequest");
    }

    private static async Task<Results<Ok<IReadOnlyList<LeaveEntryDto>>, ProblemHttpResult>> PendingAsync(string company, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ListPendingLeaveQuery(company), ct)).ToOkResult();

    private static async Task<Results<Ok<IReadOnlyList<LeaveEntryDto>>, ProblemHttpResult>> CalendarAsync(string company, DateOnly from, DateOnly to, ISender sender, CancellationToken ct) =>
        (await sender.Send(new LeaveCalendarQuery(company, from, to), ct)).ToOkResult();

    private static async Task<Results<Ok<IReadOnlyList<LeaveBalanceDto>>, ProblemHttpResult>> BalancesAsync(
        string company, string employee, ISender sender, TimeProvider clock, CancellationToken ct, int? year = null) =>
        (await sender.Send(new GetLeaveBalancesQuery(company, employee, year ?? clock.GetUtcNow().Year), ct)).ToOkResult();

    private static async Task<Results<Ok<IReadOnlyList<LeaveRequestDto>>, ProblemHttpResult>> ListAsync(
        string company, string employee, ISender sender, CancellationToken ct, int? year = null) =>
        (await sender.Send(new ListLeaveRequestsQuery(company, employee, year), ct)).ToOkResult();

    private static async Task<Results<Created<LeaveRequestDto>, ProblemHttpResult>> CreateAsync(string company, string employee, NewLeaveRequest b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new CreateLeaveRequestCommand(company, employee, b.Input), ct)).ToCreatedResult(r => $"leave/{r.CompanyCode}/{r.EmployeeNumber}/{r.Sequence}");

    private static async Task<Results<Ok<LeaveRequestDto>, ProblemHttpResult>> UpdateAsync(string company, string employee, int sequence, LeaveRequestEdit b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new UpdateLeaveRequestCommand(company, employee, sequence, b.Version, b.Input), ct)).ToOkResult();

    private static async Task<Results<Ok<LeaveRequestDto>, ProblemHttpResult>> SubmitAsync(string company, string employee, int sequence, VersionOnly b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new SubmitLeaveRequestCommand(company, employee, sequence, b.Version), ct)).ToOkResult();

    private static async Task<Results<Ok<LeaveRequestDto>, ProblemHttpResult>> CancelAsync(string company, string employee, int sequence, VersionOnly b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new CancelLeaveRequestCommand(company, employee, sequence, b.Version), ct)).ToOkResult();

    private static async Task<Results<Ok<LeaveRequestDto>, ProblemHttpResult>> ApproveAsync(string company, string employee, int sequence, Decision b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ApproveLeaveRequestCommand(company, employee, sequence, b.Version, b.Note), ct)).ToOkResult();

    private static async Task<Results<Ok<LeaveRequestDto>, ProblemHttpResult>> RejectAsync(string company, string employee, int sequence, Decision b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new RejectLeaveRequestCommand(company, employee, sequence, b.Version, b.Note), ct)).ToOkResult();
}
