namespace ModularBlazor.Module.ERP.HR.UseCases;

public static class HRPermissions
{
    public const string EmployeesRead = "erp-hr.employees.read";
    public const string EmployeesWrite = "erp-hr.employees.write";
    public const string ContractsRead = "erp-hr.contracts.read";
    public const string ContractsWrite = "erp-hr.contracts.write";

    public static IReadOnlyList<PermissionDefinition> All { get; } =
    [
        new(EmployeesRead, "View the employees of a company"),
        new(EmployeesWrite, "Add employees, change their details, department and manager, and record that they left") { BlockedWhileActing = true },
        new(ContractsRead, "View employees' contracts: type, period, job title, grade and working days (never pay)"),
        new(ContractsWrite, "Add, change and terminate employees' contracts") { BlockedWhileActing = true }
    ];
}
