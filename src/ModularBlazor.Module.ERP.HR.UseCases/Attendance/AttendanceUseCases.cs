using ModularBlazor.Module.ERP.HR.Core.AttendanceAggregate;
using ModularBlazor.Module.ERP.HR.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.HR.Core.LeaveAggregate;
using soft.square.net.WebApi.Contracts.Messaging;

namespace ModularBlazor.Module.ERP.HR.UseCases.Attendance;

public sealed record AttendanceInput(decimal DaysWorked, decimal AbsenceDays, int LateMinutes, decimal OvertimeHours, string? Note)
{
    internal AttendanceDetails ToDetails() => new(DaysWorked, AbsenceDays, LateMinutes, OvertimeHours, Note);
}

/// <summary>One employee in a month; the numbers are null until something was entered. <c>UnpaidLeaveDays</c> comes from approved unpaid leave, never typed.</summary>
public sealed record AttendanceRowDto(
    string EmployeeNumber, string EmployeeNameEn, string EmployeeNameAr, decimal? DaysWorked, decimal? AbsenceDays, int? LateMinutes, decimal? OvertimeHours,
    string? Note, decimal UnpaidLeaveDays, int? Version);

public sealed record AttendanceMonthDto(
    string CompanyCode, int Year, int Month, bool Closed, DateTimeOffset? ClosedAt, string? ClosedBy, int PeriodVersion, IReadOnlyList<AttendanceRowDto> Rows);

public sealed record AttendancePeriodDto(string CompanyCode, int Year, int Month, bool Closed, DateTimeOffset? ClosedAt, string? ClosedBy, int Version)
{
    public static AttendancePeriodDto Of(AttendancePeriod p) => new(p.CompanyCode, p.Year, p.Month, p.IsClosed, p.ClosedAt, p.ClosedBy, p.Version);
}

/// <summary><c>erp-hr.attendance-closed.v1</c>: one employee's totals for a closed month. Sent again, with a higher <c>Revision</c>, if the month is reopened and closed again.</summary>
public sealed record AttendanceClosed(
    string CompanyCode, string EmployeeNumber, int Year, int Month, decimal DaysWorked, decimal AbsenceDays, int LateMinutes, decimal OvertimeHours,
    decimal UnpaidLeaveDays, int Revision);

/// <summary>Counts, per employee, the working days of a month that are approved leave of a type that is not paid.</summary>
public sealed class UnpaidLeaveCalculator(
    IReadRepository<LeaveRequest> requests, IReadRepository<LeaveType> types, IReadRepository<LeaveSettings> settings, IReadRepository<PublicHoliday> holidays)
{
    public async Task<Dictionary<string, decimal>> ForMonthAsync(string company, int year, int month, CancellationToken ct)
    {
        var first = AttendanceMonths.First(year, month);
        var last = AttendanceMonths.Last(year, month);
        var unpaid = (await types.ListAsync(new LeaveTypesOfCompanySpec(company), ct)).Where(t => !t.IsPaid).Select(t => t.Code).ToHashSet();
        var approved = (await requests.ListAsync(new LeaveRequestsInPeriodSpec(company, first, last), ct)).Where(r => r.Status == LeaveStatus.Approved && unpaid.Contains(r.LeaveTypeCode)).ToList();
        var result = new Dictionary<string, decimal>();
        if (approved.Count == 0) return result;

        var daysOff = (await settings.FirstOrDefaultAsync(new LeaveSettingsSpec(company), ct))?.DaysOff ?? LeaveSettings.DefaultDaysOff;
        var off = (await holidays.ListAsync(new HolidaysOfCompanySpec(company, first, last), ct)).Select(h => h.Date).ToHashSet();
        foreach (var r in approved)
        {
            var days = LeaveRules.WorkingDays(r.From < first ? first : r.From, r.To > last ? last : r.To, [.. daysOff], off, r.HalfDay);
            result[r.EmployeeNumber] = result.GetValueOrDefault(r.EmployeeNumber) + days;
        }
        return result;
    }
}

