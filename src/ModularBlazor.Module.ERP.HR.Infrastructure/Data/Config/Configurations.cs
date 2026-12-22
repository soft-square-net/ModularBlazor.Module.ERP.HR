using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ModularBlazor.Module.ERP.HR.Core;
using ModularBlazor.Module.ERP.HR.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.HR.Core.ContractAggregate;
using ModularBlazor.Module.ERP.HR.Core.AttendanceAggregate;
using ModularBlazor.Module.ERP.HR.Core.EmployeeAggregate;
using ModularBlazor.Module.ERP.HR.Core.LeaveAggregate;

namespace ModularBlazor.Module.ERP.HR.Infrastructure.Data.Config;

public sealed class CompanyCopyConfiguration : IEntityTypeConfiguration<CompanyCopy>
{
    public void Configure(EntityTypeBuilder<CompanyCopy> company)
    {
        company.ToTable("companies");
        company.Property(c => c.Code).HasMaxLength(Rules.CompanyCodeMaxLength);
        company.Property(c => c.NameEn).HasMaxLength(Rules.NameMaxLength);
        company.Property(c => c.NameAr).HasMaxLength(Rules.NameMaxLength);
        company.Property(c => c.BaseCurrency).HasMaxLength(3);
        company.HasIndex(c => new { c.TenantId, c.Code }).IsUnique();
    }
}

