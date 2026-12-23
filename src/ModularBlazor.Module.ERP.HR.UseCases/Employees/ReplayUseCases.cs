using soft.square.net.WebApi.Contracts.Messaging;
using ModularBlazor.Module.ERP.HR.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.HR.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.HR.UseCases.Companies;

namespace ModularBlazor.Module.ERP.HR.UseCases.Employees;

public sealed record ReplayCount(string Event, int Count);

public sealed record ReplayDto(string Company, IReadOnlyList<ReplayCount> Sent);

/// <summary>
/// Sends <c>erp-hr.employee-changed.v1</c> again for every employee of the company, as the employee is now, for a module that joined after the employees were made (Expenses) or that
/// missed an event. The platform keeps sent events for seven days only, so the event is built from the stored employee by the code every change uses, with the employee's version; a
/// module that already holds that version ignores it. Nothing in HR changes.
/// </summary>
public sealed record ReplayEmployeesCommand(string Company) : ICommand<Result<ReplayDto>>;

public sealed class ReplayEmployeesHandler(IRepository<Employee> employees, CompanyDirectory companies, IIntegrationEvents events)
    : ICommandHandler<ReplayEmployeesCommand, Result<ReplayDto>>
{
    internal const int PageSize = 100;

    public async ValueTask<Result<ReplayDto>> Handle(ReplayEmployeesCommand command, CancellationToken ct)
    {
        var company = await companies.FindAsync(command.Company, ct);
        if (!company.IsSuccess) return company.As<CompanyCopy, ReplayDto>();
        var sent = 0;
        for (var skip = 0; ; skip += PageSize)
        {
            var batch = await employees.ListAsync(new EmployeesOfCompanyPageSpec(company.Value.Code, skip, PageSize), ct);
            foreach (var employee in batch)
            {
                EmployeeEvents.Publish(events, employee);
                sent++;
            }
            await employees.SaveChangesAsync(ct); // publishing writes outbox rows into the context; no employee changed
            if (batch.Count < PageSize) break;
        }
        return new ReplayDto(company.Value.Code, [new ReplayCount(HREvents.EmployeeChanged, sent)]);
    }
}