internal static class AttendanceKeys
{
    public static ValidationError? Check(int year, int month) =>
        year is < 2000 or > 2200 || month is < 1 or > 12 ? new ValidationError("month", "The month is January to December of a year from 2000 to 2200.") : null;
}

public sealed record GetAttendanceMonthQuery(string Company, int Year, int Month) : IQuery<Result<AttendanceMonthDto>>;

public sealed class GetAttendanceMonthHandler(
    IReadRepository<Employee> employees, IReadRepository<AttendanceRecord> records, IReadRepository<AttendancePeriod> periods, UnpaidLeaveCalculator unpaid)
    : IQueryHandler<GetAttendanceMonthQuery, Result<AttendanceMonthDto>>
{
    public async ValueTask<Result<AttendanceMonthDto>> Handle(GetAttendanceMonthQuery query, CancellationToken ct)
    {
        if (AttendanceKeys.Check(query.Year, query.Month) is { } problem) return Result<AttendanceMonthDto>.Invalid(problem);
        var company = query.Company.Trim().ToUpperInvariant();
        var staff = await employees.ListAsync(new EmployeesInPeriodSpec(company, AttendanceMonths.First(query.Year, query.Month), AttendanceMonths.Last(query.Year, query.Month)), ct);
        var entered = (await records.ListAsync(new AttendanceOfMonthSpec(company, query.Year, query.Month), ct)).ToDictionary(r => r.EmployeeNumber);
        var leave = await unpaid.ForMonthAsync(company, query.Year, query.Month, ct);
        var period = await periods.FirstOrDefaultAsync(new AttendancePeriodSpec(company, query.Year, query.Month), ct);

        var rows = staff.Select(e =>
        {
            entered.TryGetValue(e.Number, out var r);
            return new AttendanceRowDto(e.Number, e.NameEn, e.NameAr, r?.DaysWorked, r?.AbsenceDays, r?.LateMinutes, r?.OvertimeHours, r?.Note, leave.GetValueOrDefault(e.Number), r?.Version);
        }).ToList();
        return new AttendanceMonthDto(company, query.Year, query.Month, period?.IsClosed ?? false, period?.ClosedAt, period?.ClosedBy, period?.Version ?? 0, rows);
    }
}

internal static class AttendanceGuards
{
    public static async Task<bool> IsClosedAsync(IReadRepository<AttendancePeriod> periods, string company, int year, int month, CancellationToken ct) =>
        (await periods.FirstOrDefaultAsync(new AttendancePeriodSpec(company, year, month), ct))?.IsClosed ?? false;

    public static string? NotEmployed(Employee employee, int year, int month) =>
        employee.HireDate > AttendanceMonths.Last(year, month) || employee.LeftOn is { } left && left < AttendanceMonths.First(year, month)
            ? $"{employee.Number} was not at work in {year}-{month:00}." : null;
}

public sealed record SaveAttendanceCommand(string Company, int Year, int Month, string Employee, int? Version, AttendanceInput Input) : ICommand<Result<AttendanceRowDto>>;

