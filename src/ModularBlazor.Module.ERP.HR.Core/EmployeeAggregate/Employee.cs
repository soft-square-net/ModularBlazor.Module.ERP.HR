namespace ModularBlazor.Module.ERP.HR.Core.EmployeeAggregate;

public enum EmployeeStatus
{
    Active = 0,
    OnLeave = 1,
    Left = 2
}

/// <summary>What is typed on the employee form. Pay is not here: HR never holds salaries.</summary>
public sealed record EmployeeDetails(
    string? NameEn, string? NameAr, string? NationalId, DateOnly? BirthDate, DateOnly HireDate, string? Email, string? Phone);

/// <summary>
/// A person who works for a company. Its number never changes: leave, attendance and payroll refer to it. The department
/// is an Organization unit (its id and path are kept, the path follows <c>org.unit-moved</c>); the user is the person's
/// account in the identity service, when they have one.
/// </summary>
public sealed class Employee : AggregateRoot<int>, ITenantOwned
{
    public const int NumberMaxLength = 20;
    public const int NationalIdMaxLength = 20;
    public const int EmailMaxLength = 200;
    public const int PhoneMaxLength = 50;
    public const int ReasonMaxLength = 500;
    public const int UserIdMaxLength = 200;
    public const int PathMaxLength = 1024;

    /// <summary>The youngest an employee may be on the day they are hired (Egyptian labour law).</summary>
    public const int MinimumAgeAtHire = 15;

    private Employee() { } // EF Core

    public string TenantId { get; set; } = "";
    public string CompanyCode { get; private set; } = "";
    public string Number { get; private set; } = "";
    public string NameEn { get; private set; } = "";
    public string NameAr { get; private set; } = "";
    public string? NationalId { get; private set; }
    public DateOnly? BirthDate { get; private set; }
    public DateOnly HireDate { get; private set; }
    public string? Email { get; private set; }
    public string? Phone { get; private set; }
    public EmployeeStatus Status { get; private set; }
    public DateOnly? LeftOn { get; private set; }
    public string? LeftReason { get; private set; }
    public Guid? DepartmentUnitId { get; private set; }
    public string? DepartmentPath { get; private set; }

    /// <summary>The token's <c>sub</c> of the person's account; one employee per account in a company.</summary>
    public string? PersonUserId { get; private set; }

    /// <summary>The number of the manager, an employee of the same company.</summary>
    public string? ManagerNumber { get; private set; }

    public int Version { get; private set; }

    public static Employee Create(string companyCode, string number, EmployeeDetails details)
    {
        var employee = new Employee
        {
            CompanyCode = Rules.Code(companyCode, Rules.CompanyCodeMaxLength),
            Number = Rules.Code(number, NumberMaxLength),
            Status = EmployeeStatus.Active
        };
        employee.Set(details);
        return employee;
    }

    /// <summary>Changes what was typed. Department, user and manager are set before, by their own methods.</summary>
    public void Update(EmployeeDetails details)
    {
        Set(details);
        Version++;
    }

    private void Set(EmployeeDetails d)
    {
        var (en, ar) = Rules.Names(d.NameEn, d.NameAr);
        var nationalId = Rules.Text(d.NationalId, NationalIdMaxLength, "national id");
        if (nationalId is not null && !nationalId.All(char.IsAsciiLetterOrDigit))
            throw new DomainException("A national id has English letters and digits only.");
        var email = Rules.Text(d.Email, EmailMaxLength, "email address");
        if (email is not null && (!email.Contains('@') || email.StartsWith('@') || email.EndsWith('@')))
            throw new DomainException("An email address looks like name@example.com.");
        var phone = Rules.Text(d.Phone, PhoneMaxLength, "phone number");
        if (d.BirthDate is { } birth && (birth >= d.HireDate || d.HireDate < birth.AddYears(MinimumAgeAtHire)))
            throw new DomainException($"An employee is at least {MinimumAgeAtHire} years old on the day they are hired.");
        if (LeftOn is { } left && left < d.HireDate)
            throw new DomainException("An employee cannot be hired after the day they left.");

        (NameEn, NameAr, NationalId, BirthDate, HireDate, Email, Phone) = (en, ar, nationalId, d.BirthDate, d.HireDate, email, phone);
    }

    public void SetDepartment(Guid? unitId, string? path)
    {
        if (unitId is not null && (string.IsNullOrWhiteSpace(path) || path.Length > PathMaxLength))
            throw new DomainException("A department needs the path of its Organization unit.");
        DepartmentUnitId = unitId;
        DepartmentPath = unitId is null ? null : path;
    }

