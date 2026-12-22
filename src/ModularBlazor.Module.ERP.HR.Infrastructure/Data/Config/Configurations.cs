using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ModularBlazor.Module.ERP.HR.Core;
using ModularBlazor.Module.ERP.HR.Core.CompanyAggregate;
using ModularBlazor.Module.ERP.HR.Core.ContractAggregate;
using ModularBlazor.Module.ERP.HR.Core.EmployeeAggregate;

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
