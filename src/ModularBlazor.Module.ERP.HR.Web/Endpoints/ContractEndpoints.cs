using ModularBlazor.Module.ERP.HR.UseCases.Contracts;

namespace ModularBlazor.Module.ERP.HR.Web.Endpoints;

/// <summary>An employee's contracts: type, period, probation, job title, grade, working days. Never pay.</summary>
public static class ContractEndpoints
{
    public sealed record NewContract(ContractInput Input);
    public sealed record ContractEdit(int Version, ContractInput Input);

    /// <param name="On">The last day of the contract.</param>
    public sealed record Termination(int Version, DateOnly On, string? Reason);

    public static void Map(IEndpointRouteBuilder group)
    {
        group.MapGet("/{company}/{employee}", ListAsync).RequirePermission(HRPermissions.ContractsRead).WithName("HR_ListContracts");
        group.MapPost("/{company}/{employee}", CreateAsync).RequirePermission(HRPermissions.ContractsWrite).WithName("HR_CreateContract");
        group.MapPut("/{company}/{employee}/{sequence:int}", UpdateAsync).RequirePermission(HRPermissions.ContractsWrite).WithName("HR_UpdateContract");
        group.MapPost("/{company}/{employee}/{sequence:int}/terminate", TerminateAsync).RequirePermission(HRPermissions.ContractsWrite).WithName("HR_TerminateContract");
    }

    private static async Task<Results<Ok<IReadOnlyList<ContractDto>>, ProblemHttpResult>> ListAsync(string company, string employee, ISender sender, CancellationToken ct) =>
        (await sender.Send(new ListContractsQuery(company, employee), ct)).ToOkResult();

    private static async Task<Results<Created<ContractDto>, ProblemHttpResult>> CreateAsync(string company, string employee, NewContract b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new CreateContractCommand(company, employee, b.Input), ct)).ToCreatedResult(c => $"contracts/{c.CompanyCode}/{c.EmployeeNumber}/{c.Sequence}");

    private static async Task<Results<Ok<ContractDto>, ProblemHttpResult>> UpdateAsync(string company, string employee, int sequence, ContractEdit b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new UpdateContractCommand(company, employee, sequence, b.Version, b.Input), ct)).ToOkResult();

    private static async Task<Results<Ok<ContractDto>, ProblemHttpResult>> TerminateAsync(string company, string employee, int sequence, Termination b, ISender sender, CancellationToken ct) =>
        (await sender.Send(new TerminateContractCommand(company, employee, sequence, b.Version, b.On, b.Reason), ct)).ToOkResult();
}
