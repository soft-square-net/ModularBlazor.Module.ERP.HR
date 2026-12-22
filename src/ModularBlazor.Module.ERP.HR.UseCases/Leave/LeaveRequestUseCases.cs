using ModularBlazor.Module.ERP.HR.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.HR.Core.LeaveAggregate;
using ModularBlazor.Module.ERP.HR.UseCases.Companies;
using soft.square.net.WebApi.Contracts.Messaging;

namespace ModularBlazor.Module.ERP.HR.UseCases.Leave;

/// <summary>The status as the API says it: "draft", "submitted", "approved", "rejected" or "cancelled".</summary>
public static class LeaveStatuses
{
    public static string Name(LeaveStatus status) => status switch
    {
        LeaveStatus.Submitted => "submitted",
        LeaveStatus.Approved => "approved",
        LeaveStatus.Rejected => "rejected",
        LeaveStatus.Cancelled => "cancelled",
        _ => "draft"
    };
}

public sealed record LeaveRequestDto(
    string CompanyCode, string EmployeeNumber, int Sequence, string LeaveTypeCode, DateOnly From, DateOnly To, bool HalfDay, decimal Days, string? Reason,
    string Status, DateTimeOffset? SubmittedAt, string? DecidedBy, DateTimeOffset? DecidedAt, string? DecisionNote, int Version)
{
    public static LeaveRequestDto Of(LeaveRequest r) => new(r.CompanyCode, r.EmployeeNumber, r.Sequence, r.LeaveTypeCode, r.From, r.To, r.HalfDay, r.Days, r.Reason,
        LeaveStatuses.Name(r.Status), r.SubmittedAt, r.DecidedBy, r.DecidedAt, r.DecisionNote, r.Version);
}

/// <summary>A request with the employee's names: what the approval queue and the leave calendar list.</summary>
public sealed record LeaveEntryDto(
    string EmployeeNumber, string EmployeeNameEn, string EmployeeNameAr, int Sequence, string LeaveTypeCode, DateOnly From, DateOnly To, bool HalfDay, decimal Days,
    string Status, int Version);

public sealed record LeaveInput(string? LeaveTypeCode, DateOnly? From, DateOnly? To, bool HalfDay, string? Reason);

/// <summary>One leave type's balance for one year. <c>Remaining</c> is before the pending requests; what is free to ask for is <c>Remaining - Pending</c>.</summary>
public sealed record LeaveBalanceDto(
    string LeaveTypeCode, string NameEn, string NameAr, int Year, decimal CarriedOver, decimal Accrued, decimal Taken, decimal Pending, decimal Remaining);

/// <summary><c>erp-hr.leave-changed.v1</c>: a request that was submitted, approved, rejected or cancelled. Attendance and Payroll read it.</summary>
/// <param name="Status">"submitted", "approved", "rejected" or "cancelled".</param>
public sealed record LeaveChanged(
    string CompanyCode, string EmployeeNumber, int Sequence, string LeaveTypeCode, bool IsPaid, DateOnly From, DateOnly To, bool HalfDay, decimal Days, string Status, int Version);

internal static class LeaveKeys
{
    public static (string Company, string Employee) Of(string company, string employee) =>
        (company.Trim().ToUpperInvariant(), employee.Trim().ToUpperInvariant());

    public static LeaveBalanceDto BalanceOf(LeaveType type, Employee employee, int year, IEnumerable<LeaveRequest> requests, int? except = null)
    {
        var mine = requests.Where(r => r.LeaveTypeCode == type.Code && r.Sequence != except).ToList();
        decimal Sum(LeaveStatus s, int y) => mine.Where(r => r.Status == s && r.From.Year == y).Sum(r => r.Days);
        var b = LeaveRules.BalanceFor(type, employee.HireDate, year, y => Sum(LeaveStatus.Approved, y), y => Sum(LeaveStatus.Submitted, y));
        return new LeaveBalanceDto(type.Code, type.NameEn, type.NameAr, year, b.CarriedOver, b.Accrued, b.Taken, b.Pending, b.Remaining);
    }

