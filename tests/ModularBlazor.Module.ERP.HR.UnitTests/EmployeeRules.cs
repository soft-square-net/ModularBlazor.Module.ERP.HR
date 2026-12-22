using ModularBlazor.Module.ERP.HR.Core.EmployeeAggregate;

namespace ModularBlazor.Module.ERP.HR.UnitTests;

/// <summary>What an employee may be, without a database.</summary>
public sealed class EmployeeRules
{
    private static EmployeeDetails Details(string? nameEn = "Mona Adel", string? nameAr = "منى عادل", DateOnly? birth = null, DateOnly? hired = null,
        string? nationalId = null, string? email = null) =>
        new(nameEn, nameAr, nationalId, birth ?? new DateOnly(1990, 5, 1), hired ?? new DateOnly(2027, 1, 1), email, null);

    private static Employee New(EmployeeDetails? details = null) => Employee.Create("hq", " e-001 ", details ?? Details());

    [Fact]
    public void ANewEmployeeIsActiveWithItsNumberAndCompanyInUpperCase()
    {
        var e = New();

        (e.CompanyCode, e.Number, e.Status, e.Version).ShouldBe(("HQ", "E-001", EmployeeStatus.Active, 0));
    }

    [Fact]
    public void OneNameIsEnoughAndTakesTheOtherLanguage()
    {
        var e = New(Details(nameEn: "Mona Adel", nameAr: null));

        e.NameAr.ShouldBe("Mona Adel");
        Should.Throw<DomainException>(() => New(Details(nameEn: " ", nameAr: null)));
    }

    [Fact]
    public void AnEmployeeIsAtLeastFifteenOnTheDayTheyAreHired()
    {
        Should.Throw<DomainException>(() => New(Details(birth: new DateOnly(2012, 6, 1), hired: new DateOnly(2027, 5, 31))));
        Should.NotThrow(() => New(Details(birth: new DateOnly(2012, 6, 1), hired: new DateOnly(2027, 6, 1))));
        Should.Throw<DomainException>(() => New(Details(birth: new DateOnly(2027, 1, 1), hired: new DateOnly(2027, 1, 1))));
    }

    [Theory]
    [InlineData("2990101 0101", false)]
    [InlineData("29901010101010", true)]
    [InlineData("A-1", false)]
    public void ANationalIdIsLettersAndDigitsOnly(string id, bool ok)
    {
        if (ok) New(Details(nationalId: id)).NationalId.ShouldBe(id);
        else Should.Throw<DomainException>(() => New(Details(nationalId: id)));
    }

    [Theory]
    [InlineData("mona@example.com", true)]
    [InlineData("mona.example.com", false)]
    [InlineData("@example.com", false)]
    public void AnEmailLooksLikeAnEmail(string email, bool ok)
    {
        if (ok) New(Details(email: email)).Email.ShouldBe(email);
        else Should.Throw<DomainException>(() => New(Details(email: email)));
    }

    [Fact]
    public void UpdatingChangesTheDetailsAndTheVersion()
    {
        var e = New();

        e.Update(Details(nameEn: "Mona A. Adel"));

        (e.NameEn, e.Version).ShouldBe(("Mona A. Adel", 1));
    }

    [Fact]
    public void AnEmployeeCannotBeTheirOwnManager()
    {
        var e = New();

        Should.Throw<DomainException>(() => e.SetManager("e-001"));
        e.SetManager("e-002");
        e.ManagerNumber.ShouldBe("E-002");
        e.SetManager(" ");
        e.ManagerNumber.ShouldBeNull();
    }

    [Fact]
    public void LeavingNeedsTheLastDayAfterTheHireDateAndComingBackClearsIt()
    {
        var e = New();

        Should.Throw<DomainException>(() => e.ChangeStatus(EmployeeStatus.Left, null, null));
        Should.Throw<DomainException>(() => e.ChangeStatus(EmployeeStatus.Left, new DateOnly(2026, 12, 31), null));
        e.ChangeStatus(EmployeeStatus.Left, new DateOnly(2027, 6, 30), " resigned ");
        (e.Status, e.LeftOn, e.LeftReason, e.Version).ShouldBe((EmployeeStatus.Left, new DateOnly(2027, 6, 30), "resigned", 1));

        e.ChangeStatus(EmployeeStatus.Active, new DateOnly(2027, 7, 1), "ignored");
        (e.Status, e.LeftOn, e.LeftReason).ShouldBe((EmployeeStatus.Active, null, null));
    }

    [Fact]
    public void TheHireDateCannotMoveAfterTheDayTheyLeft()
    {
        var e = New();
        e.ChangeStatus(EmployeeStatus.Left, new DateOnly(2027, 6, 30), null);

        Should.Throw<DomainException>(() => e.Update(Details(hired: new DateOnly(2027, 7, 1))));
    }

    [Fact]
    public void ADepartmentNeedsItsPathAndFollowsAMove()
    {
        var e = New();
        var unit = Guid.NewGuid();

        Should.Throw<DomainException>(() => e.SetDepartment(unit, " "));
        e.SetDepartment(unit, "/org/ops/cairo");
        e.RebaseDepartment("/org/ops", "/org/sales").ShouldBeTrue();
        e.DepartmentPath.ShouldBe("/org/sales/cairo");
        e.RebaseDepartment("/org/ops", "/org/x").ShouldBeFalse(); // not below it any more
        e.RebaseDepartment("/org/sales/ca", "/org/y").ShouldBeFalse(); // a prefix of the name is not a parent
        e.Version.ShouldBe(0); // a move is not an edit
        e.SetDepartment(null, null);
        e.DepartmentPath.ShouldBeNull();
    }
}
