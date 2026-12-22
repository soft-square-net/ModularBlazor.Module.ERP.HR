namespace ModularBlazor.Module.ERP.HR.Core.LeaveAggregate;

/// <summary>From this many completed years of service, the employee earns this many days a year.</summary>
public sealed record LeaveTier(int FromYearsOfService, decimal DaysPerYear);

/// <summary>What is typed on the leave type form.</summary>
public sealed record LeaveTypeDetails(
    string? NameEn, string? NameAr, bool IsPaid, bool HasBalance, decimal MaxCarryOver, IReadOnlyList<LeaveTier>? Tiers);

/// <summary>
/// A kind of leave of a company (annual, sick, unpaid, ...). One with a balance earns days a year by years of service; one
/// without (unpaid leave, say) has no limit. Its code never changes: requests refer to it.
/// </summary>
public sealed class LeaveType : AggregateRoot<int>, ITenantOwned
{
    public const int CodeMaxLength = 20;
    public const int MaxTiers = 10;
    public const decimal MaxDays = 366m;

    private readonly List<LeaveTier> _tiers = [];

    private LeaveType() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public string Code { get; private set; } = "";
    public string NameEn { get; private set; } = "";
    public string NameAr { get; private set; } = "";
    public bool IsPaid { get; private set; }

    /// <summary>False: no limit and no balance (unpaid leave).</summary>
    public bool HasBalance { get; private set; }

    /// <summary>The most days of an unused balance that move into the next year; 0 is none.</summary>
    public decimal MaxCarryOver { get; private set; }

    public IReadOnlyList<LeaveTier> Tiers => _tiers;
    public bool IsActive { get; private set; }
    public int Version { get; private set; }

    public static LeaveType Create(string companyCode, string code, LeaveTypeDetails details)
    {
        var type = new LeaveType
        {
            CompanyCode = Rules.Code(companyCode, Rules.CompanyCodeMaxLength),
            Code = Rules.Code(code, CodeMaxLength),
            IsActive = true
        };
        type.Set(details);
        return type;
    }

    public void Update(LeaveTypeDetails details, bool isActive)
    {
        Set(details);
        IsActive = isActive;
        Version++;
    }

    private void Set(LeaveTypeDetails d)
    {
        var (en, ar) = Rules.Names(d.NameEn, d.NameAr);
        var tiers = (d.Tiers ?? []).OrderBy(t => t.FromYearsOfService).ToList();
        if (d.MaxCarryOver is < 0 or > MaxDays) throw new DomainException($"The carry-over is 0 to {MaxDays:0} days.");
        if (d.HasBalance)
        {
            if (tiers.Count == 0 || tiers[0].FromYearsOfService != 0)
                throw new DomainException("A leave with a balance needs a first line from 0 years of service.");
            if (tiers.Count > MaxTiers) throw new DomainException($"At most {MaxTiers} lines of entitlement.");
            if (tiers.Select(t => t.FromYearsOfService).Distinct().Count() != tiers.Count)
                throw new DomainException("Two lines of entitlement start at the same year of service.");
            if (tiers.Any(t => t.FromYearsOfService is < 0 or > 60 || t.DaysPerYear <= 0 || t.DaysPerYear > MaxDays))
                throw new DomainException($"A line is from 0 to 60 years of service and 0.5 to {MaxDays:0} days a year.");
            if (tiers.Any(t => t.DaysPerYear * 2 != decimal.Truncate(t.DaysPerYear * 2)))
                throw new DomainException("Days are whole or half days.");
        }
        else if (tiers.Count > 0 || d.MaxCarryOver != 0)
            throw new DomainException("A leave without a balance has no entitlement and no carry-over.");

        (NameEn, NameAr, IsPaid, HasBalance, MaxCarryOver) = (en, ar, d.IsPaid, d.HasBalance, d.MaxCarryOver);
        _tiers.Clear();
        _tiers.AddRange(tiers);
    }
}

public sealed class LeaveTypesOfCompanySpec : Specification<LeaveType>
{
    public LeaveTypesOfCompanySpec(string company) => Query.Where(t => t.CompanyCode == company).OrderBy(t => t.Code);
}

public sealed class LeaveTypeByCodeSpec : SingleResultSpecification<LeaveType>
{
    public LeaveTypeByCodeSpec(string company, string code) => Query.Where(t => t.CompanyCode == company && t.Code == code);
}
