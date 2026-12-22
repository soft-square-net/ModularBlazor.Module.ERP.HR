using ModularBlazor.Module.ERP.HR.Core.EmployeeAggregate;

namespace ModularBlazor.Module.ERP.HR.Core.AttendanceAggregate;

/// <summary>What is typed for one employee and month.</summary>
public sealed record AttendanceDetails(decimal DaysWorked, decimal AbsenceDays, int LateMinutes, decimal OvertimeHours, string? Note);

/// <summary>
/// An employee's totals for one calendar month: days worked, days absent without leave, minutes late and overtime hours. It
/// holds totals, not clock times. Approved unpaid leave is not typed here: it is counted from the leave requests when the month closes.
/// </summary>
public sealed class AttendanceRecord : AggregateRoot<int>, ITenantOwned
{
    public const int NoteMaxLength = 500;
    public const int MaxLateMinutes = 44_640; // 31 days
    public const decimal MaxOvertimeHours = 400m;

    private AttendanceRecord() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public string EmployeeNumber { get; private set; } = "";
    public int Year { get; private set; }
    public int Month { get; private set; }
    public decimal DaysWorked { get; private set; }
    public decimal AbsenceDays { get; private set; }
    public int LateMinutes { get; private set; }
    public decimal OvertimeHours { get; private set; }
    public string? Note { get; private set; }
    public int Version { get; private set; }

    public static AttendanceRecord Create(string companyCode, string employeeNumber, int year, int month, AttendanceDetails details)
    {
        var record = new AttendanceRecord
        {
            CompanyCode = Rules.Code(companyCode, Rules.CompanyCodeMaxLength),
            EmployeeNumber = Rules.Code(employeeNumber, Employee.NumberMaxLength),
            Year = year,
            Month = month
        };
        AttendanceMonths.Check(year, month);
        record.Set(details);
        return record;
    }

    public void Update(AttendanceDetails details)
    {
        Set(details);
        Version++;
    }

    private void Set(AttendanceDetails d)
    {
        var days = DateTime.DaysInMonth(Year, Month);
        if (!Halves(d.DaysWorked) || !Halves(d.AbsenceDays)) throw new DomainException("Days are whole or half days.");
        if (d.DaysWorked < 0 || d.AbsenceDays < 0) throw new DomainException("Days cannot be negative.");
        if (d.DaysWorked + d.AbsenceDays > days) throw new DomainException($"Days worked and absent are more than the {days} days of the month.");
        if (d.LateMinutes is < 0 or > MaxLateMinutes) throw new DomainException($"Late minutes are 0 to {MaxLateMinutes}.");
        if (d.OvertimeHours < 0 || d.OvertimeHours > MaxOvertimeHours || d.OvertimeHours * 4 != decimal.Truncate(d.OvertimeHours * 4))
            throw new DomainException($"Overtime is 0 to {MaxOvertimeHours:0} hours, in quarters of an hour.");
        (DaysWorked, AbsenceDays, LateMinutes, OvertimeHours, Note) = (d.DaysWorked, d.AbsenceDays, d.LateMinutes, d.OvertimeHours, Rules.Text(d.Note, NoteMaxLength, "note"));
    }

    private static bool Halves(decimal value) => value * 2 == decimal.Truncate(value * 2);
}

/// <summary>The calendar of attendance months.</summary>
public static class AttendanceMonths
{
    public static void Check(int year, int month)
    {
        if (year is < 2000 or > 2200 || month is < 1 or > 12) throw new DomainException("The month is January to December of a year from 2000 to 2200.");
    }

    public static DateOnly First(int year, int month) => new(year, month, 1);

    public static DateOnly Last(int year, int month) => new(year, month, DateTime.DaysInMonth(year, month));
}

public sealed class AttendanceOfMonthSpec : Specification<AttendanceRecord>
{
    public AttendanceOfMonthSpec(string company, int year, int month) =>
        Query.Where(r => r.CompanyCode == company && r.Year == year && r.Month == month);
}

public sealed class AttendanceOfEmployeeSpec : SingleResultSpecification<AttendanceRecord>
{
    public AttendanceOfEmployeeSpec(string company, int year, int month, string employee) =>
        Query.Where(r => r.CompanyCode == company && r.Year == year && r.Month == month && r.EmployeeNumber == employee);
}
