using Microsoft.Extensions.Options;
using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.HR.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.HR.Core.ContractAggregate;
using ModularBlazor.Module.ERP.HR.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.HR.UseCases.Companies;
using ModularBlazor.Module.ERP.HR.UseCases.Contracts;

namespace ModularBlazor.Module.ERP.HR.UseCases.Employees;

/// <summary>The status as the API says it: "active", "on-leave" or "left".</summary>
public static class EmployeeStatuses
{
    public const string Active = "active";
    public const string OnLeave = "on-leave";
    public const string Left = "left";

    public static string Name(EmployeeStatus status) => status switch
    {
        EmployeeStatus.OnLeave => OnLeave,
        EmployeeStatus.Left => Left,
        _ => Active
    };

    public static bool TryParse(string? text, out EmployeeStatus status)
    {
        (var ok, status) = text switch
        {
            Active => (true, EmployeeStatus.Active),
            OnLeave => (true, EmployeeStatus.OnLeave),
            Left => (true, EmployeeStatus.Left),
            _ => (false, EmployeeStatus.Active)
        };
        return ok;
    }
}

public sealed record EmployeeDto(
    string CompanyCode, string Number, string NameEn, string NameAr, string? NationalId, DateOnly? BirthDate, DateOnly HireDate,
    string? Email, string? Phone, string Status, DateOnly? LeftOn, string? LeftReason, Guid? DepartmentUnitId, string? DepartmentPath,
    string? PersonUserId, string? ManagerNumber, int Version)
{
    public static EmployeeDto From(Employee e) => new(e.CompanyCode, e.Number, e.NameEn, e.NameAr, e.NationalId, e.BirthDate, e.HireDate,
        e.Email, e.Phone, EmployeeStatuses.Name(e.Status), e.LeftOn, e.LeftReason, e.DepartmentUnitId, e.DepartmentPath,
        e.PersonUserId, e.ManagerNumber, e.Version);
}

public sealed record EmployeePage(IReadOnlyList<EmployeeDto> Items, int Page, int PageSize, int Total);

/// <summary><c>erp-hr.employee-changed.v1</c>: the whole employee, each time one is created or changed. No pay, no national id.</summary>
public sealed record EmployeeChanged(
    string CompanyCode, string Number, string NameEn, string NameAr, string Status, DateOnly HireDate, DateOnly? LeftOn,
    Guid? DepartmentUnitId, string? DepartmentPath, string? ManagerNumber, string? PersonUserId, int Version);

/// <summary>What the employee form holds. The department's path comes from Organization, never from the caller.</summary>
public sealed record EmployeeInput(
    string? NameEn, string? NameAr, string? NationalId, DateOnly? BirthDate, DateOnly? HireDate, string? Email, string? Phone,
    Guid? DepartmentUnitId, string? PersonUserId, string? ManagerNumber);

/// <param name="Status">"active", "on-leave" or "left", or nothing for all.</param>
public sealed record ListEmployeesQuery(string Company, string? Search, string? Status, int Page = 1, int PageSize = 20) : IQuery<Result<EmployeePage>>;

