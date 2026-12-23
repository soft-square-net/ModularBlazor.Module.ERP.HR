using Microsoft.EntityFrameworkCore;
using soft.square.net.WebApi.Contracts.Security;
using soft.square.net.WebApi.Data;
using soft.square.net.WebApi.Data.Messaging;
using ModularBlazor.Module.ERP.HR.Core.AttendanceAggregate;
using ModularBlazor.Module.ERP.HR.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.HR.Core.ContractAggregate;
using ModularBlazor.Module.ERP.HR.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.HR.Core.LeaveAggregate;
using ModularBlazor.Module.ERP.HR.Infrastructure.Data;
using ModularBlazor.Module.ERP.HR.UseCases;
using ModularBlazor.Module.ERP.HR.UseCases.Attendance;
using ModularBlazor.Module.ERP.HR.UseCases.Companies;
using ModularBlazor.Module.ERP.HR.UseCases.Contracts;
using ModularBlazor.Module.ERP.HR.UseCases.Employees;
using ModularBlazor.Module.ERP.HR.UseCases.Leave;

namespace ModularBlazor.Module.ERP.HR.IntegrationTests.Data;

/// <summary>
/// With the platform's real integration events: the repositories save on add and update, and the outbox row is written by that save, so a handler must publish BEFORE it saves.
/// A handler that publishes after its save leaves the event unwritten (nothing saves again), and no other module ever hears of it. The other tests use a recording fake and cannot see this.
/// </summary>
public sealed class EventsAreWrittenTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class NoCompanies : ICompanyLookup
    {
        public Task<CompanyInfo?> FindAsync(string code, CancellationToken ct) => Task.FromResult<CompanyInfo?>(null);
    }

    private sealed class NoUnits : IUnitLookup
    {
        public Task<UnitInfo?> FindAsync(Guid unitId, CancellationToken ct) => Task.FromResult<UnitInfo?>(null);
    }

    private sealed class Access : IAccessScopes
    {
        public string? UserId => "u-boss";
        public Task<bool> HasPermissionAsync(string permission, CancellationToken ct = default) => Task.FromResult(true);
        public Task<bool> HasPermissionAsync(string permission, IReadOnlyCollection<string> resourceScopes, CancellationToken ct = default) => Task.FromResult(true);
        public Task<IReadOnlyList<string>> ScopesAsync(string permission, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<string>>([]);
        public Task<IReadOnlyCollection<string>> PermissionsAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyCollection<string>>([]);
        public Task<bool> UserHasPermissionAsync(string userId, string permission, IReadOnlyCollection<string> resourceScopes, CancellationToken ct = default) => Task.FromResult(true);
    }

    private sealed class Clock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    [Fact]
    public async Task EmployeesContractsLeaveAndAttendanceClosingWriteTheirEventsToTheOutbox()
    {
        await using var context = database.For("outbox1");
        context.Add(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        var mona = Employee.Create("HQ", "E-001", new EmployeeDetails("Mona Adel", null, null, null, new DateOnly(2020, 1, 1), null, null));
        mona.SetPerson("u-mona");
        context.Add(mona);
        context.Add(LeaveType.Create("HQ", "UNPAID", new LeaveTypeDetails("Unpaid", null, false, false, 0, null)));
        await context.SaveChangesAsync(Ct);

        var events = new IntegrationEvents<HRDbContext>(context, new IntegrationEventContext(), new IntegrationEventsSettings<HRDbContext>(new IntegrationEventsOptions { Source = "erp-hr" }));
        var employees = new EfRepository<Employee>(context);
        var contracts = new EfRepository<Contract>(context);
        var types = new EfRepository<LeaveType>(context);
        var requests = new EfRepository<LeaveRequest>(context);
        var companies = new CompanyDirectory(new EfRepository<CompanyCopy>(context), new NoCompanies());
        var clock = new Clock(new DateTimeOffset(2027, 4, 2, 9, 0, 0, TimeSpan.Zero));
        var calendar = new WorkingCalendar(new EfRepository<LeaveSettings>(context), new EfRepository<PublicHoliday>(context));

        // Each handler runs alone: the tracker is cleared after it, so a later handler's save cannot write an earlier one's unsaved event.
        // Employees: create, update, status change, then leaving (which also ends the running contract).
        var input = new EmployeeInput("Omar Said", null, null, null, new DateOnly(2027, 1, 1), null, null, null, null, null);
        var created = (await new CreateEmployeeHandler(employees, companies, new NoUnits(), events).Handle(new CreateEmployeeCommand("hq", "e-010", input), Ct)).Value;
        context.ChangeTracker.Clear(); // an event still unsaved here is lost, as it would be at the end of a request
        var updated = (await new UpdateEmployeeHandler(employees, new NoUnits(), events).Handle(new UpdateEmployeeCommand("hq", "e-010", created.Version, input with { NameAr = "عمر" }), Ct)).Value;
        context.ChangeTracker.Clear(); // an event still unsaved here is lost, as it would be at the end of a request
        var onLeave = (await new ChangeEmployeeStatusHandler(employees, contracts, events).Handle(new ChangeEmployeeStatusCommand("hq", "e-010", updated.Version, "on-leave", null, null), Ct)).Value;
        context.ChangeTracker.Clear(); // an event still unsaved here is lost, as it would be at the end of a request
        var contract = (await new CreateContractHandler(employees, contracts, events)
            .Handle(new CreateContractCommand("hq", "e-010", new ContractInput("permanent", new DateOnly(2027, 1, 1), null, 3, "Editor", null, "B", 6)), Ct)).Value;
        context.ChangeTracker.Clear(); // an event still unsaved here is lost, as it would be at the end of a request
        contract.ShouldNotBeNull();
        (await new ChangeEmployeeStatusHandler(employees, contracts, events).Handle(new ChangeEmployeeStatusCommand("hq", "e-010", onLeave.Version, "left", new DateOnly(2027, 3, 1), "resigned"), Ct)).IsSuccess.ShouldBeTrue();
        context.ChangeTracker.Clear(); // an event still unsaved here is lost, as it would be at the end of a request

        // Leave: submit and approve.
        var draft = (await new CreateLeaveRequestHandler(employees, types, requests, calendar)
            .Handle(new CreateLeaveRequestCommand("hq", "e-001", new LeaveInput("unpaid", new DateOnly(2027, 3, 7), new DateOnly(2027, 3, 8), false, null)), Ct)).Value;
        context.ChangeTracker.Clear(); // an event still unsaved here is lost, as it would be at the end of a request
        var submitted = (await new SubmitLeaveRequestHandler(employees, types, requests, calendar, events, clock)
            .Handle(new SubmitLeaveRequestCommand("hq", "e-001", draft.Sequence, draft.Version), Ct)).Value;
        context.ChangeTracker.Clear(); // an event still unsaved here is lost, as it would be at the end of a request
        (await new ApproveLeaveRequestHandler(employees, types, requests, events, new Access(), clock)
            .Handle(new ApproveLeaveRequestCommand("hq", "e-001", submitted.Sequence, submitted.Version, "ok"), Ct)).IsSuccess.ShouldBeTrue();
        context.ChangeTracker.Clear(); // an event still unsaved here is lost, as it would be at the end of a request

        // Attendance: enter E-001's March, then close it.
        var records = new EfRepository<AttendanceRecord>(context);
        var periods = new EfRepository<AttendancePeriod>(context);
        var unpaid = new UnpaidLeaveCalculator(requests, types, new EfRepository<LeaveSettings>(context), new EfRepository<PublicHoliday>(context));
        (await new SaveAttendanceHandler(employees, records, periods).Handle(new SaveAttendanceCommand("hq", 2027, 3, "e-001", null, new AttendanceInput(21, 1, 20, 4, null)), Ct)).IsSuccess.ShouldBeTrue();
        context.ChangeTracker.Clear(); // an event still unsaved here is lost, as it would be at the end of a request
        (await new CloseAttendanceHandler(periods, records, unpaid, events, new Access(), clock).Handle(new CloseAttendanceCommand("hq", 2027, 3), Ct)).IsSuccess.ShouldBeTrue();
        context.ChangeTracker.Clear(); // an event still unsaved here is lost, as it would be at the end of a request

        context.ChangeTracker.Clear(); // what the handlers saved, and nothing more: no SaveChanges of the test's own
        var written = await context.Set<OutboxMessage>().Select(m => m.Type).ToListAsync(Ct);
        written.Count(t => t == HREvents.EmployeeChanged).ShouldBe(4);   // create, update, on-leave, left
        written.Count(t => t == HREvents.ContractChanged).ShouldBe(2);   // created, then ended by the employee leaving
        written.Count(t => t == HREvents.LeaveChanged).ShouldBe(2);      // submitted, approved
        written.Count(t => t == HREvents.AttendanceClosed).ShouldBe(1);  // E-001 (only one with totals or unpaid leave in March; the approved unpaid leave is on 7-8 March)
    }

    [Fact]
    public async Task AReplaySendsEveryEmployeeOfTheCompanyAgainAndChangesNothing()
    {
        await using var context = database.For("outbox2");
        context.Add(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        foreach (var (company, number) in new[] { ("HQ", "E-001"), ("HQ", "E-002"), ("OTH", "E-001") })
            context.Add(Employee.Create(company, number, new EmployeeDetails("Name " + number, null, null, null, new DateOnly(2020, 1, 1), null, null)));
        await context.SaveChangesAsync(Ct);
        var before = await context.Set<OutboxMessage>().CountAsync(Ct);
        var versions = await context.Set<Employee>().AsNoTracking().OrderBy(e => e.CompanyCode).ThenBy(e => e.Number).Select(e => e.Version).ToListAsync(Ct);

        var events = new IntegrationEvents<HRDbContext>(context, new IntegrationEventContext(), new IntegrationEventsSettings<HRDbContext>(new IntegrationEventsOptions { Source = "erp-hr" }));
        var companies = new CompanyDirectory(new EfRepository<CompanyCopy>(context), new NoCompanies());
        var replay = (await new ReplayEmployeesHandler(new EfRepository<Employee>(context), companies, events).Handle(new ReplayEmployeesCommand("hq"), Ct)).Value;

        replay.Sent.ShouldHaveSingleItem().ShouldBe(new ReplayCount(HREvents.EmployeeChanged, 2));
        context.ChangeTracker.Clear();
        var written = await context.Set<OutboxMessage>().Where(m => m.Type == HREvents.EmployeeChanged).CountAsync(Ct);
        (await context.Set<OutboxMessage>().CountAsync(Ct)).ShouldBe(before + 2);
        written.ShouldBeGreaterThanOrEqualTo(2);
        (await context.Set<Employee>().AsNoTracking().OrderBy(e => e.CompanyCode).ThenBy(e => e.Number).Select(e => e.Version).ToListAsync(Ct)).ShouldBe(versions);
    }
}
