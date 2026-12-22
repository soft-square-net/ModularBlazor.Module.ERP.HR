namespace ModularBlazor.Module.ERP.HR.Core.LeaveAggregate;

/// <summary>The counting of leave, without a database: working days, entitlement by years of service, and a year's balance.</summary>
public static class LeaveRules
{
    /// <summary>The working days from <paramref name="from"/> to <paramref name="to"/>, both included: not a weekly day off, not a holiday. A half day is 0.5.</summary>
    public static decimal WorkingDays(DateOnly from, DateOnly to, IReadOnlyCollection<DayOfWeek> daysOff, IReadOnlySet<DateOnly> holidays, bool halfDay = false)
    {
        if (to < from) return 0;
        var days = 0;
        for (var day = from; day <= to; day = day.AddDays(1))
            if (!daysOff.Contains(day.DayOfWeek) && !holidays.Contains(day)) days++;
        return halfDay && days == 1 ? 0.5m : days;
    }

    /// <summary>The completed years between the hire date and the day.</summary>
    public static int YearsOfService(DateOnly hired, DateOnly on)
    {
        var years = on.Year - hired.Year;
        if (on < hired.AddYears(years)) years--;
        return Math.Max(0, years);
    }

    /// <summary>
    /// What the employee earns for a calendar year: the line of the type with the most years of service they will have
    /// completed by the year's last day. In the year they are hired, only the months from the hire month on count (down to a half day).
    /// </summary>
    public static decimal YearlyDays(LeaveType type, DateOnly hired, int year)
    {
        var yearEnd = new DateOnly(year, 12, 31);
        if (!type.HasBalance || hired > yearEnd) return 0;
        var years = YearsOfService(hired, yearEnd);
        var tier = type.Tiers.Where(t => t.FromYearsOfService <= years).OrderByDescending(t => t.FromYearsOfService).FirstOrDefault();
        if (tier is null) return 0;
        if (hired.Year != year) return tier.DaysPerYear;
        var months = 12 - hired.Month + 1;
        return Math.Floor(tier.DaysPerYear * months / 12m * 2m) / 2m;
    }

    /// <summary>One year's balance of one leave type.</summary>
    public sealed record Balance(decimal CarriedOver, decimal Accrued, decimal Taken, decimal Pending, decimal Remaining);

    /// <summary>
    /// The balance for <paramref name="year"/>, from the hire year on: each year earns its days, takes the approved ones, and carries
    /// its unused days (up to the type's limit) into the next. <paramref name="approved"/> and <paramref name="pending"/> give the days of a year.
    /// </summary>
    public static Balance BalanceFor(LeaveType type, DateOnly hired, int year, Func<int, decimal> approved, Func<int, decimal> pending)
    {
        decimal carried = 0, left = 0;
        for (var y = hired.Year; y <= year; y++)
        {
            carried = y == hired.Year ? 0 : Math.Min(Math.Max(left, 0), type.MaxCarryOver);
            left = carried + YearlyDays(type, hired, y) - approved(y);
        }
        var accrued = YearlyDays(type, hired, year);
        return new Balance(year < hired.Year ? 0 : carried, accrued, approved(year), pending(year), left);
    }
}
