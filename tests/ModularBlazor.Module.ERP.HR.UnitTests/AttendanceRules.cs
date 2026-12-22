using ModularBlazor.Module.ERP.HR.Core.AttendanceAggregate;

namespace ModularBlazor.Module.ERP.HR.UnitTests;

public sealed class AttendanceRulesTests
{
    private static AttendanceDetails Details(decimal worked = 22, decimal absent = 1, int late = 35, decimal overtime = 6.5m, string? note = null) =>
        new(worked, absent, late, overtime, note);

    [Fact]
    public void ARecordKeepsItsTotalsAndNormalisesCodes()
    {
        var r = AttendanceRecord.Create(" hq ", " e-001 ", 2027, 3, Details(note: " late bus "));

        (r.CompanyCode, r.EmployeeNumber, r.Year, r.Month, r.DaysWorked, r.AbsenceDays, r.LateMinutes, r.OvertimeHours, r.Note)
            .ShouldBe(("HQ", "E-001", 2027, 3, 22m, 1m, 35, 6.5m, "late bus"));
    }

    [Theory]
    [InlineData(1999, 3)]
    [InlineData(2027, 0)]
    [InlineData(2027, 13)]
    public void TheMonthMustBeARealOne(int year, int month) =>
        Should.Throw<DomainException>(() => AttendanceRecord.Create("hq", "e-001", year, month, Details()));

    [Fact]
    public void DaysAreWholeOrHalfNeverNegativeAndNeverMoreThanTheMonthHas()
    {
        Should.Throw<DomainException>(() => AttendanceRecord.Create("hq", "e", 2027, 3, Details(worked: 21.25m)));
        Should.Throw<DomainException>(() => AttendanceRecord.Create("hq", "e", 2027, 3, Details(absent: -1)));
        Should.Throw<DomainException>(() => AttendanceRecord.Create("hq", "e", 2027, 2, Details(worked: 28, absent: 1))); // February 2027 has 28 days
        Should.NotThrow(() => AttendanceRecord.Create("hq", "e", 2027, 2, Details(worked: 27.5m, absent: 0.5m)));
    }

    [Fact]
    public void LateMinutesAndOvertimeAreBounded()
    {
        Should.Throw<DomainException>(() => AttendanceRecord.Create("hq", "e", 2027, 3, Details(late: -1)));
        Should.Throw<DomainException>(() => AttendanceRecord.Create("hq", "e", 2027, 3, Details(late: AttendanceRecord.MaxLateMinutes + 1)));
        Should.Throw<DomainException>(() => AttendanceRecord.Create("hq", "e", 2027, 3, Details(overtime: 1.1m))); // not a quarter hour
        Should.Throw<DomainException>(() => AttendanceRecord.Create("hq", "e", 2027, 3, Details(overtime: 401)));
        Should.NotThrow(() => AttendanceRecord.Create("hq", "e", 2027, 3, Details(overtime: 10.25m)));
    }

    [Fact]
    public void AnUpdateBumpsTheVersionOnlyWhenItPasses()
    {
        var r = AttendanceRecord.Create("hq", "e", 2027, 3, Details());

        r.Update(Details(worked: 20, absent: 3));
        Should.Throw<DomainException>(() => r.Update(Details(worked: 40)));

        (r.DaysWorked, r.AbsenceDays, r.Version).ShouldBe((20m, 3m, 1));
    }

    [Fact]
    public void AMonthClosesAfterItsLastDayAndReopensOnce()
    {
        var p = AttendancePeriod.Open("hq", 2027, 3);

        Should.Throw<DomainException>(() => p.Close("u", TestClock.Start, new DateOnly(2027, 3, 31))); // the last day itself is too early
        Should.Throw<DomainException>(() => p.Reopen()); // not closed yet
        p.Close(" boss ", TestClock.Start, new DateOnly(2027, 4, 1));
        (p.IsClosed, p.ClosedBy, p.ClosedAt, p.Version).ShouldBe((true, "boss", TestClock.Start, 1));
        Should.Throw<DomainException>(() => p.Close("u", TestClock.Start, new DateOnly(2027, 4, 1)));
        p.Reopen();
        (p.IsClosed, p.Version).ShouldBe((false, 2));
    }

    [Fact]
    public void TheMonthsFirstAndLastDaysFollowTheCalendar()
    {
        AttendanceMonths.First(2028, 2).ShouldBe(new DateOnly(2028, 2, 1));
        AttendanceMonths.Last(2028, 2).ShouldBe(new DateOnly(2028, 2, 29)); // a leap year
        AttendanceMonths.Last(2027, 2).ShouldBe(new DateOnly(2027, 2, 28));
    }
}
