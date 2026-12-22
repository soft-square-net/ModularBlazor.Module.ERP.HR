using ModularBlazor.Module.ERP.HR.Core.LeaveAggregate;

namespace ModularBlazor.Module.ERP.HR.UnitTests;

/// <summary>The counting of leave, and what a leave type, a request and the settings may be, without a database.</summary>
public sealed class LeaveRulesTests
{
    private static readonly IReadOnlySet<DateOnly> NoHolidays = new HashSet<DateOnly>();
    private static readonly DayOfWeek[] Friday = [DayOfWeek.Friday];

    private static LeaveType Annual(decimal carry = 5) => LeaveType.Create("hq", "annual", new LeaveTypeDetails("Annual", "سنوية", true, true, carry,
        [new LeaveTier(0, 15), new LeaveTier(1, 21), new LeaveTier(10, 30)]));

    private static LeaveType Unpaid() => LeaveType.Create("hq", "unpaid", new LeaveTypeDetails("Unpaid", null, false, false, 0, null));

    [Fact]
    public void WorkingDaysSkipTheWeeklyDayOffAndHolidaysAndAHalfDayIsHalf()
    {
        // Sunday 3 January 2027 to Saturday 9 January: six working days with Friday off.
        LeaveRules.WorkingDays(new DateOnly(2027, 1, 3), new DateOnly(2027, 1, 9), Friday, NoHolidays).ShouldBe(6);
        LeaveRules.WorkingDays(new DateOnly(2027, 1, 3), new DateOnly(2027, 1, 9), Friday, new HashSet<DateOnly> { new(2027, 1, 5) }).ShouldBe(5);
        LeaveRules.WorkingDays(new DateOnly(2027, 1, 3), new DateOnly(2027, 1, 9), [DayOfWeek.Friday, DayOfWeek.Saturday], NoHolidays).ShouldBe(5);
        LeaveRules.WorkingDays(new DateOnly(2027, 1, 4), new DateOnly(2027, 1, 4), Friday, NoHolidays, halfDay: true).ShouldBe(0.5m);
        LeaveRules.WorkingDays(new DateOnly(2027, 1, 8), new DateOnly(2027, 1, 8), Friday, NoHolidays, halfDay: true).ShouldBe(0); // a Friday
        LeaveRules.WorkingDays(new DateOnly(2027, 1, 9), new DateOnly(2027, 1, 3), Friday, NoHolidays).ShouldBe(0);
    }

    [Theory]
    [InlineData(2020, 6, 15, 2021, 6, 14, 0)]
    [InlineData(2020, 6, 15, 2021, 6, 15, 1)]
    [InlineData(2020, 2, 29, 2021, 2, 27, 0)]
    [InlineData(2020, 2, 29, 2021, 2, 28, 1)] // a leap-day hire completes the year on 28 February
    [InlineData(2020, 2, 29, 2021, 3, 1, 1)]
    [InlineData(2020, 6, 15, 2030, 12, 31, 10)]
    [InlineData(2030, 1, 1, 2020, 1, 1, 0)]
    public void YearsOfServiceAreTheCompletedYears(int hy, int hm, int hd, int y, int m, int d, int expected) =>
        LeaveRules.YearsOfService(new DateOnly(hy, hm, hd), new DateOnly(y, m, d)).ShouldBe(expected);

    [Fact]
    public void TheEntitlementFollowsTheYearsOfServiceByTheYearsEnd()
    {
        var type = Annual();
        var hired = new DateOnly(2018, 3, 1);

        LeaveRules.YearlyDays(type, hired, 2018).ShouldBe(12.5m); // 15 days, ten months of twelve, down to a half
        LeaveRules.YearlyDays(type, hired, 2019).ShouldBe(21); // one year completed by 31 December 2019... and a year earlier already
        LeaveRules.YearlyDays(type, hired, 2027).ShouldBe(21);
        LeaveRules.YearlyDays(type, hired, 2028).ShouldBe(30); // ten years completed on 1 March 2028
        LeaveRules.YearlyDays(type, hired, 2017).ShouldBe(0); // not yet hired
        LeaveRules.YearlyDays(Unpaid(), hired, 2027).ShouldBe(0);
    }

    [Fact]
    public void TheHireYearIsPaidByTheMonthsLeftIncludingTheHireMonth()
    {
        var type = Annual();

        LeaveRules.YearlyDays(type, new DateOnly(2027, 1, 20), 2027).ShouldBe(15);
        LeaveRules.YearlyDays(type, new DateOnly(2027, 7, 1), 2027).ShouldBe(7.5m);
        LeaveRules.YearlyDays(type, new DateOnly(2027, 12, 31), 2027).ShouldBe(1.0m); // 1/12 of 15 is 1.25, down to 1
    }