    public static void Publish(IIntegrationEvents events, LeaveRequest r, bool isPaid) => events.Publish(
        HREvents.LeaveChanged,
        new LeaveChanged(r.CompanyCode, r.EmployeeNumber, r.Sequence, r.LeaveTypeCode, isPaid, r.From, r.To, r.HalfDay, r.Days, LeaveStatuses.Name(r.Status), r.Version),
        $"leave:{r.CompanyCode}:{r.EmployeeNumber}:{r.Sequence}");

    public static ValidationError? Check(Employee employee, LeaveInput i)
    {
        if (employee.Status == EmployeeStatus.Left) return new ValidationError("employee", $"{employee.Number} has left the company.");
        if (i.From is not { } from) return new ValidationError("from", "The first day is needed.");
        if (i.To is not { } to) return new ValidationError("to", "The last day is needed.");
        if (to < from) return new ValidationError("to", "A leave cannot end before it starts.");
        if (from.Year != to.Year) return new ValidationError("to", "A leave stays inside one calendar year: make one request for each year.");
        if (i.HalfDay && from != to) return new ValidationError("halfDay", "A half day is a single day.");
        if (from < employee.HireDate) return new ValidationError("from", $"The leave cannot start before the hire date, {employee.HireDate:yyyy-MM-dd}.");
        if (employee.LeftOn is { } left && to > left) return new ValidationError("to", $"The employee left on {left:yyyy-MM-dd}.");
        return null;
    }
}

public sealed record ListLeaveRequestsQuery(string Company, string Employee, int? Year) : IQuery<Result<IReadOnlyList<LeaveRequestDto>>>;

public sealed class ListLeaveRequestsHandler(IReadRepository<Employee> employees, IReadRepository<LeaveRequest> requests)
    : IQueryHandler<ListLeaveRequestsQuery, Result<IReadOnlyList<LeaveRequestDto>>>
{
    public async ValueTask<Result<IReadOnlyList<LeaveRequestDto>>> Handle(ListLeaveRequestsQuery query, CancellationToken ct)
    {
        var (company, number) = LeaveKeys.Of(query.Company, query.Employee);
        if (await employees.FirstOrDefaultAsync(new EmployeeByNumberSpec(company, number), ct) is null)
            return Result<IReadOnlyList<LeaveRequestDto>>.NotFound($"There is no employee {query.Employee} in {query.Company}.");
        var list = await requests.ListAsync(new LeaveRequestsOfEmployeeSpec(company, number), ct);
        return Result<IReadOnlyList<LeaveRequestDto>>.Success([.. list.Where(r => query.Year is not { } y || r.From.Year == y).Select(LeaveRequestDto.Of)]);
    }
}

public sealed record GetLeaveBalancesQuery(string Company, string Employee, int Year) : IQuery<Result<IReadOnlyList<LeaveBalanceDto>>>;

public sealed class GetLeaveBalancesHandler(IReadRepository<Employee> employees, IReadRepository<LeaveType> types, IReadRepository<LeaveRequest> requests)
    : IQueryHandler<GetLeaveBalancesQuery, Result<IReadOnlyList<LeaveBalanceDto>>>
{
    public async ValueTask<Result<IReadOnlyList<LeaveBalanceDto>>> Handle(GetLeaveBalancesQuery query, CancellationToken ct)
    {
        if (query.Year is < 2000 or > 2200) return Result<IReadOnlyList<LeaveBalanceDto>>.Invalid(new ValidationError("year", "The year is 2000 to 2200."));
        var (company, number) = LeaveKeys.Of(query.Company, query.Employee);
        var employee = await employees.FirstOrDefaultAsync(new EmployeeByNumberSpec(company, number), ct);
        if (employee is null) return Result<IReadOnlyList<LeaveBalanceDto>>.NotFound($"There is no employee {query.Employee} in {query.Company}.");
        var all = await requests.ListAsync(new LeaveRequestsOfEmployeeSpec(company, number), ct);
        var list = (await types.ListAsync(new LeaveTypesOfCompanySpec(company), ct)).Where(t => t.IsActive && t.HasBalance);
        return Result<IReadOnlyList<LeaveBalanceDto>>.Success([.. list.Select(t => LeaveKeys.BalanceOf(t, employee, query.Year, all))]);
    }
}

