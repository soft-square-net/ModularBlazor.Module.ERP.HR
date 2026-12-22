namespace ModularBlazor.Module.ERP.HR.UseCases;

/// <summary>
/// The module's integration events. Each carries the whole record. Never change a published version's data: add a
/// <c>v2</c> next to it.
/// </summary>
public static class HREvents
{
    /// <summary>MasterData's companies, to keep this module's copies.</summary>
    public const string CompanyChanged = "erp-masterdata.company-changed.v1";

    /// <summary>Organization moved a unit (and everything below it): the departments' paths follow.</summary>
    public const string UnitMoved = "org.unit-moved.v1";

    /// <summary>Published whenever an employee is created or changed (see <see cref="Employees.EmployeeChanged"/>). Payroll keeps its copy from it.</summary>
    public const string EmployeeChanged = "erp-hr.employee-changed.v1";

    /// <summary>Published whenever a contract is created, changed or terminated (see <see cref="Contracts.ContractChanged"/>).</summary>
    public const string ContractChanged = "erp-hr.contract-changed.v1";

    /// <summary>Published when a leave request is submitted, approved, rejected or cancelled (see <see cref="Leave.LeaveChanged"/>). Attendance and Payroll read it.</summary>
    public const string LeaveChanged = "erp-hr.leave-changed.v1";

    /// <summary>Published for each employee when a company's attendance month is closed (see <see cref="Attendance.AttendanceClosed"/>). Payroll reads it.</summary>
    public const string AttendanceClosed = "erp-hr.attendance-closed.v1";

    /// <summary>The patterns this module handles (the manifest's <c>Subscriptions</c>).</summary>
    public static IReadOnlyList<string> Subscriptions { get; } = [CompanyChanged, UnitMoved];
}