    [Fact]
    public void ABalanceCarriesUnusedDaysUpToTheLimitAndSubtractsWhatWasTaken()
    {
        var type = Annual(carry: 5);
        var hired = new DateOnly(2025, 1, 1);
        // 2025: 15 earned, 4 taken -> 11 left, only 5 carry into 2026 (21 earned, 10 taken) -> 16 left, 5 carry into 2027.
        decimal Approved(int y) => y switch { 2025 => 4, 2026 => 10, _ => 0 };

        var b2026 = LeaveRules.BalanceFor(type, hired, 2026, Approved, _ => 0);
        var b2027 = LeaveRules.BalanceFor(type, hired, 2027, Approved, y => y == 2027 ? 2 : 0);

        (b2026.CarriedOver, b2026.Accrued, b2026.Taken, b2026.Remaining).ShouldBe((5, 21, 10, 16));
        (b2027.CarriedOver, b2027.Accrued, b2027.Taken, b2027.Pending, b2027.Remaining).ShouldBe((5, 21, 0, 2, 26));
    }

    [Fact]
    public void ANegativeBalanceIsNotCarriedAndNothingCarriesWithoutALimit()
    {
        var hired = new DateOnly(2025, 1, 1);

        LeaveRules.BalanceFor(Annual(carry: 5), hired, 2026, y => y == 2025 ? 20 : 0, _ => 0).CarriedOver.ShouldBe(0);
        LeaveRules.BalanceFor(Annual(carry: 0), hired, 2026, _ => 0, _ => 0).CarriedOver.ShouldBe(0);
        LeaveRules.BalanceFor(Annual(), hired, 2024, _ => 0, _ => 0).Accrued.ShouldBe(0);
    }

    [Fact]
    public void ALeaveTypeWithABalanceNeedsALineFromYearZeroAndNoDuplicatesOrQuarterDays()
    {
        LeaveTypeDetails With(params LeaveTier[] tiers) => new("Annual", null, true, true, 0, tiers);

        Should.Throw<DomainException>(() => LeaveType.Create("hq", "a", With()));
        Should.Throw<DomainException>(() => LeaveType.Create("hq", "a", With(new LeaveTier(1, 21))));
        Should.Throw<DomainException>(() => LeaveType.Create("hq", "a", With(new LeaveTier(0, 15), new LeaveTier(0, 20))));
        Should.Throw<DomainException>(() => LeaveType.Create("hq", "a", With(new LeaveTier(0, 15.25m))));
        Should.Throw<DomainException>(() => LeaveType.Create("hq", "a", With(new LeaveTier(0, 0))));
        Should.NotThrow(() => LeaveType.Create("hq", "a", With(new LeaveTier(0, 7.5m))));
    }

    [Fact]
    public void ALeaveTypeWithoutABalanceHasNoLinesAndNoCarryOverAndTiersAreKeptInOrder()
    {
        Should.Throw<DomainException>(() => LeaveType.Create("hq", "u", new LeaveTypeDetails("Unpaid", null, false, false, 0, [new LeaveTier(0, 5)])));
        Should.Throw<DomainException>(() => LeaveType.Create("hq", "u", new LeaveTypeDetails("Unpaid", null, false, false, 3, null)));
        var type = LeaveType.Create("hq", " annual ", new LeaveTypeDetails("Annual", null, true, true, 5, [new LeaveTier(10, 30), new LeaveTier(0, 15)]));

        (type.Code, type.CompanyCode, type.NameAr).ShouldBe(("ANNUAL", "HQ", "Annual"));
        type.Tiers.Select(t => t.FromYearsOfService).ShouldBe([0, 10]);
        type.Update(new LeaveTypeDetails("Annual leave", null, true, true, 0, [new LeaveTier(0, 21)]), false);
        (type.Version, type.IsActive, type.Tiers.Count).ShouldBe((1, false, 1));
    }

    private static LeaveRequest Draft(DateOnly? from = null, DateOnly? to = null, bool half = false, decimal days = 3) =>
        LeaveRequest.Create("hq", " e-001 ", 1, new LeaveDetails("annual", from ?? new DateOnly(2027, 3, 1), to ?? new DateOnly(2027, 3, 3), half, null), days);