public sealed record ListPendingLeaveQuery(string Company) : IQuery<Result<IReadOnlyList<LeaveEntryDto>>>;

public sealed class ListPendingLeaveHandler(IReadRepository<LeaveRequest> requests, IReadRepository<Employee> employees)
    : IQueryHandler<ListPendingLeaveQuery, Result<IReadOnlyList<LeaveEntryDto>>>
{
    public async ValueTask<Result<IReadOnlyList<LeaveEntryDto>>> Handle(ListPendingLeaveQuery query, CancellationToken ct)
    {
        var company = query.Company.Trim().ToUpperInvariant();
        var list = await requests.ListAsync(new LeaveRequestsByStatusSpec(company, LeaveStatus.Submitted), ct);
        return Result<IReadOnlyList<LeaveEntryDto>>.Success(await LeaveEntries.WithNamesAsync(company, list, employees, ct));
    }
}

public sealed record LeaveCalendarQuery(string Company, DateOnly From, DateOnly To) : IQuery<Result<IReadOnlyList<LeaveEntryDto>>>;

public sealed class LeaveCalendarHandler(IReadRepository<LeaveRequest> requests, IReadRepository<Employee> employees)
    : IQueryHandler<LeaveCalendarQuery, Result<IReadOnlyList<LeaveEntryDto>>>
{
    public const int MaxDays = 100;

    public async ValueTask<Result<IReadOnlyList<LeaveEntryDto>>> Handle(LeaveCalendarQuery query, CancellationToken ct)
    {
        if (query.To < query.From || query.To.DayNumber - query.From.DayNumber >= MaxDays)
            return Result<IReadOnlyList<LeaveEntryDto>>.Invalid(new ValidationError("to", $"Ask for 1 to {MaxDays} days."));
        var company = query.Company.Trim().ToUpperInvariant();
        var list = await requests.ListAsync(new LeaveRequestsInPeriodSpec(company, query.From, query.To), ct);
        return Result<IReadOnlyList<LeaveEntryDto>>.Success(await LeaveEntries.WithNamesAsync(company, list, employees, ct));
    }
}

internal static class LeaveEntries
{
    public static async Task<IReadOnlyList<LeaveEntryDto>> WithNamesAsync(string company, IReadOnlyList<LeaveRequest> list, IReadRepository<Employee> employees, CancellationToken ct)
    {
        var names = (await employees.ListAsync(new EmployeesByNumbersSpec(company, [.. list.Select(r => r.EmployeeNumber).Distinct()]), ct)).ToDictionary(e => e.Number);
        return [.. list.Select(r => new LeaveEntryDto(r.EmployeeNumber, names.TryGetValue(r.EmployeeNumber, out var e) ? e.NameEn : r.EmployeeNumber,
            names.TryGetValue(r.EmployeeNumber, out e) ? e.NameAr : r.EmployeeNumber, r.Sequence, r.LeaveTypeCode, r.From, r.To, r.HalfDay, r.Days,
            LeaveStatuses.Name(r.Status), r.Version))];
    }
}

public sealed record CreateLeaveRequestCommand(string Company, string Employee, LeaveInput Input) : ICommand<Result<LeaveRequestDto>>;