public sealed class SaveAttendanceHandler(
    IReadRepository<Employee> employees, IRepository<AttendanceRecord> records, IReadRepository<AttendancePeriod> periods)
    : ICommandHandler<SaveAttendanceCommand, Result<AttendanceRowDto>>
{
    public async ValueTask<Result<AttendanceRowDto>> Handle(SaveAttendanceCommand command, CancellationToken ct)
    {
        if (AttendanceKeys.Check(command.Year, command.Month) is { } problem) return Result<AttendanceRowDto>.Invalid(problem);
        var company = command.Company.Trim().ToUpperInvariant();
        var number = command.Employee.Trim().ToUpperInvariant();
        var employee = await employees.FirstOrDefaultAsync(new EmployeeByNumberSpec(company, number), ct);
        if (employee is null) return Result<AttendanceRowDto>.NotFound($"There is no employee {command.Employee} in {command.Company}.");
        if (AttendanceGuards.NotEmployed(employee, command.Year, command.Month) is { } notEmployed) return Result<AttendanceRowDto>.Invalid(new ValidationError("employee", notEmployed));
        if (await AttendanceGuards.IsClosedAsync(periods, company, command.Year, command.Month, ct)) return Result<AttendanceRowDto>.Conflict("This month is closed. Reopen it to change it.");

        var record = await records.FirstOrDefaultAsync(new AttendanceOfEmployeeSpec(company, command.Year, command.Month, number), ct);
        if (record is null)
        {
            if (command.Version is not null) return Result<AttendanceRowDto>.Conflict(Stale.NotSaved("The attendance"));
            record = await records.AddAsync(AttendanceRecord.Create(company, number, command.Year, command.Month, command.Input.ToDetails()), ct);
        }
        else
        {
            if (record.Version != command.Version) return Result<AttendanceRowDto>.Conflict(Stale.Message("The attendance"));
            record.Update(command.Input.ToDetails());
            await records.UpdateAsync(record, ct);
        }
        return new AttendanceRowDto(employee.Number, employee.NameEn, employee.NameAr, record.DaysWorked, record.AbsenceDays, record.LateMinutes, record.OvertimeHours, record.Note, 0, record.Version);
    }
}

/// <summary>One line of an import: the employee and the totals.</summary>
public sealed record AttendanceImportRow(string EmployeeNumber, AttendanceInput Input);

public sealed record AttendanceImportDto(int Saved);

public sealed record ImportAttendanceCommand(string Company, int Year, int Month, IReadOnlyList<AttendanceImportRow> Rows) : ICommand<Result<AttendanceImportDto>>;

/// <summary>
/// Saves many employees' totals at once, replacing what was there; all or none. This is what an Excel reader (or a time clock export) feeds.
/// A line with a problem refuses the whole import and names the line.
/// </summary>
public sealed class ImportAttendanceHandler(
    IReadRepository<Employee> employees, IRepository<AttendanceRecord> records, IReadRepository<AttendancePeriod> periods)
    : ICommandHandler<ImportAttendanceCommand, Result<AttendanceImportDto>>
{
    public const int MaxRows = 2000;

    public async ValueTask<Result<AttendanceImportDto>> Handle(ImportAttendanceCommand command, CancellationToken ct)
    {
        if (AttendanceKeys.Check(command.Year, command.Month) is { } problem) return Result<AttendanceImportDto>.Invalid(problem);
        if (command.Rows.Count is 0 or > MaxRows) return Result<AttendanceImportDto>.Invalid(new ValidationError("rows", $"Send 1 to {MaxRows} lines."));
        var company = command.Company.Trim().ToUpperInvariant();
        if (await AttendanceGuards.IsClosedAsync(periods, company, command.Year, command.Month, ct)) return Result<AttendanceImportDto>.Conflict("This month is closed. Reopen it to change it.");

        var numbers = command.Rows.Select(r => r.EmployeeNumber.Trim().ToUpperInvariant()).ToList();
        if (numbers.Distinct().Count() != numbers.Count) return Result<AttendanceImportDto>.Invalid(new ValidationError("rows", "An employee appears twice."));
        var staff = (await employees.ListAsync(new EmployeesByNumbersSpec(company, numbers), ct)).ToDictionary(e => e.Number);
        var existing = (await records.ListAsync(new AttendanceOfMonthSpec(company, command.Year, command.Month), ct)).ToDictionary(r => r.EmployeeNumber);

        var changes = new List<(AttendanceRecord? Old, string Number, AttendanceDetails Details)>();
        for (var i = 0; i < command.Rows.Count; i++)
        {
            var number = numbers[i];
            if (!staff.TryGetValue(number, out var employee)) return Result<AttendanceImportDto>.Invalid(new ValidationError("rows", $"Line {i + 1}: there is no employee {number}."));
            if (AttendanceGuards.NotEmployed(employee, command.Year, command.Month) is { } notEmployed) return Result<AttendanceImportDto>.Invalid(new ValidationError("rows", $"Line {i + 1}: {notEmployed}"));
            try
            {
                var details = command.Rows[i].Input.ToDetails();
                AttendanceRecord.Create(company, number, command.Year, command.Month, details); // only checks the numbers: nothing is changed until every line passes
                changes.Add((existing.GetValueOrDefault(number), number, details));
            }
            catch (DomainException ex)
            {
                return Result<AttendanceImportDto>.Invalid(new ValidationError("rows", $"Line {i + 1}: {ex.Message}"));
            }
        }

        foreach (var (old, number, details) in changes)
        {
            if (old is null) await records.AddAsync(AttendanceRecord.Create(company, number, command.Year, command.Month, details), ct);
            else
            {
                old.Update(details);
                await records.UpdateAsync(old, ct);
            }
        }
        return new AttendanceImportDto(changes.Count);
    }
}

