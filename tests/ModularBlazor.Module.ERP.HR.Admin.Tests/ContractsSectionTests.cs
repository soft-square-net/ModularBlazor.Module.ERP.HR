using soft.square.net.ModularBlazor.Abstractions.MudTail;
using ModularBlazor.Module.ERP.HR.Admin.Pages;

namespace ModularBlazor.Module.ERP.HR.Admin.Tests;

public sealed class ContractsSectionTests : HRTestContext
{
    private IRenderedComponent<Employees> OpenMona()
    {
        var page = Render<Employees>();
        page.WaitForAssertion(() => Api.Calls.ShouldContain(("GET", "/api/erp-hr/employees/HQ")));
        page.InvokeAsync(() => page.FindComponent<MudTailDataTable>().Instance.OnRowClick.InvokeAsync("E-001"));
        page.WaitForAssertion(() => page.Find("#hr-contracts"));
        return page;
    }

    [Fact]
    public void ShowsTheHistoryAndOffersEditAndEndOnlyOnTheOpenContract()
    {
        var page = OpenMona();

        page.WaitForAssertion(() => page.FindAll("#hr-contracts tbody tr").Count.ShouldBe(2));
        var current = page.Find("tr[data-sequence='2']");
        current.TextContent.ShouldContain("Fixed term");
        current.TextContent.ShouldContain("2027-12-31");
        current.QuerySelector(".hr-c-edit").ShouldNotBeNull();
        current.QuerySelector(".hr-c-end").ShouldNotBeNull();
        var old = page.Find("tr[data-sequence='1']");
        old.QuerySelector(".hr-c-edit").ShouldBeNull();
        old.TextContent.ShouldContain("Terminated");
    }

    [Fact]
    public void ANewContractIsSentWithItsTypePeriodAndTitle()
    {
        var page = OpenMona();
        page.WaitForAssertion(() => page.Find("#hr-c-new"));
        page.Find("#hr-c-new").Click();

        page.Find("#hr-c-type").Change("internship");
        page.Find("#hr-c-start").Change("2028-01-01");
        page.Find("#hr-c-end").Change("2028-03-31");
        page.Find("#hr-c-title-en").Change("Trainee");
        page.Find("#hr-c-days").Change("4");
        page.Find("#hr-c-save").Click();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-hr/contracts/HQ/E-001")));
        var body = Api.BodyOf["/api/erp-hr/contracts/HQ/E-001"];
        body.ShouldContain("\"type\":\"internship\"");
        body.ShouldContain("\"startDate\":\"2028-01-01\"");
        body.ShouldContain("\"endDate\":\"2028-03-31\"");
        body.ShouldContain("\"jobTitleEn\":\"Trainee\"");
        body.ShouldContain("\"workingDaysPerWeek\":4");
    }

    [Fact]
    public void EditingSendsTheContractsVersionAndEndingSendsTheLastDay()
    {
        var page = OpenMona();
        page.WaitForAssertion(() => page.Find("tr[data-sequence='2'] .hr-c-edit"));
        page.Find("tr[data-sequence='2'] .hr-c-edit").Click();
        page.Find("#hr-c-grade").Change("A");
        page.Find("#hr-c-save").Click();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("PUT", "/api/erp-hr/contracts/HQ/E-001/2")));
        Api.BodyOf["/api/erp-hr/contracts/HQ/E-001/2"].ShouldContain("\"version\":1"); // the fake list says version 1
        Api.BodyOf["/api/erp-hr/contracts/HQ/E-001/2"].ShouldContain("\"grade\":\"A\"");

        page.WaitForAssertion(() => page.Find("tr[data-sequence='2'] .hr-c-end"));
        page.Find("tr[data-sequence='2'] .hr-c-end").Click();
        page.Find("#hr-c-end-on").Change("2027-09-30");
        page.Find("#hr-c-end-reason").Change("resigned");
        page.Find("#hr-c-end-save").Click();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-hr/contracts/HQ/E-001/2/terminate")));
        var body = Api.BodyOf["/api/erp-hr/contracts/HQ/E-001/2/terminate"];
        body.ShouldContain("\"on\":\"2027-09-30\"");
        body.ShouldContain("\"reason\":\"resigned\"");
    }
}
