using ModularBlazor.Module.ERP.HR.Core.ContractAggregate;
using ModularBlazor.Module.ERP.HR.Core.EmployeeAggregate;
using soft.square.net.WebApi.Contracts.Messaging;

namespace ModularBlazor.Module.ERP.HR.UseCases.Contracts;

/// <summary>The type as the API says it: "permanent", "fixed-term", "part-time", "seasonal" or "internship".</summary>
public static class ContractTypes
{
    public static string Name(ContractType type) => type switch
    {
        ContractType.FixedTerm => "fixed-term",
        ContractType.PartTime => "part-time",
        ContractType.Seasonal => "seasonal",
        ContractType.Internship => "internship",
        _ => "permanent"
    };

    public static bool TryParse(string? text, out ContractType type)
    {
        (var ok, type) = text switch
        {
            "permanent" => (true, ContractType.Permanent),
            "fixed-term" => (true, ContractType.FixedTerm),
            "part-time" => (true, ContractType.PartTime),
            "seasonal" => (true, ContractType.Seasonal),
            "internship" => (true, ContractType.Internship),
            _ => (false, ContractType.Permanent)
        };
        return ok;
    }
}

public sealed record ContractDto(
    string CompanyCode, string EmployeeNumber, int Sequence, string Type, DateOnly StartDate, DateOnly? EndDate, int? ProbationMonths, DateOnly? ProbationEndsOn,
    string JobTitleEn, string JobTitleAr, string? Grade, int WorkingDaysPerWeek, DateOnly? TerminatedOn, string? TerminationReason, DateOnly? EffectiveEnd, int Version)
{
    public static ContractDto From(Contract c) => new(c.CompanyCode, c.EmployeeNumber, c.Sequence, ContractTypes.Name(c.Type), c.StartDate, c.EndDate, c.ProbationMonths,
        c.ProbationEndsOn, c.JobTitleEn, c.JobTitleAr, c.Grade, c.WorkingDaysPerWeek, c.TerminatedOn, c.TerminationReason, c.EffectiveEnd, c.Version);
}

/// <summary><c>erp-hr.contract-changed.v1</c>: the whole contract, each time one is created, changed or terminated. No pay.</summary>
public sealed record ContractChanged(
    string CompanyCode, string EmployeeNumber, int Sequence, string Type, DateOnly StartDate, DateOnly? EndDate, DateOnly? EffectiveEnd, DateOnly? ProbationEndsOn,
    string JobTitleEn, string JobTitleAr, string? Grade, int WorkingDaysPerWeek, bool IsTerminated, int Version);

public sealed record ContractInput(
    string? Type, DateOnly? StartDate, DateOnly? EndDate, int? ProbationMonths, string? JobTitleEn, string? JobTitleAr, string? Grade, int? WorkingDaysPerWeek);

public sealed record ListContractsQuery(string Company, string Employee) : IQuery<Result<IReadOnlyList<ContractDto>>>;

public sealed class ListContractsHandler(IReadRepository<Employee> employees, IReadRepository<Contract> contracts)
    : IQueryHandler<ListContractsQuery, Result<IReadOnlyList<ContractDto>>>
{
    public async ValueTask<Result<IReadOnlyList<ContractDto>>> Handle(ListContractsQuery query, CancellationToken ct)
    {
        var (company, number) = ContractKeys.Of(query.Company, query.Employee);
        if (await employees.FirstOrDefaultAsync(new EmployeeByNumberSpec(company, number), ct) is null)
            return Result<IReadOnlyList<ContractDto>>.NotFound($"There is no employee {query.Employee} in {query.Company}.");
        var list = await contracts.ListAsync(new ContractsOfEmployeeSpec(company, number), ct);
        return Result<IReadOnlyList<ContractDto>>.Success([.. list.Select(ContractDto.From)]);
    }
}

public sealed record CreateContractCommand(string Company, string Employee, ContractInput Input) : ICommand<Result<ContractDto>>;

public sealed class CreateContractHandler(IReadRepository<Employee> employees, IRepository<Contract> contracts, IIntegrationEvents events)
    : ICommandHandler<CreateContractCommand, Result<ContractDto>>
{
    public async ValueTask<Result<ContractDto>> Handle(CreateContractCommand command, CancellationToken ct)
    {
        var (company, number) = ContractKeys.Of(command.Company, command.Employee);
        var employee = await employees.FirstOrDefaultAsync(new EmployeeByNumberSpec(company, number), ct);
        if (employee is null) return Result<ContractDto>.NotFound($"There is no employee {command.Employee} in {command.Company}.");
        var parsed = ContractKeys.Details(command.Input);
        if (!parsed.IsSuccess) return parsed.As<ContractDetails, ContractDto>();
        var details = parsed.Value;

        var existing = await contracts.ListAsync(new ContractsOfEmployeeSpec(company, number), ct);
        if (ContractKeys.WithinEmployment(employee, details.StartDate, details.EndDate) is { } outside) return Result<ContractDto>.Invalid(outside);
        if (existing.FirstOrDefault(c => c.OverlapsWith(details.StartDate, details.EndDate)) is { } clash)
            return Result<ContractDto>.Conflict(ContractKeys.Overlap(clash));

        var contract = Contract.Create(company, number, existing.Count == 0 ? 1 : existing.Max(c => c.Sequence) + 1, details);
        ContractEvents.Publish(events, contract);
        await contracts.AddAsync(contract, ct);
        return ContractDto.From(contract);
    }
}