    [Fact]
    public void ARequestIsADraftThatStaysInOneYearAndNeedsWorkingDays()
    {
        var r = Draft();

        (r.CompanyCode, r.EmployeeNumber, r.LeaveTypeCode, r.Status, r.IsLive).ShouldBe(("HQ", "E-001", "ANNUAL", LeaveStatus.Draft, false));
        Should.Throw<DomainException>(() => Draft(new DateOnly(2027, 3, 3), new DateOnly(2027, 3, 1)));
        Should.Throw<DomainException>(() => Draft(new DateOnly(2027, 12, 30), new DateOnly(2028, 1, 2)));
        Should.Throw<DomainException>(() => Draft(half: true)); // a half day is one day
        Should.Throw<DomainException>(() => Draft(days: 0));
    }

    [Fact]
    public void ADraftIsEditedOnlyWhileItIsADraft()
    {
        var r = Draft();
        r.Edit(new LeaveDetails("annual", new DateOnly(2027, 3, 2), new DateOnly(2027, 3, 2), true, "doctor"), 0.5m);
        (r.Days, r.Reason, r.Version).ShouldBe((0.5m, "doctor", 1));

        r.Submit(0.5m, TestClock.Start);
        Should.Throw<DomainException>(() => r.Edit(new LeaveDetails("annual", new DateOnly(2027, 3, 2), new DateOnly(2027, 3, 2), false, null), 1));
    }

    [Fact]
    public void ARequestMovesThroughSubmitAndDecisionOnce()
    {
        var r = Draft();

        Should.Throw<DomainException>(() => r.Approve("u", null, TestClock.Start)); // not submitted
        r.Submit(3, TestClock.Start);
        r.IsLive.ShouldBeTrue();
        Should.Throw<DomainException>(() => r.Submit(3, TestClock.Start));
        r.Approve(" mgr ", " ok ", TestClock.Start);

        (r.Status, r.DecidedBy, r.DecisionNote, r.DecidedAt, r.IsLive).ShouldBe((LeaveStatus.Approved, "mgr", "ok", TestClock.Start, true));
        Should.Throw<DomainException>(() => r.Reject("mgr", "no", TestClock.Start));
    }

    [Fact]
    public void ARejectionNeedsAReasonAndIsFinal()
    {
        var r = Draft();
        r.Submit(3, TestClock.Start);

        Should.Throw<DomainException>(() => r.Reject("mgr", " ", TestClock.Start));
        r.Reject("mgr", "busy week", TestClock.Start);
        (r.Status, r.IsLive).ShouldBe((LeaveStatus.Rejected, false));
        Should.Throw<DomainException>(() => r.Cancel(new DateOnly(2027, 1, 1)));
    }

    [Fact]
    public void AnApprovedLeaveCanBeCancelledOnlyBeforeItBegins()
    {
        var r = Draft();
        r.Submit(3, TestClock.Start);
        r.Approve("mgr", null, TestClock.Start);

        Should.Throw<DomainException>(() => r.Cancel(new DateOnly(2027, 3, 1)));
        r.Cancel(new DateOnly(2027, 2, 28));
        r.Status.ShouldBe(LeaveStatus.Cancelled);
        Should.Throw<DomainException>(() => r.Cancel(new DateOnly(2027, 2, 28)));
    }

    [Fact]
    public void PeriodsOverlapOnSharedDays()
    {
        var r = Draft();

        r.OverlapsWith(new DateOnly(2027, 3, 3), new DateOnly(2027, 3, 9)).ShouldBeTrue();
        r.OverlapsWith(new DateOnly(2027, 3, 4), new DateOnly(2027, 3, 9)).ShouldBeFalse();
        r.OverlapsWith(new DateOnly(2027, 2, 1), new DateOnly(2027, 2, 28)).ShouldBeFalse();
    }

    [Fact]
    public void TheDaysOffAreKeptInOrderAtMostThreeAndFridayByDefault()
    {
        var s = LeaveSettings.Create("hq", [DayOfWeek.Saturday, DayOfWeek.Friday, DayOfWeek.Friday]);

        (s.CompanyCode, s.DaysOffText).ShouldBe(("HQ", "5,6"));
        s.DaysOff.ShouldBe([DayOfWeek.Friday, DayOfWeek.Saturday]);
        s.Update([]);
        (s.DaysOff.Count, s.Version).ShouldBe((0, 1));
        Should.Throw<DomainException>(() => s.Update([DayOfWeek.Sunday, DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday]));
        LeaveSettings.DefaultDaysOff.ShouldBe([DayOfWeek.Friday]);
    }

    [Fact]
    public void AHolidayNeedsAName()
    {
        var h = PublicHoliday.Create(" hq ", new DateOnly(2027, 10, 6), "Armed Forces Day", null);

        (h.CompanyCode, h.NameAr).ShouldBe(("HQ", "Armed Forces Day"));
        Should.Throw<DomainException>(() => PublicHoliday.Create("hq", new DateOnly(2027, 10, 6), " ", null));
    }
}
