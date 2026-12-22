using Ardalis.Result;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Contracts.Security;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.HR.Core.AttendanceAggregate;
using ModularBlazor.Module.ERP.HR.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.HR.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.HR.Core.LeaveAggregate;
using ModularBlazor.Module.ERP.HR.Infrastructure.Data;
using ModularBlazor.Module.ERP.HR.UseCases.Attendance;

namespace ModularBlazor.Module.ERP.HR.IntegrationTests.Data;

/// <summary>Attendance in a real database: entering, importing, closing a month and what Payroll is told.</summary>
public sealed class AttendanceTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;
    private static readonly DateTimeOffset Seeded = new(2027, 1, 5, 9, 0, 0, TimeSpan.Zero);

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

    private sealed class Fixture(HRDbContext context, DateTimeOffset? now = null)
    {
        public Events Events { get; } = new();
        private readonly TimeProvider _clock = new Clock(now ?? new DateTimeOffset(2027, 4, 2, 9, 0, 0, TimeSpan.Zero));
        private readonly EfRepository<Employee> _employees = new(context);
        private readonly EfRepository<AttendanceRecord> _records = new(context);
        private readonly EfRepository<AttendancePeriod> _periods = new(context);
        private UnpaidLeaveCalculator Unpaid => new(new EfRepository<LeaveRequest>(context), new EfRepository<LeaveType>(context), new EfRepository<LeaveSettings>(context), new EfRepository<PublicHoliday>(context));

        private async Task<T> SaveAsync<T>(ValueTask<T> work)
        {
            var result = await work;
            await context.SaveChangesAsync(Ct);
            return result;
        }

        public Task<Result<AttendanceMonthDto>> MonthAsync(int year = 2027, int month = 3) =>
            new GetAttendanceMonthHandler(_employees, _records, _periods, Unpaid).Handle(new GetAttendanceMonthQuery("hq", year, month), Ct).AsTask();
        public Task<Result<AttendanceRowDto>> SaveRowAsync(string employee, int? version, AttendanceInput input, int year = 2027, int month = 3) =>
            SaveAsync(new SaveAttendanceHandler(_employees, _records, _periods).Handle(new SaveAttendanceCommand("hq", year, month, employee, version, input), Ct));
        public Task<Result<AttendanceImportDto>> ImportAsync(params (string Employee, AttendanceInput Input)[] rows) =>
            SaveAsync(new ImportAttendanceHandler(_employees, _records, _periods).Handle(
                new ImportAttendanceCommand("hq", 2027, 3, [.. rows.Select(r => new AttendanceImportRow(r.Employee, r.Input))]), Ct));
        public Task<Result<AttendancePeriodDto>> CloseAsync(int month = 3) =>
            SaveAsync(new CloseAttendanceHandler(_periods, _records, Unpaid, Events, new Access("u-boss"), _clock).Handle(new CloseAttendanceCommand("hq", 2027, month), Ct));
        public Task<Result<AttendancePeriodDto>> ReopenAsync() =>
            SaveAsync(new ReopenAttendanceHandler(_periods).Handle(new ReopenAttendanceCommand("hq", 2027, 3), Ct));
    }

    private static AttendanceInput Totals(decimal worked = 21, decimal absent = 1, int late = 20, decimal overtime = 4) => new(worked, absent, late, overtime, null);

    /// <summary>E-001 (hired 2020) and E-002 (hired 10 March 2027) work in March 2027; E-003 left in February. E-001 has unpaid leave from 28 March to 1 April.</summary>
    private async Task SeedAsync(string tenant)
    {
        await using var context = database.For(tenant);
        context.Add(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        context.Add(Employee.Create("HQ", "E-001", new EmployeeDetails("Mona Adel", "منى عادل", null, null, new DateOnly(2020, 1, 1), null, null)));
        context.Add(Employee.Create("HQ", "E-002", new EmployeeDetails("Omar Said", null, null, null, new DateOnly(2027, 3, 10), null, null)));
        var gone = Employee.Create("HQ", "E-003", new EmployeeDetails("Hana Ali", null, null, null, new DateOnly(2024, 1, 1), null, null));
        gone.ChangeStatus(EmployeeStatus.Left, new DateOnly(2027, 2, 20), null);
        context.Add(gone);
        context.Add(LeaveType.Create("HQ", "UNPAID", new LeaveTypeDetails("Unpaid", null, false, false, 0, null)));
        context.Add(LeaveType.Create("HQ", "SICK", new LeaveTypeDetails("Sick", null, true, false, 0, null)));
        var unpaid = LeaveRequest.Create("HQ", "E-001", 1, new LeaveDetails("UNPAID", new DateOnly(2027, 3, 28), new DateOnly(2027, 3, 31), false, null), 4);
        unpaid.Submit(4, Seeded);
        unpaid.Approve("u-boss", null, Seeded);
        context.Add(unpaid);
        var paid = LeaveRequest.Create("HQ", "E-001", 2, new LeaveDetails("SICK", new DateOnly(2027, 3, 14), new DateOnly(2027, 3, 15), false, null), 2);
        paid.Submit(2, Seeded);
        paid.Approve("u-boss", null, Seeded);
        context.Add(paid);
        await context.SaveChangesAsync(Ct);
    }

    [Fact]
    public async Task AMonthListsTheEmployeesWhoWorkedInItWithTheirUnpaidLeaveAndNoTotalsUntilEntered()
    {
        await SeedAsync("a1");
        await using var context = database.For("a1");
        var f = new Fixture(context);

        var month = (await f.MonthAsync()).Value;

        month.Rows.Select(r => r.EmployeeNumber).ShouldBe(["E-001", "E-002"]); // E-003 left before March
        month.Rows[0].UnpaidLeaveDays.ShouldBe(4m); // the paid sick leave is not counted
        month.Rows[0].DaysWorked.ShouldBeNull();
        (month.Closed, month.PeriodVersion).ShouldBe((false, 0));
        (await f.MonthAsync(2027, 13)).Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public async Task ARowThatIsNotSavedYetSaysSoInsteadOfBlamingSomeoneElse()
    {
        await SeedAsync("a-nv");
        await using var context = database.For("a-nv");
        var f = new Fixture(context);

        var result = await f.SaveRowAsync("e-001", 0, Totals()); // a new row is saved without a version

        result.Status.ShouldBe(ResultStatus.Conflict);
        result.Errors.Single().ShouldContain("no version");
    }

    [Fact]
    public async Task TotalsAreEnteredThenChangedWithTheVersion()
    {
        await SeedAsync("a2");
        await using var context = database.For("a2");
        var f = new Fixture(context);

        var first = await f.SaveRowAsync("e-001", null, Totals());
        var again = await f.SaveRowAsync("e-001", null, Totals()); // it exists now: a stale (missing) version
        var changed = await f.SaveRowAsync("e-001", 0, Totals(worked: 20));

        (first.Value.DaysWorked, first.Value.Version).ShouldBe((21m, 0));
        again.Status.ShouldBe(ResultStatus.Conflict);
        (changed.Value.DaysWorked, changed.Value.Version).ShouldBe((20m, 1));
        (await f.SaveRowAsync("e-001", 0, Totals())).Status.ShouldBe(ResultStatus.Conflict);
        (await f.MonthAsync()).Value.Rows[0].DaysWorked.ShouldBe(20m);
    }

    [Fact]
    public async Task OnlyEmployeesWhoWereAtWorkHaveTotalsAndTheNumbersAreChecked()
    {
        await SeedAsync("a3");
        await using var context = database.For("a3");
        var f = new Fixture(context);

        (await f.SaveRowAsync("nobody", null, Totals())).Status.ShouldBe(ResultStatus.NotFound);
        (await f.SaveRowAsync("e-003", null, Totals())).Status.ShouldBe(ResultStatus.Invalid); // left in February
        (await f.SaveRowAsync("e-002", null, Totals(), month: 2)).Status.ShouldBe(ResultStatus.Invalid); // hired in March
        await Should.ThrowAsync<DomainException>(async () => await f.SaveRowAsync("e-001", null, Totals(worked: 40)));
    }

    [Fact]
    public async Task AnImportReplacesTheTotalsAllOrNothing()
    {
        await SeedAsync("a4");
        await using var context = database.For("a4");
        var f = new Fixture(context);
        await f.SaveRowAsync("e-001", null, Totals());

        var bad = await f.ImportAsync(("e-002", Totals()), ("e-001", Totals(worked: 50)));
        var duplicate = await f.ImportAsync(("e-001", Totals()), ("E-001", Totals()));
        var unknown = await f.ImportAsync(("e-009", Totals()));
        var empty = await f.ImportAsync();
        var afterBad = (await f.MonthAsync()).Value.Rows;
        var good = await f.ImportAsync(("e-001", Totals(worked: 18)), ("e-002", Totals(worked: 15, absent: 0)));
        var after = (await f.MonthAsync()).Value.Rows;

        (bad.Status, bad.ValidationErrors.Single().ErrorMessage).ShouldBe((ResultStatus.Invalid, "Line 2: Days worked and absent are more than the 31 days of the month."));
        (duplicate.Status, unknown.Status, empty.Status).ShouldBe((ResultStatus.Invalid, ResultStatus.Invalid, ResultStatus.Invalid));
        (afterBad[0].DaysWorked, afterBad[1].DaysWorked).ShouldBe((21m, null)); // the good first line of the bad import was not kept
        good.Value.Saved.ShouldBe(2);
        (after[0].DaysWorked, after[0].Version, after[1].DaysWorked).ShouldBe((18m, 1, 15m));
    }

    [Fact]
    public async Task ClosingSendsEachEmployeesTotalsAndUnpaidLeaveToPayrollAndLocksTheMonth()
    {
        await SeedAsync("a5");
        await using var context = database.For("a5");
        var f = new Fixture(context);
        await f.SaveRowAsync("e-002", null, Totals(worked: 15, absent: 0, late: 0, overtime: 0));

        var closed = await f.CloseAsync();

        closed.Value.Closed.ShouldBeTrue();
        (closed.Value.ClosedBy, closed.Value.Version).ShouldBe(("u-boss", 1));
        var sent = f.Events.Published.Select(e => (AttendanceClosed)e.Data).ToList();
        f.Events.Published.ShouldAllBe(e => e.Type == "erp-hr.attendance-closed.v1");
        sent.Select(s => s.EmployeeNumber).ShouldBe(["E-001", "E-002"]); // E-001 has only unpaid leave, still told
        sent[0].ShouldBe(new AttendanceClosed("HQ", "E-001", 2027, 3, 0, 0, 0, 0, 4, 1));
        sent[1].ShouldBe(new AttendanceClosed("HQ", "E-002", 2027, 3, 15, 0, 0, 0, 0, 1));
        (await f.SaveRowAsync("e-002", 0, Totals())).Status.ShouldBe(ResultStatus.Conflict);
        (await f.ImportAsync(("e-002", Totals()))).Status.ShouldBe(ResultStatus.Conflict);
        (await f.MonthAsync()).Value.Closed.ShouldBeTrue();
    }

    [Fact]
    public async Task AMonthCannotBeClosedBeforeItEndsOrTwice()
    {
        await SeedAsync("a6");
        await using var context = database.For("a6");
        var f = new Fixture(context);

        await Should.ThrowAsync<DomainException>(async () => await f.CloseAsync(month: 4)); // today is 2 April
        await f.CloseAsync();
        await Should.ThrowAsync<DomainException>(async () => await f.CloseAsync());
        (await new Fixture(context).ReopenAsync()).Value.Closed.ShouldBeFalse();
    }

    [Fact]
    public async Task ReopeningAllowsChangesAndClosingAgainSendsTheTotalsWithAHigherRevision()
    {
        await SeedAsync("a7");
        await using var context = database.For("a7");
        var f = new Fixture(context);
        await f.SaveRowAsync("e-002", null, Totals());
        await f.CloseAsync();

        await f.ReopenAsync();
        var edited = await f.SaveRowAsync("e-002", 0, Totals(worked: 14));
        await f.CloseAsync();

        edited.IsSuccess.ShouldBeTrue();
        var second = f.Events.Published.Select(e => (AttendanceClosed)e.Data).Where(s => s.Revision == 3).ToList();
        second.Single(s => s.EmployeeNumber == "E-002").DaysWorked.ShouldBe(14m);
        (await f.ReopenAsync()).IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task AMonthNeverClosedCannotBeReopenedAndTenantsAreSeparate()
    {
        await SeedAsync("a8");
        await SeedAsync("a9");
        await using (var context = database.For("a8"))
        {
            var f = new Fixture(context);
            (await f.ReopenAsync()).Status.ShouldBe(ResultStatus.NotFound);
            await f.CloseAsync();
        }
        await using var other = database.For("a9");
        (await new Fixture(other).MonthAsync()).Value.Closed.ShouldBeFalse();
    }
}