public sealed record UpdateContractCommand(string Company, string Employee, int Sequence, int Version, ContractInput Input) : ICommand<Result<ContractDto>>;

public sealed class UpdateContractHandler(IReadRepository<Employee> employees, IRepository<Contract> contracts, IIntegrationEvents events)
    : ICommandHandler<UpdateContractCommand, Result<ContractDto>>
{
    public async ValueTask<Result<ContractDto>> Handle(UpdateContractCommand command, CancellationToken ct)
    {
        var (company, number) = ContractKeys.Of(command.Company, command.Employee);
        var contract = await contracts.FirstOrDefaultAsync(new ContractBySequenceSpec(company, number, command.Sequence), ct);
        if (contract is null) return Result<ContractDto>.NotFound($"There is no contract {command.Sequence} of employee {command.Employee}.");
        if (contract.Version != command.Version) return Result<ContractDto>.Conflict(Stale.Message($"The contract {command.Sequence}"));
        var parsed = ContractKeys.Details(command.Input);
        if (!parsed.IsSuccess) return parsed.As<ContractDetails, ContractDto>();
        var details = parsed.Value;

        var employee = await employees.FirstOrDefaultAsync(new EmployeeByNumberSpec(company, number), ct);
        if (employee is not null && ContractKeys.WithinEmployment(employee, details.StartDate, details.EndDate) is { } outside) return Result<ContractDto>.Invalid(outside);
        var others = (await contracts.ListAsync(new ContractsOfEmployeeSpec(company, number), ct)).Where(c => c.Sequence != contract.Sequence);
        if (others.FirstOrDefault(c => c.OverlapsWith(details.StartDate, details.EndDate)) is { } clash)
            return Result<ContractDto>.Conflict(ContractKeys.Overlap(clash));

        contract.Update(details);
        ContractEvents.Publish(events, contract);
        await contracts.UpdateAsync(contract, ct);
        return ContractDto.From(contract);
    }
}

/// <param name="On">The last day of the contract.</param>
public sealed record TerminateContractCommand(string Company, string Employee, int Sequence, int Version, DateOnly On, string? Reason) : ICommand<Result<ContractDto>>;

public sealed class TerminateContractHandler(IRepository<Contract> contracts, IIntegrationEvents events)
    : ICommandHandler<TerminateContractCommand, Result<ContractDto>>
{
    public async ValueTask<Result<ContractDto>> Handle(TerminateContractCommand command, CancellationToken ct)
    {
        var (company, number) = ContractKeys.Of(command.Company, command.Employee);
        var contract = await contracts.FirstOrDefaultAsync(new ContractBySequenceSpec(company, number, command.Sequence), ct);
        if (contract is null) return Result<ContractDto>.NotFound($"There is no contract {command.Sequence} of employee {command.Employee}.");
        if (contract.Version != command.Version) return Result<ContractDto>.Conflict(Stale.Message($"The contract {command.Sequence}"));

        contract.Terminate(command.On, command.Reason);
        ContractEvents.Publish(events, contract);
        await contracts.UpdateAsync(contract, ct);
        return ContractDto.From(contract);
    }
}

internal static class ContractKeys
{
    public static (string Company, string Employee) Of(string company, string employee) =>
        (company.Trim().ToUpperInvariant(), employee.Trim().ToUpperInvariant());

    public static Result<ContractDetails> Details(ContractInput i)
    {
        if (!ContractTypes.TryParse(i.Type, out var type))
            return Result<ContractDetails>.Invalid(new ValidationError("type", "The type is permanent, fixed-term, part-time, seasonal or internship."));
        if (i.StartDate is not { } start) return Result<ContractDetails>.Invalid(new ValidationError("startDate", "The start date is needed."));
        if (i.WorkingDaysPerWeek is not { } days) return Result<ContractDetails>.Invalid(new ValidationError("workingDaysPerWeek", "Say how many days a week the employee works."));
        return new ContractDetails(type, start, i.EndDate, i.ProbationMonths, i.JobTitleEn, i.JobTitleAr, i.Grade, days);
    }

    /// <summary>A contract lies within the employment: it does not start before the hire date, nor after the day the employee left.</summary>
    public static ValidationError? WithinEmployment(Employee employee, DateOnly start, DateOnly? end)
    {
        if (start < employee.HireDate)
            return new ValidationError("startDate", $"The contract cannot start before the hire date, {employee.HireDate:yyyy-MM-dd}.");
        if (employee.LeftOn is { } left && (start > left || end is null || end > left))
            return new ValidationError("endDate", $"The employee left on {left:yyyy-MM-dd}: the contract must end on or before that day.");
        return null;
    }

    public static string Overlap(Contract other) =>
        $"Contract {other.Sequence} of this employee covers those days ({other.StartDate:yyyy-MM-dd} to {(other.EffectiveEnd is { } e ? e.ToString("yyyy-MM-dd") : "open")}). Terminate it first.";
}

internal static class ContractEvents
{
    public static void Publish(IIntegrationEvents events, Contract c) => events.Publish(
        HREvents.ContractChanged,
        new ContractChanged(c.CompanyCode, c.EmployeeNumber, c.Sequence, ContractTypes.Name(c.Type), c.StartDate, c.EndDate, c.EffectiveEnd, c.ProbationEndsOn,
            c.JobTitleEn, c.JobTitleAr, c.Grade, c.WorkingDaysPerWeek, c.IsTerminated, c.Version),
        $"contract:{c.CompanyCode}:{c.EmployeeNumber}:{c.Sequence}");
}
