namespace ModularBlazor.Module.ERP.HR.Core.LeaveAggregate;

/// <summary>A day the company does not work, whatever the weekday. It is not counted in a leave.</summary>
public sealed class PublicHoliday : AggregateRoot<int>, ITenantOwned
{
    private PublicHoliday() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public DateOnly Date { get; private set; }
    public string NameEn { get; private set; } = "";
    public string NameAr { get; private set; } = "";

    public static PublicHoliday Create(string companyCode, DateOnly date, string? nameEn, string? nameAr)
    {
        var (en, ar) = Rules.Names(nameEn, nameAr);
        return new PublicHoliday { CompanyCode = Rules.Code(companyCode, Rules.CompanyCodeMaxLength), Date = date, NameEn = en, NameAr = ar };
    }
}

public sealed class HolidaysOfCompanySpec : Specification<PublicHoliday>
{
    public HolidaysOfCompanySpec(string company, DateOnly from, DateOnly to) =>
        Query.Where(h => h.CompanyCode == company && h.Date >= from && h.Date <= to).OrderBy(h => h.Date);
}

public sealed class HolidayByDateSpec : SingleResultSpecification<PublicHoliday>
{
    public HolidayByDateSpec(string company, DateOnly date) => Query.Where(h => h.CompanyCode == company && h.Date == date);
}