public sealed class CreateLeaveRequestHandler(
    IReadRepository<Employee> employees, IReadRepository<LeaveType> types, IRepository<LeaveRequest> requests, WorkingCalendar calendar)
    : ICommandHandler<CreateLeaveRequestCommand, Result<LeaveRequestDto>>
{
    public async ValueTask<Result<LeaveRequestDto>> Handle(CreateLeaveRequestCommand command, CancellationToken ct)
    {
        var (company, number) = LeaveKeys.Of(command.Company, command.Employee);
        var employee = await employees.FirstOrDefaultAsync(new EmployeeByNumberSpec(company, number), ct);
        if (employee is null) return Result<LeaveRequestDto>.NotFound($"There is no employee {command.Employee} in {command.Company}.");
        if (LeaveKeys.Check(employee, command.Input) is { } problem) return Result<LeaveRequestDto>.Invalid(problem);
        var i = command.Input;
        var type = await types.FirstOrDefaultAsync(new LeaveTypeByCodeSpec(company, (i.LeaveTypeCode ?? "").Trim().ToUpperInvariant()), ct);
        if (type is not { IsActive: true }) return Result<LeaveRequestDto>.Invalid(new ValidationError("leaveTypeCode", "Choose an active leave type."));

        var days = await calendar.DaysAsync(company, i.From!.Value, i.To!.Value, i.HalfDay, ct);
        if (days <= 0) return Result<LeaveRequestDto>.Invalid(new ValidationError("from", "There is no working day in that period."));
        var existing = await requests.ListAsync(new LeaveRequestsOfEmployeeSpec(company, number), ct);
        var request = LeaveRequest.Create(company, number, existing.Count == 0 ? 1 : existing.Max(r => r.Sequence) + 1,
            new LeaveDetails(type.Code, i.From.Value, i.To.Value, i.HalfDay, i.Reason), days);
        await requests.AddAsync(request, ct);
        return LeaveRequestDto.Of(request);
    }
}

public sealed record UpdateLeaveRequestCommand(string Company, string Employee, int Sequence, int Version, LeaveInput Input) : ICommand<Result<LeaveRequestDto>>;

public sealed class UpdateLeaveRequestHandler(
    IReadRepository<Employee> employees, IReadRepository<LeaveType> types, IRepository<LeaveRequest> requests, WorkingCalendar calendar)
    : ICommandHandler<UpdateLeaveRequestCommand, Result<LeaveRequestDto>>
{
    public async ValueTask<Result<LeaveRequestDto>> Handle(UpdateLeaveRequestCommand command, CancellationToken ct)
    {
        var (company, number) = LeaveKeys.Of(command.Company, command.Employee);
        var request = await requests.FirstOrDefaultAsync(new LeaveRequestBySequenceSpec(company, number, command.Sequence), ct);
        if (request is null) return Result<LeaveRequestDto>.NotFound($"There is no leave request {command.Sequence} of employee {command.Employee}.");
        if (request.Version != command.Version) return Result<LeaveRequestDto>.Conflict(Stale.Message($"The leave request {command.Sequence}"));
        var employee = await employees.FirstOrDefaultAsync(new EmployeeByNumberSpec(company, number), ct);
        if (employee is null) return Result<LeaveRequestDto>.NotFound($"There is no employee {command.Employee} in {command.Company}.");
        if (LeaveKeys.Check(employee, command.Input) is { } problem) return Result<LeaveRequestDto>.Invalid(problem);
        var i = command.Input;
        var type = await types.FirstOrDefaultAsync(new LeaveTypeByCodeSpec(company, (i.LeaveTypeCode ?? "").Trim().ToUpperInvariant()), ct);
        if (type is not { IsActive: true }) return Result<LeaveRequestDto>.Invalid(new ValidationError("leaveTypeCode", "Choose an active leave type."));

        var days = await calendar.DaysAsync(company, i.From!.Value, i.To!.Value, i.HalfDay, ct);
        if (days <= 0) return Result<LeaveRequestDto>.Invalid(new ValidationError("from", "There is no working day in that period."));
        request.Edit(new LeaveDetails(type.Code, i.From.Value, i.To.Value, i.HalfDay, i.Reason), days);
        await requests.UpdateAsync(request, ct);
        return LeaveRequestDto.Of(request);
    }
}

public sealed record SubmitLeaveRequestCommand(string Company, string Employee, int Sequence, int Version) : ICommand<Result<LeaveRequestDto>>;

