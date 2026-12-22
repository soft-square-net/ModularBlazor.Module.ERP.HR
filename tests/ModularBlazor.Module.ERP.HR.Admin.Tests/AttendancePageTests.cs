using ModularBlazor.Module.ERP.HR.Admin.Pages;

namespace ModularBlazor.Module.ERP.HR.Admin.Tests;

public sealed class AttendancePageTests : HRTestContext
{
    private IRenderedComponent<Attendance> Open()
    {
        var page = Render<Attendance>();
        page.WaitForAssertion(() => Api.Calls.ShouldContain(("GET", "/api/erp-masterdata/companies")));
        page.WaitForAssertion(() => page.Find("#hr-a-year"));
        page.Find("#hr-a-year").Change("2027");
        page.Find("#hr-a-month").Change("3");
        page.WaitForAssertion(() => page.Find("#hr-a-show").HasAttribute("disabled").ShouldBeFalse());
        page.Find("#hr-a-show").Click();
        page.WaitForAssertion(() => page.Find("#hr-a-table tr[data-employee='E-001']"));
        return page;
    }

    [Fact]
    public void ShowsEveryEmployeeOfTheMonthWithTotalsAndUnpaidLeave()
    {
        var page = Open();

        var mona = page.Find("tr[data-employee='E-001']");
        mona.QuerySelector(".hr-a-worked")!.GetAttribute("value").ShouldBe("21");
        mona.QuerySelector(".hr-a-late")!.GetAttribute("value").ShouldBe("20");
        mona.TextContent.ShouldContain("Mona Adel");
        mona.LastElementChild!.PreviousElementSibling!.TextContent.ShouldBe("4"); // unpaid leave days
        page.Find("tr[data-employee='E-002'] .hr-a-worked").GetAttribute("value").ShouldBe("0"); // nothing entered yet
        page.FindAll("#hr-a-close").Count.ShouldBe(1);
        page.FindAll("#hr-a-reopen").Count.ShouldBe(0);
    }

    [Fact]
    public void ARowIsSavedWithItsVersionAndANewOneWithout()
    {
        var page = Open();

        page.Find("tr[data-employee='E-001'] .hr-a-worked").Change("20.5");
        page.Find("tr[data-employee='E-001'] .hr-a-save").Click();
        page.WaitForAssertion(() => Api.Calls.ShouldContain(("PUT", "/api/erp-hr/attendance/HQ/2027/3/E-001")));
        var edited = Api.BodyOf["/api/erp-hr/attendance/HQ/2027/3/E-001"];
        edited.ShouldContain("\"version\":2");
        edited.ShouldContain("\"daysWorked\":20.5");

        page.WaitForAssertion(() => page.Find("tr[data-employee='E-002'] .hr-a-save"));
        page.Find("tr[data-employee='E-002'] .hr-a-overtime").Change("2.25");
        page.Find("tr[data-employee='E-002'] .hr-a-save").Click();
        page.WaitForAssertion(() => Api.Calls.ShouldContain(("PUT", "/api/erp-hr/attendance/HQ/2027/3/E-002")));
        var created = Api.BodyOf["/api/erp-hr/attendance/HQ/2027/3/E-002"];
        created.ShouldNotContain("\"version\":0");
        created.ShouldContain("\"overtimeHours\":2.25");
    }

    [Fact]
    public void PastedExcelLinesAreSentAsAnImportAndABadLineStopsItOnTheScreen()
    {
        var page = Open();

        page.Find("#hr-a-paste").Change("Employee\tWorked\tAbsent\tLate\tOvertime\nE-001\t20\t1\t15\t3.5\nE-002,15,0,0,0");
        page.Find("#hr-a-import-form").Submit();
        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-hr/attendance/HQ/2027/3/import")));
        var body = Api.BodyOf["/api/erp-hr/attendance/HQ/2027/3/import"];
        body.ShouldContain("\"employeeNumber\":\"E-001\"");
        body.ShouldContain("\"overtimeHours\":3.5");
        body.ShouldContain("\"employeeNumber\":\"E-002\"");
        body.ShouldNotContain("Employee\t");

        page.WaitForAssertion(() => page.Find("#hr-a-paste"));
        Api.Calls.RemoveAll(c => c.Path.EndsWith("/import"));
        page.Find("#hr-a-paste").Change("E-001\tx\t1\t1\t1");
        page.Find("#hr-a-import-form").Submit();
        page.WaitForAssertion(() => page.Find(".hr-error").TextContent.ShouldContain("E-001"));
        Api.Calls.ShouldNotContain(("POST", "/api/erp-hr/attendance/HQ/2027/3/import"));
    }

    [Fact]
    public void ClosingTheMonthCallsTheCloseEndpoint()
    {
        var page = Open();

        page.Find("#hr-a-close").Click();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-hr/attendance/HQ/2027/3/close")));
    }

    [Fact]
    public void AClosedMonthIsLockedAndOffersReopening()
    {
        Api.Answers["/api/erp-hr/attendance/HQ/2027/3"] = Api.Answers["/api/erp-hr/attendance/HQ/2027/3"].Replace("\"closed\": false", "\"closed\": true");
        var page = Open();

        page.Find("#hr-a-closed");
        page.Find("tr[data-employee='E-001'] .hr-a-worked").HasAttribute("disabled").ShouldBeTrue();
        page.Find("tr[data-employee='E-001'] .hr-a-save").HasAttribute("disabled").ShouldBeTrue();
        page.FindAll("#hr-a-paste").Count.ShouldBe(0);
        page.Find("#hr-a-reopen").Click();
        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-hr/attendance/HQ/2027/3/reopen")));
    }

    [Fact]
    public void TheTextsFollowTheUsersLanguage() => InCulture("ar", () =>
    {
        var page = Open();

        page.Markup.ShouldContain("أيام العمل");
        page.Markup.ShouldContain("منى عادل");
    });
}
