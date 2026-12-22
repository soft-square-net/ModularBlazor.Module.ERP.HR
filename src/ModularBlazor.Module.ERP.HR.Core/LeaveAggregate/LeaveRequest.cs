using ModularBlazor.Module.ERP.HR.Core.EmployeeAggregate;

namespace ModularBlazor.Module.ERP.HR.Core.LeaveAggregate;

public enum LeaveStatus
{
    Draft = 0,
    Submitted = 1,
    Approved = 2,
    Rejected = 3,
    Cancelled = 4
}

/// <summary>What is typed on the leave request form.</summary>
public sealed record LeaveDetails(string LeaveTypeCode, DateOnly From, DateOnly To, bool HalfDay, string? Reason);

/// <summary>
/// One employee's request for leave. It is a draft until it is submitted; then it is approved or rejected, and an
/// approved one can still be cancelled before it begins. A request stays inside one calendar year, so each year's
/// balance counts whole requests. Its days are the working days of the period (not weekly days off or holidays), counted
/// when it is submitted.
/// </summary>
public sealed class LeaveRequest : AggregateRoot<int>, ITenantOwned
{
    public const int ReasonMaxLength = 500;

    private LeaveRequest() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public string EmployeeNumber { get; private set; } = "";

    /// <summary>1, 2, 3 ... within the employee.</summary>
    public int Sequence { get; private set; }

    public string LeaveTypeCode { get; private set; } = "";
    public DateOnly From { get; private set; }
    public DateOnly To { get; private set; }
    public bool HalfDay { get; private set; }
    public decimal Days { get; private set; }
    public string? Reason { get; private set; }
    public LeaveStatus Status { get; private set; }
    public DateTimeOffset? SubmittedAt { get; private set; }
    public string? DecidedBy { get; private set; }
    public DateTimeOffset? DecidedAt { get; private set; }
    public string? DecisionNote { get; private set; }
    public int Version { get; private set; }

    /// <summary>Takes the days of the employee's calendar: submitted and approved requests count against the balance and may not overlap.</summary>
    public bool IsLive => Status is LeaveStatus.Submitted or LeaveStatus.Approved;

    public bool OverlapsWith(DateOnly from, DateOnly to) => From <= to && from <= To;

    public static LeaveRequest Create(string companyCode, string employeeNumber, int sequence, LeaveDetails details, decimal days)
    {
        var request = new LeaveRequest
        {
            CompanyCode = Rules.Code(companyCode, Rules.CompanyCodeMaxLength),
            EmployeeNumber = Rules.Code(employeeNumber, Employee.NumberMaxLength),
            Sequence = sequence,
            Status = LeaveStatus.Draft
        };
        request.Set(details, days);
        return request;
    }

    public void Edit(LeaveDetails details, decimal days)
    {
        if (Status != LeaveStatus.Draft) throw new DomainException("Only a draft can be changed. Cancel this request and make a new one.");
        Set(details, days);
        Version++;
    }

    private void Set(LeaveDetails d, decimal days)
    {
        if (d.To < d.From) throw new DomainException("A leave cannot end before it starts.");
        if (d.From.Year != d.To.Year) throw new DomainException("A leave stays inside one calendar year: make one request for each year.");
        if (d.HalfDay && d.From != d.To) throw new DomainException("A half day is a single day.");
        if (days <= 0) throw new DomainException("There is no working day in that period.");
        (LeaveTypeCode, From, To, HalfDay, Days, Reason) = (Rules.Code(d.LeaveTypeCode, LeaveType.CodeMaxLength), d.From, d.To, d.HalfDay, days, Rules.Text(d.Reason, ReasonMaxLength, "reason"));
    }

    /// <param name="days">The working days of the period as they are today.</param>
    public void Submit(decimal days, DateTimeOffset at)
    {
        if (Status != LeaveStatus.Draft) throw new DomainException("Only a draft can be submitted.");
        if (days <= 0) throw new DomainException("There is no working day in that period.");
        Days = days;
        Status = LeaveStatus.Submitted;
        SubmittedAt = at;
        Version++;
    }

    public void Approve(string? user, string? note, DateTimeOffset at) => Decide(LeaveStatus.Approved, user, note, at);

    public void Reject(string? user, string? note, DateTimeOffset at)
    {
        if (string.IsNullOrWhiteSpace(note)) throw new DomainException("Say why the leave is rejected.");
        Decide(LeaveStatus.Rejected, user, note, at);
    }

    private void Decide(LeaveStatus status, string? user, string? note, DateTimeOffset at)
    {
        if (Status != LeaveStatus.Submitted) throw new DomainException("Only a submitted request can be approved or rejected.");
        Status = status;
        DecidedBy = Rules.Text(user, Employee.UserIdMaxLength, "user");
        DecidedAt = at;
        DecisionNote = Rules.Text(note, ReasonMaxLength, "note");
        Version++;
    }

    /// <param name="today">An approved leave can be cancelled until the day it begins.</param>
    public void Cancel(DateOnly today)
    {
        if (Status is LeaveStatus.Rejected or LeaveStatus.Cancelled) throw new DomainException("This request is already closed.");
        if (Status == LeaveStatus.Approved && From <= today) throw new DomainException("A leave that has begun cannot be cancelled.");
        Status = LeaveStatus.Cancelled;
        Version++;
    }
}

public sealed class LeaveRequestsOfEmployeeSpec : Specification<LeaveRequest>
{
    public LeaveRequestsOfEmployeeSpec(string company, string employee) =>
        Query.Where(r => r.CompanyCode == company && r.EmployeeNumber == employee).OrderByDescending(r => r.From);
}

public sealed class LeaveRequestBySequenceSpec : SingleResultSpecification<LeaveRequest>
{
    public LeaveRequestBySequenceSpec(string company, string employee, int sequence) =>
        Query.Where(r => r.CompanyCode == company && r.EmployeeNumber == employee && r.Sequence == sequence);
}

/// <summary>A company's requests with a status, oldest first: the queue an approver works.</summary>
public sealed class LeaveRequestsByStatusSpec : Specification<LeaveRequest>
{
    public LeaveRequestsByStatusSpec(string company, LeaveStatus status) =>
        Query.Where(r => r.CompanyCode == company && r.Status == status).OrderBy(r => r.From).ThenBy(r => r.EmployeeNumber).AsNoTracking();
}

/// <summary>A company's submitted and approved requests that touch the period: the leave calendar.</summary>
public sealed class LeaveRequestsInPeriodSpec : Specification<LeaveRequest>
{
    public LeaveRequestsInPeriodSpec(string company, DateOnly from, DateOnly to) =>
        Query.Where(r => r.CompanyCode == company && (r.Status == LeaveStatus.Submitted || r.Status == LeaveStatus.Approved) && r.From <= to && r.To >= from)
            .OrderBy(r => r.From).AsNoTracking();
}

public sealed class LiveLeaveOfEmployeeSpec : Specification<LeaveRequest>
{
    public LiveLeaveOfEmployeeSpec(string company, string employee) =>
        Query.Where(r => r.CompanyCode == company && r.EmployeeNumber == employee && (r.Status == LeaveStatus.Submitted || r.Status == LeaveStatus.Approved));
}