/// <summary>Counts the days again, checks the balance and that no other live leave covers the days, then hands the request to the approvers.</summary>
public sealed class SubmitLeaveRequestHandler(
    IReadRepository<Employee> employees, IReadRepository<LeaveType> types, IRepository<LeaveRequest> requests, WorkingCalendar calendar,
    IIntegrationEvents events, TimeProvider clock) : ICommandHandler<SubmitLeaveRequestCommand, Result<LeaveRequestDto>>
{
    public async ValueTask<Result<LeaveRequestDto>> Handle(SubmitLeaveRequestCommand command, CancellationToken ct)
    {
        var (company, number) = LeaveKeys.Of(command.Company, command.Employee);
        var request = await requests.FirstOrDefaultAsync(new LeaveRequestBySequenceSpec(company, number, command.Sequence), ct);
        if (request is null) return Result<LeaveRequestDto>.NotFound($"There is no leave request {command.Sequence} of employee {command.Employee}.");
        if (request.Version != command.Version) return Result<LeaveRequestDto>.Conflict(Stale.Message($"The leave request {command.Sequence}"));
        var employee = await employees.FirstOrDefaultAsync(new EmployeeByNumberSpec(company, number), ct);
        if (employee is null) return Result<LeaveRequestDto>.NotFound($"There is no employee {command.Employee} in {command.Company}.");
        if (LeaveKeys.Check(employee, new LeaveInput(request.LeaveTypeCode, request.From, request.To, request.HalfDay, null)) is { } problem)
            return Result<LeaveRequestDto>.Invalid(problem);
        var type = await types.FirstOrDefaultAsync(new LeaveTypeByCodeSpec(company, request.LeaveTypeCode), ct);
        if (type is not { IsActive: true }) return Result<LeaveRequestDto>.Invalid(new ValidationError("leaveTypeCode", "This leave type is no longer active."));

        var days = await calendar.DaysAsync(company, request.From, request.To, request.HalfDay, ct);
        if (days <= 0) return Result<LeaveRequestDto>.Invalid(new ValidationError("from", "There is no working day in that period."));
        var all = await requests.ListAsync(new LeaveRequestsOfEmployeeSpec(company, number), ct);
        if (all.FirstOrDefault(r => r.Sequence != request.Sequence && r.IsLive && r.OverlapsWith(request.From, request.To)) is { } clash)
            return Result<LeaveRequestDto>.Conflict($"Leave request {clash.Sequence} ({clash.From:yyyy-MM-dd} to {clash.To:yyyy-MM-dd}) already covers some of those days.");
        if (type.HasBalance)
        {
            var balance = LeaveKeys.BalanceOf(type, employee, request.From.Year, all, except: request.Sequence);
            var free = balance.Remaining - balance.Pending;
            if (days > free)
                return Result<LeaveRequestDto>.Invalid(new ValidationError("from", $"Only {free:0.#} days of {type.Code} are free in {request.From.Year}; this leave is {days:0.#}."));
        }

        request.Submit(days, clock.GetUtcNow());
        LeaveKeys.Publish(events, request, type.IsPaid);
        await requests.UpdateAsync(request, ct);
        return LeaveRequestDto.Of(request);
    }
}

public sealed record ApproveLeaveRequestCommand(string Company, string Employee, int Sequence, int Version, string? Note) : ICommand<Result<LeaveRequestDto>>;

public sealed class ApproveLeaveRequestHandler(
    IReadRepository<Employee> employees, IReadRepository<LeaveType> types, IRepository<LeaveRequest> requests, IIntegrationEvents events, IAccessScopes access, TimeProvider clock)
    : ICommandHandler<ApproveLeaveRequestCommand, Result<LeaveRequestDto>>
{
    public async ValueTask<Result<LeaveRequestDto>> Handle(ApproveLeaveRequestCommand command, CancellationToken ct) =>
        await LeaveDecision.DecideAsync(command.Company, command.Employee, command.Sequence, command.Version, employees, types, requests, events, access,
            request => request.Approve(access.UserId, command.Note, clock.GetUtcNow()), ct);
}

