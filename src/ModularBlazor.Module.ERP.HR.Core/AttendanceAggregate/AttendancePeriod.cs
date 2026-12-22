using ModularBlazor.Module.ERP.HR.Core.EmployeeAggregate;

namespace ModularBlazor.Module.ERP.HR.Core.AttendanceAggregate;

/// <summary>
/// A company's attendance month once it has been closed. A closed month cannot be entered or changed; it is reopened by someone with the right to close,
/// and closing it again sends the totals again (the version counts how many times).
/// </summary>
public sealed class AttendancePeriod : AggregateRoot<int>, ITenantOwned
{
    private AttendancePeriod() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public int Year { get; private set; }
    public int Month { get; private set; }
    public bool IsClosed { get; private set; }
    public DateTimeOffset? ClosedAt { get; private set; }
    public string? ClosedBy { get; private set; }
    public int Version { get; private set; }

    public static AttendancePeriod Open(string companyCode, int year, int month)
    {
        AttendanceMonths.Check(year, month);
        return new AttendancePeriod { CompanyCode = Rules.Code(companyCode, Rules.CompanyCodeMaxLength), Year = year, Month = month };
    }

    /// <param name="today">A month closes only after its last day.</param>
    public void Close(string? user, DateTimeOffset at, DateOnly today)
    {
        if (IsClosed) throw new DomainException("This month is already closed.");
        if (today <= AttendanceMonths.Last(Year, Month)) throw new DomainException("A month is closed after its last day.");
        IsClosed = true;
        ClosedAt = at;
        ClosedBy = Rules.Text(user, Employee.UserIdMaxLength, "user");
        Version++;
    }

    public void Reopen()
    {
        if (!IsClosed) throw new DomainException("This month is not closed.");
        IsClosed = false;
        Version++;
    }
}

public sealed class AttendancePeriodSpec : SingleResultSpecification<AttendancePeriod>
{
    public AttendancePeriodSpec(string company, int year, int month) =>
        Query.Where(p => p.CompanyCode == company && p.Year == year && p.Month == month);
}
