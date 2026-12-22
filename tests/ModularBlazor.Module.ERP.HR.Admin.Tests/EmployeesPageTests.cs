using soft.square.net.ModularBlazor.Abstractions.MudTail;
using ModularBlazor.Module.ERP.HR.Admin.Pages;

namespace ModularBlazor.Module.ERP.HR.Admin.Tests;

public sealed class EmployeesPageTests : HRTestContext
{
    [Fact]
    public void LoadsTheFirstCompanysEmployeesAndTheDepartments()
    {
        var page = Render<Employees>();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("GET", "/api/erp-hr/employees/HQ")));
        page.Find("#hr-company").TextContent.ShouldContain("Nile Press");
        Api.Calls.ShouldContain(("GET", "/api/organization/local/units"));
    }

    [Fact]
    public void ANewEmployeeIsSentWithItsNumberAndDetails()
    {
        var page = Render<Employees>();
        page.WaitForAssertion(() => Api.Calls.ShouldContain(("GET", "/api/erp-hr/employees/HQ")));
        page.WaitForAssertion(() => page.Find("#hr-new").HasAttribute("disabled").ShouldBeFalse());
        page.Find("#hr-new").Click();

        page.Find("#hr-number").Change("E-009");
        page.Find("#hr-name-en").Change("Salma Nabil");
        page.Find("#hr-hire").Change("2027-03-01");
        page.Find("#hr-department").Change("22222222-2222-2222-2222-222222222222");
        page.Find("#hr-manager").Change("E-001");
        page.Find("#hr-save").Click();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-hr/employees/HQ")));
        var body = Api.BodyOf["/api/erp-hr/employees/HQ"];
        body.ShouldContain("\"number\":\"E-009\"");
        body.ShouldContain("\"nameEn\":\"Salma Nabil\"");
        body.ShouldContain("\"hireDate\":\"2027-03-01\"");
        body.ShouldContain("\"departmentUnitId\":\"22222222-2222-2222-2222-222222222222\"");
        body.ShouldContain("\"managerNumber\":\"E-001\"");
    }

    [Fact]
    public void EditingNeverAsksForTheNumberAndSendsTheVersion()
    {
        var page = Render<Employees>();
        page.WaitForAssertion(() => Api.Calls.ShouldContain(("GET", "/api/erp-hr/employees/HQ")));

        // The table's row click is MudTail's own (JavaScript); the page's handler is what is tested here.
        page.InvokeAsync(() => page.FindComponent<MudTailDataTable>().Instance.OnRowClick.InvokeAsync("E-001"));

        page.WaitForAssertion(() => page.Find("#hr-form-card"));
        page.FindAll("#hr-number").Count.ShouldBe(0);
        page.Find("#hr-name-en").GetAttribute("value").ShouldBe("Mona Adel");
        page.Find("#hr-save").Click();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("PUT", "/api/erp-hr/employees/HQ/E-001")));
        Api.BodyOf["/api/erp-hr/employees/HQ/E-001"].ShouldContain("\"version\":2");
    }

    [Fact]
    public void LeavingNeedsTheLastDayAndSendsTheStatus()
    {
        var page = Render<Employees>();
        page.WaitForAssertion(() => Api.Calls.ShouldContain(("GET", "/api/erp-hr/employees/HQ")));
        page.InvokeAsync(() => page.FindComponent<MudTailDataTable>().Instance.OnRowClick.InvokeAsync("E-001"));
        page.WaitForAssertion(() => page.Find("#hr-status"));

        page.Find("#hr-status").Change("left");
        page.Find("#hr-left-on").Change("2027-06-30");
        page.Find("#hr-left-reason").Change("resigned");
        page.Find("#hr-change-status").Click();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-hr/employees/HQ/E-001/status")));
        var body = Api.BodyOf["/api/erp-hr/employees/HQ/E-001/status"];
        body.ShouldContain("\"status\":\"left\"");
        body.ShouldContain("\"leftOn\":\"2027-06-30\"");
        body.ShouldContain("\"reason\":\"resigned\"");
    }
}
