using ModularBlazor.Module.ERP.HR.Core.ContractAggregate;

namespace ModularBlazor.Module.ERP.HR.UnitTests;

/// <summary>What a contract may be, without a database.</summary>
public sealed class ContractRules
{
    private static readonly DateOnly Start = new(2027, 1, 1);

    private static ContractDetails Details(ContractType type = ContractType.Permanent, DateOnly? end = null, int? probation = null, int days = 6,
        string? titleEn = "Editor", string? titleAr = null) => new(type, Start, end, probation, titleEn, titleAr, " B ", days);

    private static Contract New(ContractDetails? d = null) => Contract.Create("hq", " e-001 ", 1, d ?? Details());

    [Fact]
    public void ANewContractKeepsItsKeysInUpperCaseAndTheOtherLanguageTitle()
    {
        var c = New();

        (c.CompanyCode, c.EmployeeNumber, c.Sequence, c.JobTitleAr, c.Grade, c.Version).ShouldBe(("HQ", "E-001", 1, "Editor", "B", 0));
    }

    [Fact]
    public void APermanentContractHasNoEndAndTheOthersNeedOne()
    {
        Should.Throw<DomainException>(() => New(Details(ContractType.Permanent, end: new DateOnly(2027, 12, 31))));
        foreach (var type in new[] { ContractType.FixedTerm, ContractType.Seasonal, ContractType.Internship })
            Should.Throw<DomainException>(() => New(Details(type)));
        New(Details(ContractType.FixedTerm, end: new DateOnly(2027, 12, 31))).EffectiveEnd.ShouldBe(new DateOnly(2027, 12, 31));
        Should.NotThrow(() => New(Details(ContractType.PartTime)));
        Should.Throw<DomainException>(() => New(Details(ContractType.FixedTerm, end: new DateOnly(2026, 12, 31))));
    }

    [Theory]
    [InlineData(0, 6, true)]
    [InlineData(1, 1, true)]
    [InlineData(3, 7, true)]
    [InlineData(4, 6, false)]
    [InlineData(-1, 6, false)]
    [InlineData(2, 0, false)]
    [InlineData(2, 8, false)]
    public void ProbationIsUpToThreeMonthsAndWorkDaysAreOneToSeven(int probation, int days, bool ok)
    {
        if (ok) Should.NotThrow(() => New(Details(probation: probation, days: days)));
        else Should.Throw<DomainException>(() => New(Details(probation: probation, days: days)));
    }

    [Fact]
    public void TheProbationEndsTheDayBeforeTheSameDayOfALaterMonthAndMustFitTheContract()
    {
        New(Details(probation: 3)).ProbationEndsOn.ShouldBe(new DateOnly(2027, 3, 31));
        New(Details(probation: 0)).ProbationEndsOn.ShouldBeNull();
        Should.Throw<DomainException>(() => New(Details(ContractType.Seasonal, end: new DateOnly(2027, 2, 15), probation: 3)));
    }

    [Fact]
    public void ATitleIsNeeded()
    {
        Should.Throw<DomainException>(() => New(Details(titleEn: " ", titleAr: null)));
    }

    [Fact]
    public void ACoversDayIsInsideItsPeriodAndAnOpenOneNeverEnds()
    {
        var fixedTerm = New(Details(ContractType.FixedTerm, end: new DateOnly(2027, 6, 30)));
        var open = New();

        fixedTerm.Covers(new DateOnly(2026, 12, 31)).ShouldBeFalse();
        fixedTerm.Covers(new DateOnly(2027, 1, 1)).ShouldBeTrue();
        fixedTerm.Covers(new DateOnly(2027, 6, 30)).ShouldBeTrue();
        fixedTerm.Covers(new DateOnly(2027, 7, 1)).ShouldBeFalse();
        open.Covers(new DateOnly(2090, 1, 1)).ShouldBeTrue();
    }

    [Fact]
    public void PeriodsOverlapOnSharedDaysOnlyAndTheLastDayCounts()
    {
        var c = New(Details(ContractType.FixedTerm, end: new DateOnly(2027, 6, 30)));

        c.OverlapsWith(new DateOnly(2027, 6, 30), new DateOnly(2027, 8, 1)).ShouldBeTrue();
        c.OverlapsWith(new DateOnly(2027, 7, 1), null).ShouldBeFalse();
        c.OverlapsWith(new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31)).ShouldBeFalse();
        c.OverlapsWith(new DateOnly(2026, 1, 1), new DateOnly(2027, 1, 1)).ShouldBeTrue();
        New().OverlapsWith(new DateOnly(2090, 1, 1), null).ShouldBeTrue();
    }

    [Fact]
    public void TerminatingSetsTheEffectiveEndAndFreezesTheContract()
    {
        var c = New();

        Should.Throw<DomainException>(() => c.Terminate(new DateOnly(2026, 12, 31), null));
        c.Terminate(new DateOnly(2027, 5, 31), " resigned ");

        (c.IsTerminated, c.EffectiveEnd, c.TerminationReason, c.Version).ShouldBe((true, new DateOnly(2027, 5, 31), "resigned", 1));
        Should.Throw<DomainException>(() => c.Terminate(new DateOnly(2027, 6, 1), null));
        Should.Throw<DomainException>(() => c.Update(Details()));
    }

    [Fact]
    public void AFixedTermContractCannotBeTerminatedAfterItsOwnEnd()
    {
        var c = New(Details(ContractType.FixedTerm, end: new DateOnly(2027, 6, 30)));

        Should.Throw<DomainException>(() => c.Terminate(new DateOnly(2027, 7, 1), null));
        c.Terminate(new DateOnly(2027, 3, 31), null);
        c.EffectiveEnd.ShouldBe(new DateOnly(2027, 3, 31));
    }

    [Fact]
    public void UpdatingChangesTheDetailsAndTheVersion()
    {
        var c = New();

        c.Update(Details(titleEn: "Senior editor", days: 5));

        (c.JobTitleEn, c.WorkingDaysPerWeek, c.Version).ShouldBe(("Senior editor", 5, 1));
    }
}
