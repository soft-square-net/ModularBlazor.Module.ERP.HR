namespace ModularBlazor.Module.ERP.HR.UseCases;

public static class HRPermissions
{
    public const string EmployeesRead = "erp-hr.employees.read";
    public const string EmployeesWrite = "erp-hr.employees.write";
    public const string ContractsRead = "erp-hr.contracts.read";
    public const string ContractsWrite = "erp-hr.contracts.write";
    public const string LeaveRead = "erp-hr.leave.read";
    public const string LeaveRequest = "erp-hr.leave.request";
    public const string LeaveApprove = "erp-hr.leave.approve";
    public const string LeaveManage = "erp-hr.leave.manage";

    public static IReadOnlyList<PermissionDefinition> All { get; } =
    [
        new(EmployeesRead, "View the employees of a company"),
        new(EmployeesWrite, "Add employees, change their details, department and manager, and record that they left") { BlockedWhileActing = true },
        new(ContractsRead, "View employees' contracts: type, period, job title, grade and working days (never pay)"),
        new(ContractsWrite, "Add, change and terminate employees' contracts") { BlockedWhileActing = true },
        new(LeaveRead, "View leave requests, balances and the leave calendar"),
        new(LeaveRequest, "Make, change, submit and cancel leave requests") { BlockedWhileActing = true },
        new(LeaveApprove, "Approve or reject submitted leave requests") { BlockedWhileActing = true },
        new(LeaveManage, "Set up leave types and their entitlement, public holidays and the weekly days off") { BlockedWhileActing = true }
    ];
}
