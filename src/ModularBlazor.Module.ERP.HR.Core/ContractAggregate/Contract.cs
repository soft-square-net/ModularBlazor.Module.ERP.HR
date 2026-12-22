using ModularBlazor.Module.ERP.HR.Core.EmployeeAggregate;

namespace ModularBlazor.Module.ERP.HR.Core.ContractAggregate;

public enum ContractType
{
    Permanent = 0,
    FixedTerm = 1,
    PartTime = 2,
    Seasonal = 3,
    Internship = 4
}

/// <summary>What is typed on the contract form. Pay is not here: HR never holds salaries.</summary>
public sealed record ContractDetails(
    ContractType Type, DateOnly StartDate, DateOnly? EndDate, int? ProbationMonths, string? JobTitleEn, string? JobTitleAr, string? Grade, int WorkingDaysPerWeek);

/// <summary>
/// One employment contract of an employee. An employee's contracts never overlap (the use case checks it against the others):
/// the one in force on a day is the one whose period holds that day. A contract that has begun is ended by terminating it,
/// never deleted: the history stays.
/// </summary>
public sealed class Contract : AggregateRoot<int>, ITenantOwned
{
    public const int GradeMaxLength = 50;
    public const int ReasonMaxLength = 500;

    /// <summary>The longest probation, in months (Egyptian labour law).</summary>
    public const int MaxProbationMonths = 3;

    private Contract() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public string EmployeeNumber { get; private set; } = "";

    /// <summary>1, 2, 3 ... within the employee.</summary>
    public int Sequence { get; private set; }

    public ContractType Type { get; private set; }
    public DateOnly StartDate { get; private set; }
    public DateOnly? EndDate { get; private set; }
    public int? ProbationMonths { get; private set; }
    public string JobTitleEn { get; private set; } = "";
    public string JobTitleAr { get; private set; } = "";
    public string? Grade { get; private set; }
    public int WorkingDaysPerWeek { get; private set; }
    public DateOnly? TerminatedOn { get; private set; }
    public string? TerminationReason { get; private set; }
    public int Version { get; private set; }

    public bool IsTerminated => TerminatedOn is not null;

    /// <summary>The last day of the contract: the day it was terminated, else its end date; open when it has neither.</summary>
    public DateOnly? EffectiveEnd => TerminatedOn ?? EndDate;

    /// <summary>The last day of the probation, when there is one.</summary>
    public DateOnly? ProbationEndsOn => ProbationMonths is > 0 ? StartDate.AddMonths(ProbationMonths.Value).AddDays(-1) : null;

    public bool Covers(DateOnly day) => day >= StartDate && (EffectiveEnd is not { } end || day <= end);

    public bool OverlapsWith(DateOnly start, DateOnly? end) =>
        (end is not { } e || e >= StartDate) && (EffectiveEnd is not { } mine || mine >= start);

    public static Contract Create(string companyCode, string employeeNumber, int sequence, ContractDetails details)
    {
        var contract = new Contract
        {
            CompanyCode = Rules.Code(companyCode, Rules.CompanyCodeMaxLength),
            EmployeeNumber = Rules.Code(employeeNumber, Employee.NumberMaxLength),
            Sequence = sequence
        };
        contract.Set(details);
        return contract;
    }

    public void Update(ContractDetails details)
    {
        if (IsTerminated) throw new DomainException("A terminated contract cannot be changed.");
        Set(details);
        Version++;
    }

    private void Set(ContractDetails d)
    {
        var (titleEn, titleAr) = Rules.Names(d.JobTitleEn, d.JobTitleAr);
        var grade = Rules.Text(d.Grade, GradeMaxLength, "grade");
        if (!Enum.IsDefined(d.Type)) throw new DomainException("Choose a contract type.");
        if (d.WorkingDaysPerWeek is < 1 or > 7) throw new DomainException("An employee works 1 to 7 days a week.");
        if (d.Type == ContractType.Permanent && d.EndDate is not null)
            throw new DomainException("A permanent contract has no end date.");
        if (d.Type is ContractType.FixedTerm or ContractType.Seasonal or ContractType.Internship && d.EndDate is null)
            throw new DomainException("This kind of contract needs an end date.");
        if (d.EndDate is { } end && end < d.StartDate) throw new DomainException("A contract cannot end before it starts.");
        if (d.ProbationMonths is < 0 or > MaxProbationMonths)
            throw new DomainException($"A probation is at most {MaxProbationMonths} months.");
        var probationMonths = d.ProbationMonths is > 0 ? d.ProbationMonths : null;
        if (probationMonths is { } months && d.EndDate is { } last && d.StartDate.AddMonths(months).AddDays(-1) > last)
            throw new DomainException("The probation must end before the contract does.");

        (Type, StartDate, EndDate, ProbationMonths, JobTitleEn, JobTitleAr, Grade, WorkingDaysPerWeek) =
            (d.Type, d.StartDate, d.EndDate, probationMonths, titleEn, titleAr, grade, d.WorkingDaysPerWeek);
    }

    /// <param name="on">The last day of the contract.</param>
    public void Terminate(DateOnly on, string? reason)
    {
        if (IsTerminated) throw new DomainException("This contract is already terminated.");
        if (on < StartDate) throw new DomainException("A contract cannot be terminated before it starts.");
        if (EndDate is { } end && on > end) throw new DomainException("The contract has already ended by its own end date.");
        TerminatedOn = on;
        TerminationReason = Rules.Text(reason, ReasonMaxLength, "reason");
        Version++;
    }
}

public sealed class ContractsOfEmployeeSpec : Specification<Contract>
{
    public ContractsOfEmployeeSpec(string company, string employee) =>
        Query.Where(c => c.CompanyCode == company && c.EmployeeNumber == employee).OrderByDescending(c => c.StartDate);
}

public sealed class ContractBySequenceSpec : SingleResultSpecification<Contract>
{
    public ContractBySequenceSpec(string company, string employee, int sequence) =>
        Query.Where(c => c.CompanyCode == company && c.EmployeeNumber == employee && c.Sequence == sequence);
}
