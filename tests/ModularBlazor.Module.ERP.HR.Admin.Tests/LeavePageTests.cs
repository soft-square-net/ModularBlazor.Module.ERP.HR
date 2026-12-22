using soft.square.net.ModularBlazor.Abstractions.MudTail;
using ModularBlazor.Module.ERP.HR.Admin.Pages;

namespace ModularBlazor.Module.ERP.HR.Admin.Tests;

public sealed class LeavePageTests : HRTestContext
{
    private IRenderedComponent<Leave> OpenMona()
    {
        var page = Render<Leave>();
        page.WaitForAssertion(() => Api.Calls.ShouldContain(("GET", "/api/erp-hr/leave/HQ/pending")));
        page.Find("#hr-l-employee").Change("e-001");
        page.WaitForAssertion(() => page.Find("#hr-l-load").HasAttribute("disabled").ShouldBeFalse()); // the first calls have finished
        page.Find("#hr-l-load").Click();
        page.WaitForAssertion(() => page.Find("#hr-l-requests"));
        return page;
    }

    [Fact]
    public void ShowsTheBalanceTheRequestsAndOnlyAllowsWhatTheStatusPermits()
    {
        var page = OpenMona();

        var balance = page.Find("#hr-l-balances tr[data-type='ANNUAL']");
        balance.TextContent.ShouldContain("22");
        balance.TextContent.ShouldContain("21");
        var draft = page.Find("#hr-l-requests tr[data-sequence='2']");
        draft.QuerySelector(".hr-l-edit").ShouldNotBeNull();
        draft.QuerySelector(".hr-l-submit").ShouldNotBeNull();
        draft.QuerySelector(".hr-l-cancel").ShouldNotBeNull();
        var approved = page.Find("#hr-l-requests tr[data-sequence='1']");
        approved.QuerySelector(".hr-l-submit").ShouldBeNull();
        approved.QuerySelector(".hr-l-edit").ShouldBeNull();
        approved.QuerySelector(".hr-l-cancel").ShouldNotBeNull();
        approved.TextContent.ShouldContain("Enjoy");
    }

    [Fact]
    public void ANewRequestIsSentWithItsTypeDatesAndHalfDay()
    {
        var page = OpenMona();
        page.Find("#hr-l-new").Click();

        page.Find("#hr-l-type").Change("UNPAID");
        page.Find("#hr-l-from").Change("2027-05-02");
        page.Find("#hr-l-to").Change("2027-05-02");
        page.Find("#hr-l-half").Change(true);
        page.Find("#hr-l-reason").Change("Doctor");
        page.Find("#hr-l-save").Click();

        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-hr/leave/HQ/E-001")));
        var body = Api.BodyOf["/api/erp-hr/leave/HQ/E-001"];
        body.ShouldContain("\"leaveTypeCode\":\"UNPAID\"");
        body.ShouldContain("\"from\":\"2027-05-02\"");
        body.ShouldContain("\"to\":\"2027-05-02\"");
        body.ShouldContain("\"halfDay\":true");
        body.ShouldContain("\"reason\":\"Doctor\"");
    }

    [Fact]
    public void EditingADraftSendsItsVersionAndSubmitAndCancelGoToTheirOwnPaths()
    {
        var page = OpenMona();
        page.Find("tr[data-sequence='2'] .hr-l-edit").Click();
        page.Find("#hr-l-to").Change("2027-04-06");
        page.Find("#hr-l-save").Click();
        page.WaitForAssertion(() => Api.Calls.ShouldContain(("PUT", "/api/erp-hr/leave/HQ/E-001/2")));
        Api.BodyOf["/api/erp-hr/leave/HQ/E-001/2"].ShouldContain("\"version\":0");
        Api.BodyOf["/api/erp-hr/leave/HQ/E-001/2"].ShouldContain("\"to\":\"2027-04-06\"");

        page.WaitForAssertion(() => page.Find("tr[data-sequence='2'] .hr-l-submit"));
        page.Find("tr[data-sequence='2'] .hr-l-submit").Click();
        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-hr/leave/HQ/E-001/2/submit")));

        page.WaitForAssertion(() => page.Find("tr[data-sequence='1'] .hr-l-cancel"));
        page.Find("tr[data-sequence='1'] .hr-l-cancel").Click();
        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-hr/leave/HQ/E-001/1/cancel")));
        Api.BodyOf["/api/erp-hr/leave/HQ/E-001/1/cancel"].ShouldContain("\"version\":2");
    }

    [Fact]
    public void TheApprovalQueueApprovesWithTheVersionAndRejectsOnlyWithAReason()
    {
        var page = Render<Leave>();
        page.WaitForAssertion(() => page.Find("#hr-l-pending tr[data-employee='E-002']"));
        page.Find("#hr-l-pending tr[data-employee='E-002']").TextContent.ShouldContain("Omar Said");

        page.Find(".hr-l-approve").Click();
        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-hr/leave/HQ/E-002/3/approve")));
        Api.BodyOf["/api/erp-hr/leave/HQ/E-002/3/approve"].ShouldContain("\"version\":1");

        page.WaitForAssertion(() => page.Find(".hr-l-reject"));
        page.Find(".hr-l-reject").Click();
        page.Find("#hr-l-reject-note").Change("Busy week");
        page.Find("#hr-l-reject-form").Submit();
        page.WaitForAssertion(() => Api.Calls.ShouldContain(("POST", "/api/erp-hr/leave/HQ/E-002/3/reject")));
        Api.BodyOf["/api/erp-hr/leave/HQ/E-002/3/reject"].ShouldContain("\"note\":\"Busy week\"");
    }

    [Fact]
    public void TheCalendarShowsWhoIsAwayAsAllDayItemsToned()
    {
        var page = Render<Leave>();

        page.WaitForAssertion(() => page.FindComponent<MudTailTaskCalendar>().Instance.Items.Count.ShouldBe(1));
        var item = (CalendarTask)page.FindComponent<MudTailTaskCalendar>().Instance.Items[0];
        item.Title.ShouldBe("Omar Said - Annual");
        (item.AllDay, item.Tone, item.Start, item.End).ShouldBe((true, "approved", new DateTime(2027, 3, 7), new DateTime(2027, 3, 11)));
        Api.Calls.ShouldContain(c => c.Method == "GET" && c.Path == "/api/erp-hr/leave/HQ/calendar");
    }

    [Fact]
    public void TheNamesAndTextsFollowTheUsersLanguage() => InCulture("ar", () =>
    {
        var page = Render<Leave>();

        page.WaitForAssertion(() => page.Find("#hr-l-pending tr[data-employee='E-002']").TextContent.ShouldContain("عمر سعيد"));
        page.Markup.ShouldContain("بانتظار الموافقة");
    });
}