    /// <summary>Organization moved the department, or a unit above it (<c>org.unit-moved</c>). Not an edit: the version stays.</summary>
    public bool RebaseDepartment(string oldPath, string newPath)
    {
        if (DepartmentPath is null || !(DepartmentPath == oldPath || DepartmentPath.StartsWith(oldPath + "/", StringComparison.Ordinal))) return false;
        DepartmentPath = newPath + DepartmentPath[oldPath.Length..];
        return true;
    }

    public void SetPerson(string? userId) => PersonUserId = Rules.Text(userId, UserIdMaxLength, "user id");

    public void SetManager(string? number)
    {
        var manager = string.IsNullOrWhiteSpace(number) ? null : Rules.Code(number, NumberMaxLength);
        if (manager == Number) throw new DomainException("An employee cannot be their own manager.");
        ManagerNumber = manager;
    }

    /// <param name="leftOn">The last day of work, for <see cref="EmployeeStatus.Left"/>.</param>
    public void ChangeStatus(EmployeeStatus status, DateOnly? leftOn, string? reason)
    {
        if (status == EmployeeStatus.Left)
        {
            if (leftOn is not { } day) throw new DomainException("Say the last day the employee worked.");
            if (day < HireDate) throw new DomainException("An employee cannot leave before they were hired.");
            LeftOn = day;
            LeftReason = Rules.Text(reason, ReasonMaxLength, "reason");
        }
        else
        {
            LeftOn = null;
            LeftReason = null;
        }
        Status = status;
        Version++;
    }
}

public sealed class EmployeeByNumberSpec : SingleResultSpecification<Employee>
{
    public EmployeeByNumberSpec(string company, string number) => Query.Where(e => e.CompanyCode == company && e.Number == number);
}

public sealed class EmployeeByPersonSpec : SingleResultSpecification<Employee>
{
    public EmployeeByPersonSpec(string company, string userId) => Query.Where(e => e.CompanyCode == company && e.PersonUserId == userId);
}

public sealed class EmployeesByNumbersSpec : Specification<Employee>
{
    public EmployeesByNumbersSpec(string company, IReadOnlyCollection<string> numbers) =>
        Query.Where(e => e.CompanyCode == company && numbers.Contains(e.Number)).AsNoTracking();
}

/// <summary>The employees at work at some time in a period: hired by its last day and not left before its first.</summary>
public sealed class EmployeesInPeriodSpec : Specification<Employee>
{
    public EmployeesInPeriodSpec(string company, DateOnly from, DateOnly to) =>
        Query.Where(e => e.CompanyCode == company && e.HireDate <= to && (e.LeftOn == null || e.LeftOn >= from)).OrderBy(e => e.Number).AsNoTracking();
}

/// <summary>The employees whose department is the unit or below it.</summary>
public sealed class EmployeesBelowPathSpec : Specification<Employee>
{
    public EmployeesBelowPathSpec(string path)
    {
        var below = path + "/";
        Query.Where(e => e.DepartmentPath != null && (e.DepartmentPath == path || e.DepartmentPath.StartsWith(below)));
    }
}

/// <summary>A page of a company's employees by number, untracked. <c>search</c> looks in numbers, names and national ids.</summary>
/// <summary>Every employee of a company in number order, a page at a time (for the replay).</summary>
public sealed class EmployeesOfCompanyPageSpec : Specification<Employee>
{
    public EmployeesOfCompanyPageSpec(string company, int skip, int take) =>
        Query.Where(e => e.CompanyCode == company).OrderBy(e => e.Number).Skip(skip).Take(take).AsNoTracking();
}

public sealed class EmployeesPageSpec : Specification<Employee>
{
    public EmployeesPageSpec(string company, string? search, EmployeeStatus? status, int page, int pageSize)
    {
        Query.Where(e => e.CompanyCode == company);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var text = search.Trim().ToLower();
            Query.Where(e => e.Number.ToLower().Contains(text) || e.NameEn.ToLower().Contains(text) || e.NameAr.ToLower().Contains(text)
                             || (e.NationalId != null && e.NationalId.ToLower().Contains(text)));
        }
        if (status is { } s) Query.Where(e => e.Status == s);
        Query.OrderBy(e => e.Number).Skip((page - 1) * pageSize).Take(pageSize).AsNoTracking();
    }
}