public sealed class ListEmployeesHandler(IReadRepository<Employee> employees, CompanyDirectory companies, IOptions<HROptions> options)
    : IQueryHandler<ListEmployeesQuery, Result<EmployeePage>>
{
    public async ValueTask<Result<EmployeePage>> Handle(ListEmployeesQuery query, CancellationToken ct)
    {
        if (query.Page is < 1 or > 1_000_000 || query.PageSize < 1 || query.PageSize > options.Value.MaxPageSize)
            return Result<EmployeePage>.Invalid(new ValidationError("page", $"The page starts at 1 and holds 1 to {options.Value.MaxPageSize} employees."));
        EmployeeStatus? status = null;
        if (!string.IsNullOrEmpty(query.Status))
        {
            if (!EmployeeStatuses.TryParse(query.Status, out var parsed))
                return Result<EmployeePage>.Invalid(new ValidationError("status", "The status is active, on-leave or left."));
            status = parsed;
        }
        var company = await companies.FindAsync(query.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, EmployeePage>();

        var spec = new EmployeesPageSpec(company.Value.Code, query.Search, status, query.Page, query.PageSize);
        var items = await employees.ListAsync(spec, ct);
        return new EmployeePage([.. items.Select(EmployeeDto.From)], query.Page, query.PageSize, await employees.CountAsync(spec, ct));
    }
}

public sealed record GetEmployeeQuery(string Company, string Number) : IQuery<Result<EmployeeDto>>;

public sealed class GetEmployeeHandler(IReadRepository<Employee> employees) : IQueryHandler<GetEmployeeQuery, Result<EmployeeDto>>
{
    public async ValueTask<Result<EmployeeDto>> Handle(GetEmployeeQuery query, CancellationToken ct) =>
        await employees.FirstOrDefaultAsync(new EmployeeByNumberSpec(query.Company.Trim().ToUpperInvariant(), query.Number.Trim().ToUpperInvariant()), ct) is { } e
            ? EmployeeDto.From(e)
            : Result<EmployeeDto>.NotFound($"There is no employee {query.Number} in {query.Company}.");
}

public sealed record CreateEmployeeCommand(string Company, string Number, EmployeeInput Input) : ICommand<Result<EmployeeDto>>;

public sealed class CreateEmployeeHandler(IRepository<Employee> employees, CompanyDirectory companies, IUnitLookup units, IIntegrationEvents events)
    : ICommandHandler<CreateEmployeeCommand, Result<EmployeeDto>>
{
    public async ValueTask<Result<EmployeeDto>> Handle(CreateEmployeeCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, EmployeeDto>();
        if (!company.Value.IsActive) return Result<EmployeeDto>.Invalid(new ValidationError("company", $"The company {company.Value.Code} is not active."));
        if (command.Input.HireDate is not { } hired) return Result<EmployeeDto>.Invalid(new ValidationError("hireDate", "The hire date is needed."));

        var employee = Employee.Create(company.Value.Code, command.Number, Details(command.Input, hired));
        if (await employees.FirstOrDefaultAsync(new EmployeeByNumberSpec(employee.CompanyCode, employee.Number), ct) is not null)
            return Result<EmployeeDto>.Conflict($"The employee {employee.Number} already exists in {employee.CompanyCode}.");
        if (await EmployeeLinks.ApplyAsync(employee, command.Input, employees, units, ct) is { IsSuccess: false } problem)
            return problem.As<EmployeeDto>();

        EmployeeEvents.Publish(events, employee);
        await employees.AddAsync(employee, ct);
        return EmployeeDto.From(employee);
    }

    internal static EmployeeDetails Details(EmployeeInput i, DateOnly hired) =>
        new(i.NameEn, i.NameAr, i.NationalId, i.BirthDate, hired, i.Email, i.Phone);
}

public sealed record UpdateEmployeeCommand(string Company, string Number, int Version, EmployeeInput Input) : ICommand<Result<EmployeeDto>>;

public sealed class UpdateEmployeeHandler(IRepository<Employee> employees, IUnitLookup units, IIntegrationEvents events)
    : ICommandHandler<UpdateEmployeeCommand, Result<EmployeeDto>>
{
    public async ValueTask<Result<EmployeeDto>> Handle(UpdateEmployeeCommand command, CancellationToken ct)
    {
        var employee = await employees.FirstOrDefaultAsync(
            new EmployeeByNumberSpec(command.Company.Trim().ToUpperInvariant(), command.Number.Trim().ToUpperInvariant()), ct);
        if (employee is null) return Result<EmployeeDto>.NotFound($"There is no employee {command.Number} in {command.Company}.");
        if (employee.Version != command.Version) return Result<EmployeeDto>.Conflict(Stale.Message($"The employee {employee.Number}"));
        if (command.Input.HireDate is not { } hired) return Result<EmployeeDto>.Invalid(new ValidationError("hireDate", "The hire date is needed."));

        if (await EmployeeLinks.ApplyAsync(employee, command.Input, employees, units, ct) is { IsSuccess: false } problem)
            return problem.As<EmployeeDto>();
        employee.Update(CreateEmployeeHandler.Details(command.Input, hired));

        EmployeeEvents.Publish(events, employee);
        await employees.UpdateAsync(employee, ct);
        return EmployeeDto.From(employee);
    }
}

/// <param name="Status">"active", "on-leave" or "left".</param>
/// <param name="LeftOn">The last day worked; needed for "left".</param>
public sealed record ChangeEmployeeStatusCommand(string Company, string Number, int Version, string Status, DateOnly? LeftOn, string? Reason) : ICommand<Result<EmployeeDto>>;

public sealed class ChangeEmployeeStatusHandler(IRepository<Employee> employees, IRepository<Contract> contracts, IIntegrationEvents events)
    : ICommandHandler<ChangeEmployeeStatusCommand, Result<EmployeeDto>>
{
    public async ValueTask<Result<EmployeeDto>> Handle(ChangeEmployeeStatusCommand command, CancellationToken ct)
    {
        if (!EmployeeStatuses.TryParse(command.Status, out var status))
            return Result<EmployeeDto>.Invalid(new ValidationError("status", "The status is active, on-leave or left."));
        var employee = await employees.FirstOrDefaultAsync(
            new EmployeeByNumberSpec(command.Company.Trim().ToUpperInvariant(), command.Number.Trim().ToUpperInvariant()), ct);
        if (employee is null) return Result<EmployeeDto>.NotFound($"There is no employee {command.Number} in {command.Company}.");
        if (employee.Version != command.Version) return Result<EmployeeDto>.Conflict(Stale.Message($"The employee {employee.Number}"));

        // Leaving ends the contracts that run past the last day; one that starts after it has to be dealt with first.
        var toEnd = new List<Contract>();
        if (status == EmployeeStatus.Left && command.LeftOn is { } left)
        {
            var all = await contracts.ListAsync(new ContractsOfEmployeeSpec(employee.CompanyCode, employee.Number), ct);
            if (all.FirstOrDefault(c => !c.IsTerminated && c.StartDate > left) is { } later)
                return Result<EmployeeDto>.Invalid(new ValidationError("leftOn", $"Contract {later.Sequence} starts after that day ({later.StartDate:yyyy-MM-dd}). Change or terminate it first."));
            toEnd = [.. all.Where(c => !c.IsTerminated && (c.EndDate is null || c.EndDate > left))];
        }

        employee.ChangeStatus(status, command.LeftOn, command.Reason);
        foreach (var contract in toEnd)
        {
            contract.Terminate(command.LeftOn!.Value, "The employee left");
            ContractEvents.Publish(events, contract);
            await contracts.UpdateAsync(contract, ct);
        }

        EmployeeEvents.Publish(events, employee);
        await employees.UpdateAsync(employee, ct);
        return EmployeeDto.From(employee);
    }
}

internal static class EmployeeLinks
{
    /// <summary>Department (asked of Organization), user account and manager. Each is asked only when it changes.</summary>
    public static async Task<Result> ApplyAsync(Employee employee, EmployeeInput input, IRepository<Employee> employees, IUnitLookup units, CancellationToken ct)
    {
        if (input.DepartmentUnitId != employee.DepartmentUnitId)
        {
            if (input.DepartmentUnitId is not { } unitId) employee.SetDepartment(null, null);
            else
                try
                {
                    if (await units.FindAsync(unitId, ct) is not { } unit)
                        return Result.Invalid(new ValidationError("departmentUnitId", "There is no such unit in your organization."));
                    employee.SetDepartment(unit.Id, unit.Path);
                }
                catch (UnitLookupUnavailableException)
                {
                    return Result.Unavailable("Organization cannot be reached, so the department cannot be checked. Try again later.");
                }
        }

        var user = string.IsNullOrWhiteSpace(input.PersonUserId) ? null : input.PersonUserId.Trim();
        if (user != employee.PersonUserId)
        {
            if (user is not null && await employees.FirstOrDefaultAsync(new EmployeeByPersonSpec(employee.CompanyCode, user), ct) is { } other && other.Number != employee.Number)
                return Result.Conflict($"That account already belongs to employee {other.Number}.");
            employee.SetPerson(user);
        }

        var managerNumber = string.IsNullOrWhiteSpace(input.ManagerNumber) ? null : input.ManagerNumber.Trim().ToUpperInvariant();
        if (managerNumber != employee.ManagerNumber)
        {
            if (managerNumber is not null)
            {
                if (managerNumber == employee.Number)
                    return Result.Invalid(new ValidationError("managerNumber", "An employee cannot be their own manager."));
                var manager = await employees.FirstOrDefaultAsync(new EmployeeByNumberSpec(employee.CompanyCode, managerNumber), ct);
                if (manager is null || manager.Status == EmployeeStatus.Left)
                    return Result.Invalid(new ValidationError("managerNumber", $"There is no employee {managerNumber} at work in {employee.CompanyCode}."));
                if (await ReportsToAsync(manager, employee.Number, employees, ct))
                    return Result.Invalid(new ValidationError("managerNumber", $"{managerNumber} already reports to {employee.Number}, directly or through others."));
            }
            employee.SetManager(managerNumber);
        }
        return Result.Success();
    }

    /// <summary>Whether <paramref name="start"/> has <paramref name="number"/> somewhere above them. Bounded, in case the data already loops.</summary>
    private static async Task<bool> ReportsToAsync(Employee start, string number, IRepository<Employee> employees, CancellationToken ct)
    {
        var current = start;
        for (var step = 0; step < 200 && current.ManagerNumber is { } above; step++)
        {
            if (above == number) return true;
            if (await employees.FirstOrDefaultAsync(new EmployeeByNumberSpec(current.CompanyCode, above), ct) is not { } next) return false;
            current = next;
        }
        return false;
    }
}

internal static class EmployeeEvents
{
    public static void Publish(IIntegrationEvents events, Employee e) => events.Publish(
        HREvents.EmployeeChanged,
        new EmployeeChanged(e.CompanyCode, e.Number, e.NameEn, e.NameAr, EmployeeStatuses.Name(e.Status), e.HireDate, e.LeftOn,
            e.DepartmentUnitId, e.DepartmentPath, e.ManagerNumber, e.PersonUserId, e.Version),
        $"employee:{e.CompanyCode}:{e.Number}");
}

/// <summary>This module's copy of what it reads from Organization's <c>org.unit-moved.v1</c>.</summary>
public sealed record UnitMoved(Guid UnitId, string OldPath, string NewPath);

/// <summary>
/// Keeps the departments' paths in step with Organization's tree. The platform saves the changes with the inbox row, so
/// it never saves. Subscribers of the employee events hear of the new path at the employee's next change.
/// </summary>
public sealed class UnitMovedHandler(IRepository<Employee> employees) : IIntegrationEventHandler
{
    public async Task HandleAsync(IntegrationEnvelope envelope, CancellationToken ct)
    {
        var moved = envelope.DataAs<UnitMoved>();
        if (string.IsNullOrEmpty(moved.OldPath) || string.IsNullOrEmpty(moved.NewPath)) return;
        foreach (var employee in await employees.ListAsync(new EmployeesBelowPathSpec(moved.OldPath), ct))
            employee.RebaseDepartment(moved.OldPath, moved.NewPath);
    }
}
