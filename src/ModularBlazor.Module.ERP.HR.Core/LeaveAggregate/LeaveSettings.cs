namespace ModularBlazor.Module.ERP.HR.Core.LeaveAggregate;

/// <summary>A company's weekly days off. Until it is saved, the company's only day off is Friday.</summary>
public sealed class LeaveSettings : AggregateRoot<int>, ITenantOwned
{
    public static readonly IReadOnlyList<DayOfWeek> DefaultDaysOff = [DayOfWeek.Friday];

    private LeaveSettings() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";

    /// <summary>The weekdays, as numbers (0 is Sunday) joined by commas: "5,6".</summary>
    public string DaysOffText { get; private set; } = "";

    public int Version { get; private set; }

    public IReadOnlyList<DayOfWeek> DaysOff => Parse(DaysOffText);

    public static IReadOnlyList<DayOfWeek> Parse(string text) =>
        [.. text.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(s => (DayOfWeek)int.Parse(s)).Distinct().OrderBy(d => (int)d)];

    public static LeaveSettings Create(string companyCode, IReadOnlyList<DayOfWeek> daysOff)
    {
        var settings = new LeaveSettings { CompanyCode = Rules.Code(companyCode, Rules.CompanyCodeMaxLength) };
        settings.Set(daysOff);
        return settings;
    }

    public void Update(IReadOnlyList<DayOfWeek> daysOff)
    {
        Set(daysOff);
        Version++;
    }

    private void Set(IReadOnlyList<DayOfWeek> daysOff)
    {
        var days = daysOff.Distinct().OrderBy(d => (int)d).ToList();
        if (days.Any(d => !Enum.IsDefined(d))) throw new DomainException("A weekday is Sunday to Saturday.");
        if (days.Count > 3) throw new DomainException("A company cannot have more than 3 days off a week.");
        DaysOffText = string.Join(',', days.Select(d => (int)d));
    }
}

public sealed class LeaveSettingsSpec : SingleResultSpecification<LeaveSettings>
{
    public LeaveSettingsSpec(string company) => Query.Where(s => s.CompanyCode == company);
}