public sealed record CloseAttendanceCommand(string Company, int Year, int Month) : ICommand<Result<AttendancePeriodDto>>;

/// <summary>Closes the month and sends each employee's totals (and unpaid leave days) to Payroll. Employees with neither totals nor unpaid leave send nothing.</summary>
public sealed class CloseAttendanceHandler(
    IRepository<AttendancePeriod> periods, IReadRepository<AttendanceRecord> records, UnpaidLeaveCalculator unpaid, IIntegrationEvents events, IAccessScopes access, TimeProvider clock)
    : ICommandHandler<CloseAttendanceCommand, Result<AttendancePeriodDto>>
{
    public async ValueTask<Result<AttendancePeriodDto>> Handle(CloseAttendanceCommand command, CancellationToken ct)
    {
        if (AttendanceKeys.Check(command.Year, command.Month) is { } problem) return Result<AttendancePeriodDto>.Invalid(problem);
        var company = command.Company.Trim().ToUpperInvariant();
        var now = clock.GetUtcNow();
        var period = await periods.FirstOrDefaultAsync(new AttendancePeriodSpec(company, command.Year, command.Month), ct);
        var isNew = period is null;
        period ??= AttendancePeriod.Open(company, command.Year, command.Month);
        period.Close(access.UserId, now, DateOnly.FromDateTime(now.UtcDateTime));

        var entered = (await records.ListAsync(new AttendanceOfMonthSpec(company, command.Year, command.Month), ct)).ToDictionary(r => r.EmployeeNumber);
        var leave = await unpaid.ForMonthAsync(company, command.Year, command.Month, ct);
        foreach (var number in entered.Keys.Union(leave.Keys).Order())
        {
            entered.TryGetValue(number, out var r);
            events.Publish(HREvents.AttendanceClosed,
                new AttendanceClosed(company, number, command.Year, command.Month, r?.DaysWorked ?? 0, r?.AbsenceDays ?? 0, r?.LateMinutes ?? 0, r?.OvertimeHours ?? 0,
                    leave.GetValueOrDefault(number), period.Version),
                $"attendance:{company}:{command.Year}-{command.Month:00}:{number}");
        }

        if (isNew) await periods.AddAsync(period, ct); else await periods.UpdateAsync(period, ct);
        return AttendancePeriodDto.Of(period);
    }
}

public sealed record ReopenAttendanceCommand(string Company, int Year, int Month) : ICommand<Result<AttendancePeriodDto>>;

public sealed class ReopenAttendanceHandler(IRepository<AttendancePeriod> periods) : ICommandHandler<ReopenAttendanceCommand, Result<AttendancePeriodDto>>
{
    public async ValueTask<Result<AttendancePeriodDto>> Handle(ReopenAttendanceCommand command, CancellationToken ct)
    {
        if (AttendanceKeys.Check(command.Year, command.Month) is { } problem) return Result<AttendancePeriodDto>.Invalid(problem);
        var company = command.Company.Trim().ToUpperInvariant();
        var period = await periods.FirstOrDefaultAsync(new AttendancePeriodSpec(company, command.Year, command.Month), ct);
        if (period is null) return Result<AttendancePeriodDto>.NotFound($"{command.Year}-{command.Month:00} was never closed.");
        period.Reopen();
        await periods.UpdateAsync(period, ct);
        return AttendancePeriodDto.Of(period);
    }
}
