using Ardalis.Result;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Contracts.Security;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.HR.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.HR.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.HR.Core.LeaveAggregate;
using ModularBlazor.Module.ERP.HR.Infrastructure.Data;
using ModularBlazor.Module.ERP.HR.UseCases;
using ModularBlazor.Module.ERP.HR.UseCases.Companies;
using ModularBlazor.Module.ERP.HR.UseCases.Leave;

namespace ModularBlazor.Module.ERP.HR.IntegrationTests.Data;

/// <summary>Leave in a real database: setup, requests, balances, approval and the events.</summary>
public sealed class LeaveTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private sealed class Events : IIntegrationEvents
    {
        public List<(string Type, object Data)> Published { get; } = [];

        public IntegrationEnvelope Publish(string type, object data, string subject, string? unitPath = null, string? orgId = null)
        {
            Published.Add((type, data));
            return null!;
        }
    }

    private sealed class Access(string? user) : IAccessScopes
    {
        public string? UserId => user;
        public Task<bool> HasPermissionAsync(string permission, CancellationToken ct = default) => Task.FromResult(true);
        public Task<bool> HasPermissionAsync(string permission, IReadOnlyCollection<string> resourceScopes, CancellationToken ct = default) => Task.FromResult(true);
        public Task<IReadOnlyList<string>> ScopesAsync(string permission, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<string>>([]);
        public Task<IReadOnlyCollection<string>> PermissionsAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyCollection<string>>([]);
        public Task<bool> UserHasPermissionAsync(string userId, string permission, IReadOnlyCollection<string> resourceScopes, CancellationToken ct = default) => Task.FromResult(true);
    }

    private sealed class NoCompanies : ICompanyLookup
    {
        public Task<CompanyInfo?> FindAsync(string code, CancellationToken ct) => Task.FromResult<CompanyInfo?>(null);
    }

    private sealed class Fixture(HRDbContext context, string approver = "u-boss", DateTimeOffset? now = null)
    {
        public Events Events { get; } = new();
        private readonly TimeProvider _clock = new Clock(now ?? new DateTimeOffset(2027, 3, 1, 9, 0, 0, TimeSpan.Zero));
        private readonly EfRepository<Employee> _employees = new(context);
        private readonly EfRepository<LeaveType> _types = new(context);
        private readonly EfRepository<LeaveRequest> _requests = new(context);
        private readonly EfRepository<PublicHoliday> _holidays = new(context);
        private readonly EfRepository<LeaveSettings> _settings = new(context);
        private CompanyDirectory Companies => new(new EfRepository<CompanyCopy>(context), new NoCompanies());
        private WorkingCalendar Calendar => new(_settings, _holidays);

        private async Task<T> SaveAsync<T>(ValueTask<T> work)
        {
            var result = await work;
            await context.SaveChangesAsync(Ct);
            return result;
        }

        public Task<Result<LeaveTypeDto>> CreateTypeAsync(string code, LeaveTypeInput input) => SaveAsync(new CreateLeaveTypeHandler(_types, Companies).Handle(new CreateLeaveTypeCommand("hq", code, input), Ct));
        public Task<Result<LeaveTypeDto>> UpdateTypeAsync(string code, int version, LeaveTypeInput input, bool active = true) => SaveAsync(new UpdateLeaveTypeHandler(_types).Handle(new UpdateLeaveTypeCommand("hq", code, version, input, active), Ct));
        public Task<Result<LeaveSettingsDto>> SettingsAsync(int version, params int[] days) => SaveAsync(new UpdateLeaveSettingsHandler(_settings, Companies).Handle(new UpdateLeaveSettingsCommand("hq", version, days), Ct));
        public Task<Result<LeaveSettingsDto>> GetSettingsAsync() => new GetLeaveSettingsHandler(_settings, Companies).Handle(new GetLeaveSettingsQuery("hq"), Ct).AsTask();
        public Task<Result<HolidayDto>> AddHolidayAsync(DateOnly date) => SaveAsync(new AddHolidayHandler(_holidays, Companies).Handle(new AddHolidayCommand("hq", date, "Holiday", null), Ct));
        public Task<Result> RemoveHolidayAsync(DateOnly date) => SaveAsync(new RemoveHolidayHandler(_holidays).Handle(new RemoveHolidayCommand("hq", date), Ct));
        public Task<Result<IReadOnlyList<HolidayDto>>> HolidaysAsync(int year) => new ListHolidaysHandler(_holidays, Companies).Handle(new ListHolidaysQuery("hq", year), Ct).AsTask();

        public Task<Result<LeaveRequestDto>> CreateAsync(LeaveInput input, string employee = "e-001") =>
            SaveAsync(new CreateLeaveRequestHandler(_employees, _types, _requests, Calendar).Handle(new CreateLeaveRequestCommand("hq", employee, input), Ct));
        public Task<Result<LeaveRequestDto>> UpdateAsync(int seq, int version, LeaveInput input) =>
            SaveAsync(new UpdateLeaveRequestHandler(_employees, _types, _requests, Calendar).Handle(new UpdateLeaveRequestCommand("hq", "e-001", seq, version, input), Ct));
        public Task<Result<LeaveRequestDto>> SubmitAsync(int seq, int version, string employee = "e-001") =>
            SaveAsync(new SubmitLeaveRequestHandler(_employees, _types, _requests, Calendar, Events, _clock).Handle(new SubmitLeaveRequestCommand("hq", employee, seq, version), Ct));
        public Task<Result<LeaveRequestDto>> ApproveAsync(int seq, int version, string employee = "e-001") =>
            SaveAsync(new ApproveLeaveRequestHandler(_employees, _types, _requests, Events, new Access(approver), _clock).Handle(new ApproveLeaveRequestCommand("hq", employee, seq, version, "ok"), Ct));
        public Task<Result<LeaveRequestDto>> RejectAsync(int seq, int version, string? note = "no", string employee = "e-001") =>
            SaveAsync(new RejectLeaveRequestHandler(_employees, _types, _requests, Events, new Access(approver), _clock).Handle(new RejectLeaveRequestCommand("hq", employee, seq, version, note), Ct));
        public Task<Result<LeaveRequestDto>> CancelAsync(int seq, int version) =>
            SaveAsync(new CancelLeaveRequestHandler(_types, _requests, Events, _clock).Handle(new CancelLeaveRequestCommand("hq", "e-001", seq, version), Ct));
        public Task<Result<IReadOnlyList<LeaveBalanceDto>>> BalancesAsync(int year = 2027) => new GetLeaveBalancesHandler(_employees, _types, _requests).Handle(new GetLeaveBalancesQuery("hq", "e-001", year), Ct).AsTask();
        public Task<Result<IReadOnlyList<LeaveRequestDto>>> ListAsync() => new ListLeaveRequestsHandler(_employees, _requests).Handle(new ListLeaveRequestsQuery("hq", "e-001", null), Ct).AsTask();
        public Task<Result<IReadOnlyList<LeaveEntryDto>>> PendingAsync() => new ListPendingLeaveHandler(_requests, _employees).Handle(new ListPendingLeaveQuery("hq"), Ct).AsTask();
        public Task<Result<IReadOnlyList<LeaveEntryDto>>> CalendarAsync(DateOnly from, DateOnly to) => new LeaveCalendarHandler(_requests, _employees).Handle(new LeaveCalendarQuery("hq", from, to), Ct).AsTask();
    }

    private static readonly LeaveTypeInput AnnualInput = new("Annual", "سنوية", true, true, 5, [new LeaveTierDto(0, 15), new LeaveTierDto(1, 21), new LeaveTierDto(10, 30)]);
    private static readonly LeaveTypeInput UnpaidInput = new("Unpaid", null, false, false, 0, null);

    /// <summary>A company, two employees (E-001 has the account u-mona, hired 2020), and the annual and unpaid leave types.</summary>
    private async Task SeedAsync(string tenant)
    {
        await using var context = database.For(tenant);
        context.Add(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        var mona = Employee.Create("HQ", "E-001", new EmployeeDetails("Mona Adel", "منى عادل", null, null, new DateOnly(2020, 1, 1), null, null));
        mona.SetPerson("u-mona");
        context.Add(mona);
        context.Add(Employee.Create("HQ", "E-002", new EmployeeDetails("Omar Said", null, null, null, new DateOnly(2026, 1, 1), null, null)));
        await context.SaveChangesAsync(Ct);
        var f = new Fixture(context);
        (await f.CreateTypeAsync("annual", AnnualInput)).IsSuccess.ShouldBeTrue();
        (await f.CreateTypeAsync("unpaid", UnpaidInput)).IsSuccess.ShouldBeTrue();
    }

    private static LeaveInput Leave(string from, string to, string type = "annual", bool half = false) =>
        new(type, DateOnly.Parse(from), DateOnly.Parse(to), half, null);

    // Sunday 7 March to Thursday 11 March 2027: five working days with Friday off.
    private static readonly LeaveInput FiveDays = Leave("2027-03-07", "2027-03-11");

    [Fact]
    public async Task ALeaveGoesFromDraftToSubmittedToApprovedAndTheBalanceFollows()
    {
        await SeedAsync("l1");
        await using var context = database.For("l1");
        var f = new Fixture(context);

        var draft = await f.CreateAsync(FiveDays);
        var before = (await f.BalancesAsync()).Value.Single();
        var submitted = await f.SubmitAsync(1, 0);
        var pending = (await f.BalancesAsync()).Value.Single();
        var approved = await f.ApproveAsync(1, 1);
        var after = (await f.BalancesAsync()).Value.Single();

        (draft.Value.Status, draft.Value.Days, draft.Value.Sequence).ShouldBe(("draft", 5m, 1));
        (before.CarriedOver, before.Accrued, before.Taken, before.Pending, before.Remaining).ShouldBe((5m, 21m, 0m, 0m, 26m));
        submitted.Value.Status.ShouldBe("submitted");
        (pending.Pending, pending.Remaining).ShouldBe((5m, 26m));
        (approved.Value.Status, approved.Value.DecidedBy).ShouldBe(("approved", "u-boss"));
        (after.Taken, after.Pending, after.Remaining).ShouldBe((5m, 0m, 21m));
        f.Events.Published.Select(e => ((LeaveChanged)e.Data).Status).ShouldBe(["submitted", "approved"]);
        ((LeaveChanged)f.Events.Published[1].Data).IsPaid.ShouldBeTrue();
    }

    [Fact]
    public async Task HolidaysAndTheWeeklyDaysOffTakeDaysOutOfALeave()
    {
        await SeedAsync("l2");
        await using var context = database.For("l2");
        var f = new Fixture(context);

        (await f.GetSettingsAsync()).Value.ShouldBe(new LeaveSettingsDto("HQ", [5], 0), new LeaveSettingsComparer());
        (await f.AddHolidayAsync(new DateOnly(2027, 3, 9))).IsSuccess.ShouldBeTrue();
        (await f.AddHolidayAsync(new DateOnly(2027, 3, 9))).Status.ShouldBe(ResultStatus.Conflict);
        (await f.CreateAsync(FiveDays)).Value.Days.ShouldBe(4m);

        (await f.SettingsAsync(0, 5, 6)).Value.Version.ShouldBe(0); // a first save is version 0
        (await f.SettingsAsync(0, 5, 6)).Value.Version.ShouldBe(1);
        (await f.SettingsAsync(0, 5, 6)).Status.ShouldBe(ResultStatus.Conflict); // version 0 is stale now
        (await f.SettingsAsync(1, 8)).Status.ShouldBe(ResultStatus.Invalid);
        (await f.CreateAsync(Leave("2027-03-12", "2027-03-13"))).Status.ShouldBe(ResultStatus.Invalid); // Friday and Saturday: no working day

        (await f.RemoveHolidayAsync(new DateOnly(2027, 3, 9))).IsSuccess.ShouldBeTrue();
        (await f.RemoveHolidayAsync(new DateOnly(2027, 3, 9))).Status.ShouldBe(ResultStatus.NotFound);
        (await f.HolidaysAsync(2027)).Value.ShouldBeEmpty();
    }

    private sealed class LeaveSettingsComparer : IEqualityComparer<LeaveSettingsDto>
    {
        public bool Equals(LeaveSettingsDto? a, LeaveSettingsDto? b) => a!.CompanyCode == b!.CompanyCode && a.Version == b.Version && a.DaysOff.SequenceEqual(b.DaysOff);
        public int GetHashCode(LeaveSettingsDto o) => o.CompanyCode.GetHashCode();
    }

    [Fact]
    public async Task ALeaveBeyondTheFreeDaysIsRefusedAndPendingDaysAreReserved()
    {
        await SeedAsync("l3");
        await using var context = database.For("l3");
        var f = new Fixture(context);
        await f.CreateAsync(Leave("2027-03-01", "2027-04-30")); // far more than 26 working days
        await f.CreateAsync(Leave("2027-05-02", "2027-05-25")); // 21 working days (24 days, three Fridays)
        await f.CreateAsync(Leave("2027-06-06", "2027-06-10")); // 5 more

        var tooMuch = await f.SubmitAsync(1, 0);
        var first = await f.SubmitAsync(2, 0);
        var third = await f.SubmitAsync(3, 0);

        tooMuch.Status.ShouldBe(ResultStatus.Invalid);
        first.IsSuccess.ShouldBeTrue();
        third.IsSuccess.ShouldBeTrue(); // 21 + 5 = 26 is exactly what is free
        (await f.CreateAsync(Leave("2027-07-04", "2027-07-04"))).IsSuccess.ShouldBeTrue();
        (await f.SubmitAsync(4, 0)).Status.ShouldBe(ResultStatus.Invalid); // nothing is left to reserve
    }

    [Fact]
    public async Task UnpaidLeaveHasNoBalanceAndNoLimit()
    {
        await SeedAsync("l4");
        await using var context = database.For("l4");
        var f = new Fixture(context);

        await f.CreateAsync(Leave("2027-04-01", "2027-06-30", "unpaid"));
        var submitted = await f.SubmitAsync(1, 0);

        submitted.IsSuccess.ShouldBeTrue();
        (await f.BalancesAsync()).Value.Select(b => b.LeaveTypeCode).ShouldBe(["ANNUAL"]);
        ((LeaveChanged)f.Events.Published.Single().Data).IsPaid.ShouldBeFalse();
    }

    [Fact]
    public async Task TwoLiveLeavesCannotCoverTheSameDayButADraftOrARejectedOneDoesNot()
    {
        await SeedAsync("l5");
        await using var context = database.For("l5");
        var f = new Fixture(context);
        await f.CreateAsync(FiveDays);
        await f.CreateAsync(Leave("2027-03-10", "2027-03-14"));
        await f.CreateAsync(Leave("2027-03-10", "2027-03-14"));
        await f.SubmitAsync(1, 0);

        var clash = await f.SubmitAsync(2, 0);
        await f.RejectAsync(1, 1, "busy");
        var afterReject = await f.SubmitAsync(2, 0);

        clash.Status.ShouldBe(ResultStatus.Conflict);
        afterReject.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task NobodyDecidesTheirOwnLeaveAndARejectionNeedsAReason()
    {
        await SeedAsync("l6");
        await using var context = database.For("l6");
        var f = new Fixture(context);
        var own = new Fixture(context, approver: "u-mona");
        await f.CreateAsync(FiveDays);
        await f.SubmitAsync(1, 0);

        (await own.ApproveAsync(1, 1)).Status.ShouldBe(ResultStatus.Forbidden);
        (await own.RejectAsync(1, 1)).Status.ShouldBe(ResultStatus.Forbidden);
        await Should.ThrowAsync<DomainException>(async () => await f.RejectAsync(1, 1, note: " "));
        (await f.ApproveAsync(1, 9)).Status.ShouldBe(ResultStatus.Conflict); // stale version
        (await f.ApproveAsync(1, 1)).IsSuccess.ShouldBeTrue();
        await Should.ThrowAsync<DomainException>(async () => await f.ApproveAsync(1, 2)); // already decided
    }

    [Fact]
    public async Task ADraftCanBeEditedButASubmittedOneCannot()
    {
        await SeedAsync("l7");
        await using var context = database.For("l7");
        var f = new Fixture(context);
        await f.CreateAsync(FiveDays);

        var edited = await f.UpdateAsync(1, 0, Leave("2027-03-07", "2027-03-07", half: true));
        await f.SubmitAsync(1, 1);

        (edited.Value.Days, edited.Value.HalfDay, edited.Value.Version).ShouldBe((0.5m, true, 1));
        await Should.ThrowAsync<DomainException>(async () => await f.UpdateAsync(1, 2, FiveDays));
        (await f.UpdateAsync(1, 0, FiveDays)).Status.ShouldBe(ResultStatus.Conflict);
    }

    [Fact]
    public async Task CancellingADraftIsQuietAndAnApprovedLeaveCancelsOnlyBeforeItBegins()
    {
        await SeedAsync("l8");
        await using var context = database.For("l8");
        var f = new Fixture(context);
        await f.CreateAsync(FiveDays);
        await f.CreateAsync(Leave("2027-04-04", "2027-04-08"));
        await f.CancelAsync(1, 0);
        f.Events.Published.ShouldBeEmpty(); // a draft was never announced

        await f.SubmitAsync(2, 0);
        await f.ApproveAsync(2, 1);
        var cancelled = await f.CancelAsync(2, 2);

        cancelled.Value.Status.ShouldBe("cancelled");
        f.Events.Published.Select(e => ((LeaveChanged)e.Data).Status).ShouldBe(["submitted", "approved", "cancelled"]);
        (await f.BalancesAsync()).Value.Single().Taken.ShouldBe(0m);

        var late = new Fixture(context, now: new DateTimeOffset(2027, 4, 5, 9, 0, 0, TimeSpan.Zero));
        await f.CreateAsync(Leave("2027-04-04", "2027-04-08"));
        await late.SubmitAsync(3, 0);
        await late.ApproveAsync(3, 1);
        await Should.ThrowAsync<DomainException>(async () => await late.CancelAsync(3, 2)); // it began on 4 April
    }

    [Fact]
    public async Task ARequestIsCheckedAgainstTheEmployeeTheTypeAndTheYear()
    {
        await SeedAsync("l9");
        await using var context = database.For("l9");
        var f = new Fixture(context);

        (await f.CreateAsync(FiveDays, "nobody")).Status.ShouldBe(ResultStatus.NotFound);
        (await f.CreateAsync(Leave("2027-03-07", "2027-03-11", "sabbatical"))).Status.ShouldBe(ResultStatus.Invalid);
        (await f.CreateAsync(Leave("2027-12-28", "2028-01-04"))).Status.ShouldBe(ResultStatus.Invalid); // two years
        (await f.CreateAsync(Leave("2027-03-11", "2027-03-07"))).Status.ShouldBe(ResultStatus.Invalid);
        (await f.CreateAsync(Leave("2027-03-07", "2027-03-11", half: true))).Status.ShouldBe(ResultStatus.Invalid);
        (await f.CreateAsync(Leave("2025-12-28", "2026-01-04"), "e-002")).Status.ShouldBe(ResultStatus.Invalid); // before they were hired (2026-01-01 is fine, 2025 is not)
        (await f.CreateAsync(new LeaveInput("annual", null, null, false, null))).Status.ShouldBe(ResultStatus.Invalid);
        (await f.UpdateTypeAsync("annual", 0, AnnualInput, active: false)).IsSuccess.ShouldBeTrue();
        (await f.CreateAsync(FiveDays)).Status.ShouldBe(ResultStatus.Invalid); // inactive type
    }

    [Fact]
    public async Task AnEmployeeWhoLeftCannotAskForLeave()
    {
        await SeedAsync("l10");
        await using (var context = database.For("l10"))
        {
            var e = await new EfRepository<Employee>(context).FirstOrDefaultAsync(new EmployeeByNumberSpec("HQ", "E-002"), Ct);
            e!.ChangeStatus(EmployeeStatus.Left, new DateOnly(2026, 6, 30), null);
            await context.SaveChangesAsync(Ct);
        }
        await using var again = database.For("l10");

        (await new Fixture(again).CreateAsync(Leave("2027-03-07", "2027-03-11"), "e-002")).Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public async Task ThePendingQueueAndTheCalendarListTheEmployeesByName()
    {
        await SeedAsync("l11");
        await using var context = database.For("l11");
        var f = new Fixture(context);
        await f.CreateAsync(FiveDays);
        await f.CreateAsync(Leave("2027-03-14", "2027-03-14"), "e-002");
        await f.SubmitAsync(1, 0);
        await f.SubmitAsync(1, 0, "e-002");
        await f.ApproveAsync(1, 1, "e-002");

        var pending = (await f.PendingAsync()).Value;
        var march = (await f.CalendarAsync(new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 31))).Value;
        var elsewhere = (await f.CalendarAsync(new DateOnly(2027, 5, 1), new DateOnly(2027, 5, 31))).Value;

        pending.Select(p => (p.EmployeeNumber, p.EmployeeNameEn, p.Status)).ShouldBe([("E-001", "Mona Adel", "submitted")]);
        march.Select(c => (c.EmployeeNumber, c.Status)).ShouldBe([("E-001", "submitted"), ("E-002", "approved")]);
        elsewhere.ShouldBeEmpty();
        (await f.CalendarAsync(new DateOnly(2027, 3, 1), new DateOnly(2027, 8, 1))).Status.ShouldBe(ResultStatus.Invalid); // over 100 days
    }

    [Fact]
    public async Task LeaveTypesAreUniquePerCompanyAndVersionedAndTenantsAreSeparate()
    {
        await SeedAsync("l12");
        await SeedAsync("l13");
        await using (var context = database.For("l12"))
        {
            var f = new Fixture(context);
            (await f.CreateTypeAsync("ANNUAL", AnnualInput)).Status.ShouldBe(ResultStatus.Conflict);
            (await f.UpdateTypeAsync("annual", 5, AnnualInput)).Status.ShouldBe(ResultStatus.Conflict);
            (await f.UpdateTypeAsync("nope", 0, AnnualInput)).Status.ShouldBe(ResultStatus.NotFound);
            var updated = await f.UpdateTypeAsync("annual", 0, AnnualInput with { MaxCarryOver = 0 });
            (updated.Value.Version, updated.Value.MaxCarryOver, updated.Value.Tiers.Count).ShouldBe((1, 0m, 3));
        }
        await using var other = database.For("l13");
        var types = await new ListLeaveTypesHandler(new EfRepository<LeaveType>(other), new CompanyDirectory(new EfRepository<CompanyCopy>(other), new NoCompanies()))
            .Handle(new ListLeaveTypesQuery("hq"), Ct);
        types.Value.Single(t => t.Code == "ANNUAL").MaxCarryOver.ShouldBe(5m); // the other tenant's change did not reach it
    }
}
