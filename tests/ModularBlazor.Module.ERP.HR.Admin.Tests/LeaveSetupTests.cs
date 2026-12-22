using ModularBlazor.Module.ERP.HR.Admin.Pages;

namespace ModularBlazor.Module.ERP.HR.Admin.Tests;

public sealed class LeaveSetupTests : HRTestContext
{
    private IRenderedComponent<LeaveSetup> Open()
    {
        var page = Render<LeaveSetup>();
        page.WaitForAssertion(() => page.Find("#hr-s-types"));
        return page;
    }

    [Fact]
    public void ShowsTheTypesWithTheirLinesTheDaysOffAndTheHolidays()
    {
        var page = Open();

        var annual = page.Find("#hr-s-types tr[data-code='ANNUAL']");
        annual.TextContent.ShouldContain("0y: 15");
        annual.TextContent.ShouldContain("1y: 21");
        page.Find("#hr-s-types tr[data-code='UNPAID']").TextContent.ShouldContain("No limit");
        page.WaitForAssertion(() => ((AngleSharp.Html.Dom.IHtmlInputElement)page.Find("#hr-s-day-5")).IsChecked.ShouldBeTrue());
        ((AngleSharp.Html.Dom.IHtmlInputElement)page.Find("#hr-s-day-6")).IsChecked.ShouldBeFalse();
        page.Find("#hr-s-holidays tr[data-date='2027-10-06']").TextContent.ShouldContain("Armed Forces Day");
    }

    [Fact]
    public void TheDaysOffAreSavedWithTheSettingsVersion()
    {
        var page = Open();
        page.WaitForAssertion(() => ((AngleSharp.Html.Dom.IHtmlInputElement)page.Find("#hr-s-day-5")).IsChecked.ShouldBeTrue());

        page.Find("#hr-s-day-6").Change(true);
        page.Find("#hr-s-days-form").Submit();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("PUT", "/api/erp-hr/leave-setup/HQ/settings")));
        var body = Api.BodyOf["/api/erp-hr/leave-setup/HQ/settings"];
        body.ShouldContain("\"version\":1");
        body.ShouldContain("\"daysOff\":[5,6]");
    }

    [Fact]
    public void AHolidayIsAddedAndRemoved()
    {
        var page = Open();

        page.Find("#hr-s-h-date").Change("2027-07-23");
        page.Find("#hr-s-h-en").Change("Revolution Day");
        page.Find("#hr-s-holiday-form").Submit();
        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-hr/leave-setup/HQ/holidays")));
        var body = Api.BodyOf["/api/erp-hr/leave-setup/HQ/holidays"];
        body.ShouldContain("\"date\":\"2027-07-23\"");
        body.ShouldContain("\"nameEn\":\"Revolution Day\"");

        page.WaitForAssertion(() => page.Find("tr[data-date='2027-10-06'] .hr-s-remove"));
        page.Find("tr[data-date='2027-10-06'] .hr-s-remove").Click();
        page.WaitForAssertion(() => Api.Calls.ShouldContain(("DELETE", "/api/erp-hr/leave-setup/HQ/holidays/2027-10-06")));
    }

    [Fact]
    public void ANewTypeSendsItsLinesAndEditingSendsTheVersionAndTheActiveFlag()
    {
        var page = Open();
        page.Find("#hr-s-t-new").Click();
        page.Find("#hr-s-t-code").Change("sick");
        page.Find("#hr-s-t-en").Change("Sick");
        page.Find("#hr-s-t-carry").Change("0");
        page.Find(".hr-s-tier-days").Change("10");
        page.Find("#hr-s-type-form").Submit();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-hr/leave-setup/HQ/types")));
        var created = Api.BodyOf["/api/erp-hr/leave-setup/HQ/types"];
        created.ShouldContain("\"code\":\"sick\"");
        created.ShouldContain("\"hasBalance\":true");
        created.ShouldContain("\"fromYearsOfService\":0");
        created.ShouldContain("\"daysPerYear\":10");

        page.WaitForAssertion(() => page.Find("tr[data-code='ANNUAL'] .hr-s-edit"));
        page.Find("tr[data-code='ANNUAL'] .hr-s-edit").Click();
        page.Find("#hr-s-t-active").Change(false);
        page.Find("#hr-s-type-form").Submit();
        page.WaitForAssertion(() => Api.Calls.ShouldContain(("PUT", "/api/erp-hr/leave-setup/HQ/types/ANNUAL")));
        var edited = Api.BodyOf["/api/erp-hr/leave-setup/HQ/types/ANNUAL"];
        edited.ShouldContain("\"version\":2");
        edited.ShouldContain("\"isActive\":false");
    }

    [Fact]
    public void ALeaveWithoutABalanceSendsNoLinesAndNoCarryOver()
    {
        var page = Open();
        page.Find("tr[data-code='ANNUAL'] .hr-s-edit").Click();
        page.Find("#hr-s-t-balance").Change(false);
        page.Find("#hr-s-type-form").Submit();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("PUT", "/api/erp-hr/leave-setup/HQ/types/ANNUAL")));
        var body = Api.BodyOf["/api/erp-hr/leave-setup/HQ/types/ANNUAL"];
        body.ShouldContain("\"hasBalance\":false");
        body.ShouldContain("\"maxCarryOver\":0");
        body.ShouldContain("\"tiers\":[]");
    }
}
