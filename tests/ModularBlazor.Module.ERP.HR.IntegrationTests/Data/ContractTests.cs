using Ardalis.Result;
using soft.square.net.WebApi.Contracts.Messaging;
using soft.square.net.WebApi.Data;
using ModularBlazor.Module.ERP.HR.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.HR.Core.ContractAggregate;
using ModularBlazor.Module.ERP.HR.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.HR.Infrastructure.Data;
using ModularBlazor.Module.ERP.HR.UseCases;
using ModularBlazor.Module.ERP.HR.UseCases.Contracts;
using ModularBlazor.Module.ERP.HR.UseCases.Employees;

namespace ModularBlazor.Module.ERP.HR.IntegrationTests.Data;

/// <summary>Contracts in a real database: no overlaps, inside the employment, history kept, and ended when the employee leaves.</summary>
public sealed class ContractTests(PostgreSqlDatabase database) : IClassFixture<PostgreSqlDatabase>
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

    private sealed class Fixture(HRDbContext context)
    {
        public Events Events { get; } = new();
        private readonly EfRepository<Employee> _employees = new(context);
        private readonly EfRepository<Contract> _contracts = new(context);

        public async Task<Result<ContractDto>> CreateAsync(ContractInput input, string employee = "e-001")
        {
            var r = await new CreateContractHandler(_employees, _contracts, Events).Handle(new CreateContractCommand("hq", employee, input), Ct);
            await context.SaveChangesAsync(Ct);
            return r;
        }

        public async Task<Result<ContractDto>> UpdateAsync(int sequence, int version, ContractInput input)
        {
            var r = await new UpdateContractHandler(_employees, _contracts, Events).Handle(new UpdateContractCommand("hq", "e-001", sequence, version, input), Ct);
            await context.SaveChangesAsync(Ct);
            return r;
        }

        public async Task<Result<ContractDto>> TerminateAsync(int sequence, int version, DateOnly on, string? reason = null)
        {
            var r = await new TerminateContractHandler(_contracts, Events).Handle(new TerminateContractCommand("hq", "e-001", sequence, version, on, reason), Ct);
            await context.SaveChangesAsync(Ct);
            return r;
        }

        public Task<Result<IReadOnlyList<ContractDto>>> ListAsync(string employee = "e-001") =>
            new ListContractsHandler(_employees, _contracts).Handle(new ListContractsQuery("hq", employee), Ct).AsTask();

        public async Task<Result<EmployeeDto>> LeaveAsync(DateOnly day)
        {
            var r = await new ChangeEmployeeStatusHandler(_employees, _contracts, Events).Handle(new ChangeEmployeeStatusCommand("hq", "E-001", 0, "left", day, "resigned"), Ct);
            await context.SaveChangesAsync(Ct);
            return r;
        }
    }

    private async Task SeedAsync(string tenant)
    {
        await using var context = database.For(tenant);
        context.Add(CompanyCopy.Create("HQ", "Nile Press", "دار النيل", "EGP", true, 1));
        context.Add(Employee.Create("HQ", "E-001", new EmployeeDetails("Mona Adel", null, null, new DateOnly(1990, 5, 1), new DateOnly(2027, 1, 1), null, null)));
        await context.SaveChangesAsync(Ct);
    }

    private static ContractInput Permanent(DateOnly? start = null, string title = "Editor") =>
        new("permanent", start ?? new DateOnly(2027, 1, 1), null, 3, title, null, "B", 6);

    private static ContractInput FixedTerm(DateOnly start, DateOnly end) => new("fixed-term", start, end, null, "Editor", null, null, 5);

    [Fact]
    public async Task AContractIsNumberedPerEmployeeListedNewestFirstAndAnnounced()
    {
        await SeedAsync("c1");
        await using var context = database.For("c1");
        var f = new Fixture(context);

        var first = await f.CreateAsync(FixedTerm(new DateOnly(2027, 1, 1), new DateOnly(2027, 6, 30)));
        var second = await f.CreateAsync(Permanent(new DateOnly(2027, 7, 1)));
        var list = await f.ListAsync();

        (first.Value.Sequence, second.Value.Sequence).ShouldBe((1, 2));
        first.Value.Type.ShouldBe("fixed-term");
        list.Value.Select(c => c.Sequence).ShouldBe([2, 1]);
        f.Events.Published.Select(e => e.Type).ShouldBe([HREvents.ContractChanged, HREvents.ContractChanged]);
        ((ContractChanged)f.Events.Published[0].Data).EffectiveEnd.ShouldBe(new DateOnly(2027, 6, 30));
    }

    [Fact]
    public async Task ContractsOfOneEmployeeNeverOverlapAndTerminatingMakesRoom()
    {
        await SeedAsync("c2");
        await using var context = database.For("c2");
        var f = new Fixture(context);
        await f.CreateAsync(Permanent());

        var clash = await f.CreateAsync(FixedTerm(new DateOnly(2027, 6, 1), new DateOnly(2027, 12, 31)));
        var ended = await f.TerminateAsync(1, 0, new DateOnly(2027, 5, 31), "renewed");
        var after = await f.CreateAsync(FixedTerm(new DateOnly(2027, 6, 1), new DateOnly(2027, 12, 31)));

        clash.Status.ShouldBe(ResultStatus.Conflict);
        clash.Errors.Single().ShouldContain("Terminate it first");
        (ended.Value.TerminatedOn, ended.Value.EffectiveEnd).ShouldBe((new DateOnly(2027, 5, 31), new DateOnly(2027, 5, 31)));
        after.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task AContractStaysInsideTheEmploymentAndNeedsItsFields()
    {
        await SeedAsync("c3");
        await using var context = database.For("c3");
        var f = new Fixture(context);

        (await f.CreateAsync(Permanent(new DateOnly(2026, 12, 31)))).Status.ShouldBe(ResultStatus.Invalid); // before the hire date
        (await f.CreateAsync(Permanent() with { Type = "lifelong" })).Status.ShouldBe(ResultStatus.Invalid);
        (await f.CreateAsync(Permanent() with { StartDate = null })).Status.ShouldBe(ResultStatus.Invalid);
        (await f.CreateAsync(Permanent() with { WorkingDaysPerWeek = null })).Status.ShouldBe(ResultStatus.Invalid);
        (await f.CreateAsync(Permanent(), "nobody")).Status.ShouldBe(ResultStatus.NotFound);
        (await f.ListAsync("nobody")).Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task AnUpdateChecksTheVersionAndTheOthersButNotItself()
    {
        await SeedAsync("c4");
        await using var context = database.For("c4");
        var f = new Fixture(context);
        await f.CreateAsync(FixedTerm(new DateOnly(2027, 1, 1), new DateOnly(2027, 6, 30)));
        await f.CreateAsync(Permanent(new DateOnly(2027, 7, 1)));

        var longer = await f.UpdateAsync(1, 0, FixedTerm(new DateOnly(2027, 1, 1), new DateOnly(2027, 8, 31)));
        var same = await f.UpdateAsync(1, 0, FixedTerm(new DateOnly(2027, 1, 1), new DateOnly(2027, 6, 30)) with { Grade = "A" });
        var stale = await f.UpdateAsync(1, 0, FixedTerm(new DateOnly(2027, 1, 1), new DateOnly(2027, 6, 30)));

        longer.Status.ShouldBe(ResultStatus.Conflict); // runs into contract 2
        same.Value.Grade.ShouldBe("A");
        stale.Status.ShouldBe(ResultStatus.Conflict);
        (await f.UpdateAsync(9, 0, Permanent())).Status.ShouldBe(ResultStatus.NotFound);
    }

    [Fact]
    public async Task ATerminatedContractIsHistory()
    {
        await SeedAsync("c5");
        await using var context = database.For("c5");
        var f = new Fixture(context);
        await f.CreateAsync(Permanent());
        await f.TerminateAsync(1, 0, new DateOnly(2027, 5, 31));

        await Should.ThrowAsync<DomainException>(async () => await f.UpdateAsync(1, 1, Permanent())); // the API says 409
    }

    [Fact]
    public async Task LeavingEndsTheOpenContractsOnTheLastDayAndRefusesWhenOneStartsLater()
    {
        await SeedAsync("c6");
        await using var context = database.For("c6");
        var f = new Fixture(context);
        await f.CreateAsync(FixedTerm(new DateOnly(2027, 1, 1), new DateOnly(2027, 6, 30)));
        await f.CreateAsync(Permanent(new DateOnly(2027, 7, 1)));

        var tooEarly = await f.LeaveAsync(new DateOnly(2027, 5, 31)); // contract 2 starts after that day
        tooEarly.Status.ShouldBe(ResultStatus.Invalid);

        var left = await f.LeaveAsync(new DateOnly(2027, 9, 30));
        var list = (await f.ListAsync()).Value;

        left.IsSuccess.ShouldBeTrue();
        list.Single(c => c.Sequence == 2).EffectiveEnd.ShouldBe(new DateOnly(2027, 9, 30));
        list.Single(c => c.Sequence == 2).TerminationReason.ShouldBe("The employee left");
        list.Single(c => c.Sequence == 1).TerminatedOn.ShouldBeNull(); // it ended by itself on 30 June
        (await f.CreateAsync(Permanent(new DateOnly(2027, 10, 1)))).Status.ShouldBe(ResultStatus.Invalid); // after they left
    }
}