public sealed record RejectLeaveRequestCommand(string Company, string Employee, int Sequence, int Version, string? Note) : ICommand<Result<LeaveRequestDto>>;

public sealed class RejectLeaveRequestHandler(
    IReadRepository<Employee> employees, IReadRepository<LeaveType> types, IRepository<LeaveRequest> requests, IIntegrationEvents events, IAccessScopes access, TimeProvider clock)
    : ICommandHandler<RejectLeaveRequestCommand, Result<LeaveRequestDto>>
{
    public async ValueTask<Result<LeaveRequestDto>> Handle(RejectLeaveRequestCommand command, CancellationToken ct) =>
        await LeaveDecision.DecideAsync(command.Company, command.Employee, command.Sequence, command.Version, employees, types, requests, events, access,
            request => request.Reject(access.UserId, command.Note, clock.GetUtcNow()), ct);
}

internal static class LeaveDecision
{
    /// <summary>Nobody decides their own leave: the user who is the employee's account is refused.</summary>
    public static async ValueTask<Result<LeaveRequestDto>> DecideAsync(
        string companyCode, string employeeNumber, int sequence, int version, IReadRepository<Employee> employees, IReadRepository<LeaveType> types,
        IRepository<LeaveRequest> requests, IIntegrationEvents events, IAccessScopes access, Action<LeaveRequest> decide, CancellationToken ct)
    {
        var (company, number) = LeaveKeys.Of(companyCode, employeeNumber);
        var request = await requests.FirstOrDefaultAsync(new LeaveRequestBySequenceSpec(company, number, sequence), ct);
        if (request is null) return Result<LeaveRequestDto>.NotFound($"There is no leave request {sequence} of employee {employeeNumber}.");
        if (request.Version != version) return Result<LeaveRequestDto>.Conflict(Stale.Message($"The leave request {sequence}"));
        var employee = await employees.FirstOrDefaultAsync(new EmployeeByNumberSpec(company, number), ct);
        if (employee?.PersonUserId is { } own && own == access.UserId)
            return Result<LeaveRequestDto>.Forbidden("Nobody approves or rejects their own leave.");

        decide(request);
        var type = await types.FirstOrDefaultAsync(new LeaveTypeByCodeSpec(company, request.LeaveTypeCode), ct);
        LeaveKeys.Publish(events, request, type?.IsPaid ?? false);
        await requests.UpdateAsync(request, ct);
        return LeaveRequestDto.Of(request);
    }
}

public sealed record CancelLeaveRequestCommand(string Company, string Employee, int Sequence, int Version) : ICommand<Result<LeaveRequestDto>>;

public sealed class CancelLeaveRequestHandler(IReadRepository<LeaveType> types, IRepository<LeaveRequest> requests, IIntegrationEvents events, TimeProvider clock)
    : ICommandHandler<CancelLeaveRequestCommand, Result<LeaveRequestDto>>
{
    public async ValueTask<Result<LeaveRequestDto>> Handle(CancelLeaveRequestCommand command, CancellationToken ct)
    {
        var (company, number) = LeaveKeys.Of(command.Company, command.Employee);
        var request = await requests.FirstOrDefaultAsync(new LeaveRequestBySequenceSpec(company, number, command.Sequence), ct);
        if (request is null) return Result<LeaveRequestDto>.NotFound($"There is no leave request {command.Sequence} of employee {command.Employee}.");
        if (request.Version != command.Version) return Result<LeaveRequestDto>.Conflict(Stale.Message($"The leave request {command.Sequence}"));

        var wasLive = request.IsLive;
        request.Cancel(DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime));
        if (wasLive) // a draft was never announced
        {
            var type = await types.FirstOrDefaultAsync(new LeaveTypeByCodeSpec(company, request.LeaveTypeCode), ct);
            LeaveKeys.Publish(events, request, type?.IsPaid ?? false);
        }
        await requests.UpdateAsync(request, ct);
        return LeaveRequestDto.Of(request);
    }
}