public sealed class ContractConfiguration : IEntityTypeConfiguration<Contract>
{
    public void Configure(EntityTypeBuilder<Contract> contract)
    {
        contract.ToTable("contracts");
        contract.Property(c => c.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        contract.Property(c => c.EmployeeNumber).HasMaxLength(Employee.NumberMaxLength);
        contract.Property(c => c.Type).HasConversion<string>().HasMaxLength(20);
        contract.Property(c => c.JobTitleEn).HasMaxLength(Rules.NameMaxLength);
        contract.Property(c => c.JobTitleAr).HasMaxLength(Rules.NameMaxLength);
        contract.Property(c => c.Grade).HasMaxLength(Contract.GradeMaxLength);
        contract.Property(c => c.TerminationReason).HasMaxLength(Contract.ReasonMaxLength);
        contract.Ignore(c => c.IsTerminated);
        contract.Ignore(c => c.EffectiveEnd);
        contract.Ignore(c => c.ProbationEndsOn);
        contract.Property(c => c.Version).IsConcurrencyToken();
        contract.HasIndex(c => new { c.TenantId, c.CompanyCode, c.EmployeeNumber, c.Sequence }).IsUnique();
    }
}

public sealed class AttendanceRecordConfiguration : IEntityTypeConfiguration<AttendanceRecord>
{
    public void Configure(EntityTypeBuilder<AttendanceRecord> record)
    {
        record.ToTable("attendance_records");
        record.Property(r => r.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        record.Property(r => r.EmployeeNumber).HasMaxLength(Employee.NumberMaxLength);
        record.Property(r => r.DaysWorked).HasPrecision(5, 1);
        record.Property(r => r.AbsenceDays).HasPrecision(5, 1);
        record.Property(r => r.OvertimeHours).HasPrecision(6, 2);
        record.Property(r => r.Note).HasMaxLength(AttendanceRecord.NoteMaxLength);
        record.Property(r => r.Version).IsConcurrencyToken();
        record.HasIndex(r => new { r.TenantId, r.CompanyCode, r.Year, r.Month, r.EmployeeNumber }).IsUnique();
    }
}

public sealed class AttendancePeriodConfiguration : IEntityTypeConfiguration<AttendancePeriod>
{
    public void Configure(EntityTypeBuilder<AttendancePeriod> period)
    {
        period.ToTable("attendance_periods");
        period.Property(p => p.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        period.Property(p => p.ClosedBy).HasMaxLength(Employee.UserIdMaxLength);
        period.Property(p => p.Version).IsConcurrencyToken();
        period.HasIndex(p => new { p.TenantId, p.CompanyCode, p.Year, p.Month }).IsUnique();
    }
}

public sealed class LeaveTypeConfiguration : IEntityTypeConfiguration<LeaveType>
{
    public void Configure(EntityTypeBuilder<LeaveType> type)
    {
        type.ToTable("leave_types");
        type.Property(t => t.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        type.Property(t => t.Code).HasMaxLength(LeaveType.CodeMaxLength);
        type.Property(t => t.NameEn).HasMaxLength(Rules.NameMaxLength);
        type.Property(t => t.NameAr).HasMaxLength(Rules.NameMaxLength);
        type.Property(t => t.MaxCarryOver).HasPrecision(6, 1);
        type.Property(t => t.Version).IsConcurrencyToken();
        type.HasIndex(t => new { t.TenantId, t.CompanyCode, t.Code }).IsUnique();
        type.OwnsMany(t => t.Tiers, tier =>
        {
            tier.ToTable("leave_type_tiers");
            tier.WithOwner().HasForeignKey("LeaveTypeId");
            tier.Property<int>("Id");
            tier.HasKey("Id");
            tier.Property(x => x.DaysPerYear).HasPrecision(6, 1);
        });
        type.Navigation(t => t.Tiers).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

public sealed class PublicHolidayConfiguration : IEntityTypeConfiguration<PublicHoliday>
{
    public void Configure(EntityTypeBuilder<PublicHoliday> holiday)
    {
        holiday.ToTable("holidays");
        holiday.Property(h => h.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        holiday.Property(h => h.NameEn).HasMaxLength(Rules.NameMaxLength);
        holiday.Property(h => h.NameAr).HasMaxLength(Rules.NameMaxLength);
        holiday.HasIndex(h => new { h.TenantId, h.CompanyCode, h.Date }).IsUnique();
    }
}

public sealed class LeaveSettingsConfiguration : IEntityTypeConfiguration<LeaveSettings>
{
    public void Configure(EntityTypeBuilder<LeaveSettings> settings)
    {
        settings.ToTable("leave_settings");
        settings.Property(s => s.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        settings.Property(s => s.DaysOffText).HasMaxLength(20);
        settings.Ignore(s => s.DaysOff);
        settings.Property(s => s.Version).IsConcurrencyToken();
        settings.HasIndex(s => new { s.TenantId, s.CompanyCode }).IsUnique();
    }
}

public sealed class LeaveRequestConfiguration : IEntityTypeConfiguration<LeaveRequest>
{
    public void Configure(EntityTypeBuilder<LeaveRequest> request)
    {
        request.ToTable("leave_requests");
        request.Property(r => r.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        request.Property(r => r.EmployeeNumber).HasMaxLength(Employee.NumberMaxLength);
        request.Property(r => r.LeaveTypeCode).HasMaxLength(LeaveType.CodeMaxLength);
        request.Property(r => r.Days).HasPrecision(6, 1);
        request.Property(r => r.Reason).HasMaxLength(LeaveRequest.ReasonMaxLength);
        request.Property(r => r.Status).HasConversion<string>().HasMaxLength(20);
        request.Property(r => r.DecidedBy).HasMaxLength(Employee.UserIdMaxLength);
        request.Property(r => r.DecisionNote).HasMaxLength(LeaveRequest.ReasonMaxLength);
        request.Ignore(r => r.IsLive);
        request.Property(r => r.Version).IsConcurrencyToken();
        request.HasIndex(r => new { r.TenantId, r.CompanyCode, r.EmployeeNumber, r.Sequence }).IsUnique();
        request.HasIndex(r => new { r.TenantId, r.CompanyCode, r.Status, r.From });
    }
}

public sealed class EmployeeConfiguration : IEntityTypeConfiguration<Employee>
{
    public void Configure(EntityTypeBuilder<Employee> employee)
    {
        employee.ToTable("employees");
        employee.Property(e => e.CompanyCode).HasMaxLength(Rules.CompanyCodeMaxLength);
        employee.Property(e => e.Number).HasMaxLength(Employee.NumberMaxLength);
        employee.Property(e => e.NameEn).HasMaxLength(Rules.NameMaxLength);
        employee.Property(e => e.NameAr).HasMaxLength(Rules.NameMaxLength);
        employee.Property(e => e.NationalId).HasMaxLength(Employee.NationalIdMaxLength);
        employee.Property(e => e.Email).HasMaxLength(Employee.EmailMaxLength);
        employee.Property(e => e.Phone).HasMaxLength(Employee.PhoneMaxLength);
        employee.Property(e => e.Status).HasConversion<string>().HasMaxLength(20);
        employee.Property(e => e.LeftReason).HasMaxLength(Employee.ReasonMaxLength);
        employee.Property(e => e.DepartmentPath).HasMaxLength(Employee.PathMaxLength);
        employee.Property(e => e.PersonUserId).HasMaxLength(Employee.UserIdMaxLength);
        employee.Property(e => e.ManagerNumber).HasMaxLength(Employee.NumberMaxLength);
        employee.Property(e => e.Version).IsConcurrencyToken();
        employee.HasIndex(e => new { e.TenantId, e.CompanyCode, e.Number }).IsUnique();
        employee.HasIndex(e => new { e.TenantId, e.CompanyCode, e.PersonUserId }).IsUnique(); // a null user does not clash: PostgreSQL ignores nulls, EF adds the filter on SQL Server
        employee.HasIndex(e => new { e.TenantId, e.DepartmentPath });
    }
}
