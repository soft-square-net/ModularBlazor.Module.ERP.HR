using Ardalis.Result;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.HR.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.HR.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.HR.Infrastructure.Data;
using ModularBlazor.Module.ERP.HR.UseCases;
using ModularBlazor.Module.ERP.HR.UseCases.Companies;
using ModularBlazor.Module.ERP.HR.UseCases.Employees;
using Microsoft.Extensions.Options;

namespace ModularBlazor.Module.ERP.HR.IntegrationTests.Data;

/// <summary>Employees in a real database: numbers, departments, managers, accounts, status and the paths that follow Organization.</summary>
public sealed class EmployeeTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class Events : IIntegrationEvents
    {
        public List<(string Type, object Data)> Published { get; } = [];

        public IntegrationEnvelope Publish(string type, object data, string subject, string? unitPath = null, string? orgId = null)
        {
            Published.Add((type, data));
            return null!;
        }
    }

    private sealed class NoCompanies : ICompanyLookup
    {
        public Task<CompanyInfo?> FindAsync(string code, CancellationToken ct) => Task.FromResult<CompanyInfo?>(null);
    }

    /// <summary>Organization, answering from a list; counts the questions, or is down.</summary>
    private sealed class Units(params (Guid Id, string Path)[] known) : IUnitLookup
    {
        public int Asked { get; private set; }
        public bool Down { get; set; }

        public Task<UnitInfo?> FindAsync(Guid unitId, CancellationToken ct)
        {
            Asked++;
            if (Down) throw new UnitLookupUnavailableException("down");
            return Task.FromResult(known.Where(u => u.Id == unitId).Select(u => new UnitInfo(u.Id, u.Path)).FirstOrDefault());
        }
    }

    private sealed class Fixture(HRDbContext context, IUnitLookup units)
    {
        public Events Events { get; } = new();
        public EfRepository<Employee> Employees { get; } = new(context);
        private CompanyDirectory Companies => new(new EfRepository<CompanyCopy>(context), new NoCompanies());

        public CreateEmployeeHandler Create => new(Employees, Companies, units, Events);
        public UpdateEmployeeHandler Update => new(Employees, units, Events);
        public ChangeEmployeeStatusHandler Status => new(Employees, new EfRepository<ModularBlazor.Module.ERP.HR.Core.ContractAggregate.Contract>(context), Events);
        public ListEmployeesHandler List => new(Employees, Companies, Options.Create(new HROptions()));
        public GetEmployeeHandler Get => new(Employees);

        public async Task<Result<EmployeeDto>> AddAsync(string number, EmployeeInput input, string company = "hq")
        {
            var result = await Create.Handle(new CreateEmployeeCommand(company, number, input), Ct);
            await context.SaveChangesAsync(Ct);
            return result;
        }

        public async Task<Result<EmployeeDto>> ChangeAsync(string number, int version, EmployeeInput input)
        {
            var result = await Update.Handle(new UpdateEmployeeCommand("hq", number, version, input), Ct);
            await context.SaveChangesAsync(Ct);
            return result;
        }
    }

    private async Task SeedAsync(string tenant, bool active = true)
    {
        await using var context = database.For(tenant);
        context.Add(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", active, 1));
        context.Add(CompanyCopy.Create("OLD", "Old Press", "المطبعة القديمة", "EGP", false, 1));
        await context.SaveChangesAsync(Ct);
    }

    private static EmployeeInput Input(string name = "Mona Adel", string? manager = null, string? user = null, Guid? unit = null, DateOnly? hired = null) =>
        new(name, null, null, new DateOnly(1990, 5, 1), hired ?? new DateOnly(2027, 1, 1), null, null, unit, user, manager);

    [Fact]
    public async Task AnEmployeeIsSavedReadBackAndAnnounced()
    {
        await SeedAsync("h1");
        await using (var context = database.For("h1"))
        {
            var f = new Fixture(context, new Units());
            var created = await f.AddAsync("e-001", Input());

            created.IsSuccess.ShouldBeTrue();
            (created.Value.CompanyCode, created.Value.Number, created.Value.Status, created.Value.Version).ShouldBe(("HQ", "E-001", "active", 0));
            var announced = f.Events.Published.ShouldHaveSingleItem();
            announced.Type.ShouldBe(HREvents.EmployeeChanged);
            ((EmployeeChanged)announced.Data).Number.ShouldBe("E-001");
        }
        await using (var context = database.For("h1"))
        {
            var read = await new Fixture(context, new Units()).Get.Handle(new GetEmployeeQuery("hq", "e-001"), Ct);
            read.Value.NameAr.ShouldBe("Mona Adel");
        }
    }

    [Fact]
    public async Task ANumberIsUsedOnceAndTheCompanyMustExistAndBeActive()
    {
        await SeedAsync("h2");
        await using var context = database.For("h2");
        var f = new Fixture(context, new Units());
        (await f.AddAsync("E-001", Input())).IsSuccess.ShouldBeTrue();

        (await f.AddAsync("e-001", Input("Other"))).Status.ShouldBe(ResultStatus.Conflict);
        (await f.AddAsync("E-002", Input(), "NOPE")).Status.ShouldBe(ResultStatus.NotFound);
        (await f.AddAsync("E-003", Input(), "OLD")).Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public async Task ADepartmentIsAskedOfOrganizationOnceAndItsPathIsKept()
    {
        await SeedAsync("h3");
        var ops = Guid.NewGuid();
        var units = new Units((ops, "/org/ops"));
        await using var context = database.For("h3");
        var f = new Fixture(context, units);

        var created = await f.AddAsync("E-001", Input(unit: ops));
        var again = await f.ChangeAsync("E-001", 0, Input("Mona A. Adel", unit: ops));

        created.Value.DepartmentPath.ShouldBe("/org/ops");
        again.IsSuccess.ShouldBeTrue();
        units.Asked.ShouldBe(1); // unchanged: not asked again
    }

    [Fact]
    public async Task AnUnknownDepartmentIsRefusedAndOrganizationBeingDownIsUnavailable()
    {
        await SeedAsync("h4");
        var units = new Units();
        await using var context = database.For("h4");
        var f = new Fixture(context, units);

        (await f.AddAsync("E-001", Input(unit: Guid.NewGuid()))).Status.ShouldBe(ResultStatus.Invalid);
        units.Down = true;
        (await f.AddAsync("E-002", Input(unit: Guid.NewGuid()))).Status.ShouldBe(ResultStatus.Unavailable);
    }

    [Fact]
    public async Task AManagerMustBeAnEmployeeAtWorkAndNobodyReportsToThemselvesInACircle()
    {
        await SeedAsync("h5");
        await using var context = database.For("h5");
        var f = new Fixture(context, new Units());
        await f.AddAsync("A", Input("Ann"));
        await f.AddAsync("B", Input("Bob", manager: "a"));
        await f.AddAsync("C", Input("Cy", manager: "b"));

        (await f.AddAsync("D", Input("Dee", manager: "nobody"))).Status.ShouldBe(ResultStatus.Invalid);
        (await f.ChangeAsync("A", 0, Input("Ann", manager: "a"))).Status.ShouldBe(ResultStatus.Invalid); // themselves
        (await f.ChangeAsync("A", 0, Input("Ann", manager: "c"))).Status.ShouldBe(ResultStatus.Invalid); // A > B > C > A
        (await f.ChangeAsync("C", 0, Input("Cy", manager: "a"))).IsSuccess.ShouldBeTrue();

        var left = await f.Status.Handle(new ChangeEmployeeStatusCommand("hq", "A", 0, "left", new DateOnly(2027, 6, 1), "resigned"), Ct);
        await context.SaveChangesAsync(Ct);
        left.IsSuccess.ShouldBeTrue();
        (await f.AddAsync("E", Input("Eve", manager: "a"))).Status.ShouldBe(ResultStatus.Invalid); // has left
    }

    [Fact]
    public async Task OneAccountBelongsToOneEmployeeOfACompany()
    {
        await SeedAsync("h6");
        await using var context = database.For("h6");
        var f = new Fixture(context, new Units());
        (await f.AddAsync("A", Input("Ann", user: "user-1"))).IsSuccess.ShouldBeTrue();

        (await f.AddAsync("B", Input("Bob", user: "user-1"))).Status.ShouldBe(ResultStatus.Conflict);
        (await f.ChangeAsync("A", 0, Input("Ann", user: "user-1"))).IsSuccess.ShouldBeTrue(); // their own account again
    }

    [Fact]
    public async Task AStaleVersionIsRefusedAndTheStatusChangeIsAnnounced()
    {
        await SeedAsync("h7");
        await using var context = database.For("h7");
        var f = new Fixture(context, new Units());
        await f.AddAsync("A", Input("Ann"));
        await f.ChangeAsync("A", 0, Input("Ann B."));

        (await f.ChangeAsync("A", 0, Input("Ann C."))).Status.ShouldBe(ResultStatus.Conflict);
        var leave = await f.Status.Handle(new ChangeEmployeeStatusCommand("hq", "A", 1, "on-leave", null, null), Ct);
        await context.SaveChangesAsync(Ct);

        leave.Value.Status.ShouldBe("on-leave");
        ((EmployeeChanged)f.Events.Published.Last().Data).Status.ShouldBe("on-leave");
        (await f.Status.Handle(new ChangeEmployeeStatusCommand("hq", "A", 2, "sleeping", null, null), Ct)).Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public async Task TheListPagesSearchesAndFiltersByStatus()
    {
        await SeedAsync("h8");
        await using var context = database.For("h8");
        var f = new Fixture(context, new Units());
        foreach (var (n, name) in new[] { ("E-1", "Ann"), ("E-2", "Bob"), ("E-3", "Annie") }) await f.AddAsync(n, Input(name));
        await f.Status.Handle(new ChangeEmployeeStatusCommand("hq", "E-2", 0, "left", new DateOnly(2027, 5, 1), null), Ct);
        await context.SaveChangesAsync(Ct);

        var page = await f.List.Handle(new ListEmployeesQuery("hq", null, null, 1, 2), Ct);
        var ann = await f.List.Handle(new ListEmployeesQuery("hq", "ann", null), Ct);
        var left = await f.List.Handle(new ListEmployeesQuery("hq", null, "left"), Ct);

        (page.Value.Items.Count, page.Value.Total).ShouldBe((2, 3));
        ann.Value.Items.Select(e => e.Number).ShouldBe(["E-1", "E-3"]);
        left.Value.Items.Select(e => e.Number).ShouldBe(["E-2"]);
        (await f.List.Handle(new ListEmployeesQuery("hq", null, "x"), Ct)).Status.ShouldBe(ResultStatus.Invalid);
        (await f.List.Handle(new ListEmployeesQuery("hq", null, null, 1, 500), Ct)).Status.ShouldBe(ResultStatus.Invalid);
    }

    [Fact]
    public async Task AMovedUnitMovesTheDepartmentsBelowIt()
    {
        await SeedAsync("h9");
        var cairo = Guid.NewGuid();
        await using (var context = database.For("h9"))
        {
            var f = new Fixture(context, new Units((cairo, "/org/ops/cairo")));
            await f.AddAsync("A", Input("Ann", unit: cairo));
            await f.AddAsync("B", Input("Bob"));

            var moved = new UnitMoved(Guid.NewGuid(), "/org/ops", "/org/sales");
            var envelope = new IntegrationEnvelope(Guid.NewGuid(), "org.unit-moved.v1", "h9", "unit", DateTimeOffset.UnixEpoch, "test", "org",
                System.Text.Json.JsonSerializer.SerializeToElement(moved, IntegrationEnvelope.JsonOptions));
            await new UnitMovedHandler(f.Employees).HandleAsync(envelope, Ct);
            await context.SaveChangesAsync(Ct);
        }
        await using (var context = database.For("h9"))
        {
            var f = new Fixture(context, new Units());
            (await f.Get.Handle(new GetEmployeeQuery("hq", "A"), Ct)).Value.DepartmentPath.ShouldBe("/org/sales/cairo");
            (await f.Get.Handle(new GetEmployeeQuery("hq", "B"), Ct)).Value.DepartmentPath.ShouldBeNull();
        }
    }

    [Fact]
    public async Task EachTenantSeesOnlyItsOwnEmployees()
    {
        await SeedAsync("h10");
        await SeedAsync("h11");
        await using (var context = database.For("h10")) await new Fixture(context, new Units()).AddAsync("A", Input("Ann"));

        await using var other = database.For("h11");
        (await new Fixture(other, new Units()).Get.Handle(new GetEmployeeQuery("hq", "A"), Ct)).Status.ShouldBe(ResultStatus.NotFound);
    }
}
