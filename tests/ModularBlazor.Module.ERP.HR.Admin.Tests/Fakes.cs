using System.Net;
using System.Text;
using Microsoft.Extensions.Localization;
using soft.square.net.ModularBlazor.Abstractions.MudTail;
using soft.square.net.ModularBlazor.Abstractions.Shell;
using soft.square.net.Share.All.Localization;

namespace ModularBlazor.Module.ERP.HR.Admin.Tests;

/// <summary>What every component test registers: the module's texts through the platform's own localizer, a fake API.</summary>
public abstract class HRTestContext : BunitContext
{
    protected FakeApi Api { get; } = new();

    protected HRTestContext()
    {
        // The host's localizer: each assembly's embedded i18n/{culture}.json, keys are the English texts.
        Services.AddSingleton<IStringLocalizerFactory>(new EmbeddedJsonStringLocalizerFactory());
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(Api) { BaseAddress = new Uri("http://localhost/") });
        Services.AddSingleton(factory);
        Services.AddScoped<MudTailRuntime>();
        JSInterop.Mode = JSRuntimeMode.Loose;
        ComponentFactories.AddStub<PageHeader>();
    }

    /// <summary>Runs <paramref name="test"/> with the UI in <paramref name="culture"/>, as a user who chose that language.</summary>
    protected static void InCulture(string culture, Action test)
    {
        var before = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = new CultureInfo(culture);
            test();
        }
        finally
        {
            CultureInfo.CurrentUICulture = before;
        }
    }
}

/// <summary>The module's API, answered from memory; every call is recorded.</summary>
public sealed class FakeApi : HttpMessageHandler
{
    public List<(string Method, string Path)> Calls { get; } = [];

    /// <summary>The last request body sent (the secrets are checked here, never on screen).</summary>
    public string? LastBody { get; private set; }

    /// <summary>The body sent to a path (the page may call again afterwards, which clears <see cref="LastBody"/>).</summary>
    public Dictionary<string, string> BodyOf { get; } = [];

    public Dictionary<string, string> Answers { get; } = new()
    {
        ["/api/erp-masterdata/companies"] = """
            [ { "code": "HQ", "nameEn": "Nile Press", "nameAr": "دار النيل" } ]
            """,
        ["/api/organization/local/units"] = """
            [ { "id": "11111111-1111-1111-1111-111111111111", "path": "/org", "nameEn": "Head office", "nameAr": "المقر الرئيسي", "inTenant": true },
              { "id": "22222222-2222-2222-2222-222222222222", "path": "/org/ops", "nameEn": "Operations", "nameAr": "العمليات", "inTenant": true } ]
            """,
        ["/api/erp-hr/employees/HQ"] = """
            { "items": [ { "companyCode": "HQ", "number": "E-001", "nameEn": "Mona Adel", "nameAr": "منى عادل", "hireDate": "2027-01-01", "status": "active", "version": 2,
                           "departmentUnitId": "22222222-2222-2222-2222-222222222222", "departmentPath": "/org/ops", "managerNumber": "E-000" },
                         { "companyCode": "HQ", "number": "E-002", "nameEn": "Omar Said", "nameAr": "عمر سعيد", "hireDate": "2027-02-01", "status": "on-leave", "version": 0 } ],
              "page": 1, "pageSize": 20, "total": 2 }
            """,
        ["/api/erp-hr/contracts/HQ/E-001"] = """
            [ { "companyCode": "HQ", "employeeNumber": "E-001", "sequence": 2, "type": "fixed-term", "startDate": "2027-01-01", "endDate": "2027-12-31", "effectiveEnd": "2027-12-31",
                "jobTitleEn": "Editor", "jobTitleAr": "محرر", "grade": "B", "workingDaysPerWeek": 5, "version": 1 },
              { "companyCode": "HQ", "employeeNumber": "E-001", "sequence": 1, "type": "permanent", "startDate": "2025-01-01", "effectiveEnd": "2026-12-31", "terminatedOn": "2026-12-31",
                "terminationReason": "Moved", "jobTitleEn": "Reporter", "jobTitleAr": "مراسل", "workingDaysPerWeek": 6, "version": 3 } ]
            """,
        ["/api/erp-hr/contracts/HQ/E-001/2"] = """{ "companyCode": "HQ", "employeeNumber": "E-001", "sequence": 2, "type": "fixed-term", "version": 2 }""",
        ["/api/erp-hr/contracts/HQ/E-001/2/terminate"] = """{ "companyCode": "HQ", "employeeNumber": "E-001", "sequence": 2, "type": "fixed-term", "version": 2 }""",
        ["/api/erp-hr/employees/HQ/E-001"] = """{ "companyCode": "HQ", "number": "E-001", "nameEn": "Mona Adel", "nameAr": "منى عادل", "hireDate": "2027-01-01", "status": "active", "version": 3 }""",
        ["/api/erp-hr/leave-setup/HQ/types"] = """
            [ { "companyCode": "HQ", "code": "ANNUAL", "nameEn": "Annual", "nameAr": "سنوية", "isPaid": true, "hasBalance": true, "maxCarryOver": 5,
                "tiers": [ { "fromYearsOfService": 0, "daysPerYear": 15 }, { "fromYearsOfService": 1, "daysPerYear": 21 } ], "isActive": true, "version": 2 },
              { "companyCode": "HQ", "code": "UNPAID", "nameEn": "Unpaid", "nameAr": "بدون أجر", "isPaid": false, "hasBalance": false, "maxCarryOver": 0, "tiers": [], "isActive": true, "version": 0 } ]
            """,
        ["/api/erp-hr/leave-setup/HQ/types/ANNUAL"] = """{ "companyCode": "HQ", "code": "ANNUAL", "nameEn": "Annual", "nameAr": "سنوية", "tiers": [], "version": 3 }""",
        ["/api/erp-hr/leave-setup/HQ/settings"] = """{ "companyCode": "HQ", "daysOff": [ 5 ], "version": 1 }""",
        ["/api/erp-hr/leave-setup/HQ/holidays"] = """[ { "date": "2027-10-06", "nameEn": "Armed Forces Day", "nameAr": "عيد القوات المسلحة" } ]""",
        ["/api/erp-hr/leave-setup/HQ/holidays/2027-10-06"] = """{}""",
        ["/api/erp-hr/leave/HQ/pending"] = """
            [ { "employeeNumber": "E-002", "employeeNameEn": "Omar Said", "employeeNameAr": "عمر سعيد", "sequence": 3, "leaveTypeCode": "ANNUAL",
                "from": "2027-03-07", "to": "2027-03-11", "halfDay": false, "days": 5, "status": "submitted", "version": 1 } ]
            """,
        ["/api/erp-hr/leave/HQ/calendar"] = """
            [ { "employeeNumber": "E-002", "employeeNameEn": "Omar Said", "employeeNameAr": "عمر سعيد", "sequence": 3, "leaveTypeCode": "ANNUAL",
                "from": "2027-03-07", "to": "2027-03-11", "halfDay": false, "days": 5, "status": "approved", "version": 2 } ]
            """,
        ["/api/erp-hr/leave/HQ/E-001/balances"] = """
            [ { "leaveTypeCode": "ANNUAL", "nameEn": "Annual", "nameAr": "سنوية", "year": 2027, "carriedOver": 5, "accrued": 21, "taken": 4, "pending": 2, "remaining": 22 } ]
            """,
        ["/api/erp-hr/leave/HQ/E-001"] = """
            [ { "companyCode": "HQ", "employeeNumber": "E-001", "sequence": 2, "leaveTypeCode": "ANNUAL", "from": "2027-04-04", "to": "2027-04-05", "halfDay": false, "days": 2,
                "status": "draft", "version": 0 },
              { "companyCode": "HQ", "employeeNumber": "E-001", "sequence": 1, "leaveTypeCode": "ANNUAL", "from": "2027-02-07", "to": "2027-02-10", "halfDay": false, "days": 4,
                "status": "approved", "version": 2, "decisionNote": "Enjoy" } ]
            """,
        ["/api/erp-hr/leave/HQ/E-001/2"] = """{ "companyCode": "HQ", "employeeNumber": "E-001", "sequence": 2, "leaveTypeCode": "ANNUAL", "from": "2027-04-04", "to": "2027-04-05", "halfDay": false, "days": 2, "status": "draft", "version": 1 }""",
        ["/api/erp-hr/leave/HQ/E-001/2/submit"] = """{ "companyCode": "HQ", "employeeNumber": "E-001", "sequence": 2, "leaveTypeCode": "ANNUAL", "from": "2027-04-04", "to": "2027-04-05", "halfDay": false, "days": 2, "status": "submitted", "version": 1 }""",
        ["/api/erp-hr/leave/HQ/E-001/1/cancel"] = """{ "companyCode": "HQ", "employeeNumber": "E-001", "sequence": 1, "leaveTypeCode": "ANNUAL", "from": "2027-02-07", "to": "2027-02-10", "halfDay": false, "days": 4, "status": "cancelled", "version": 3 }""",
        ["/api/erp-hr/leave/HQ/E-002/3/approve"] = """{ "companyCode": "HQ", "employeeNumber": "E-002", "sequence": 3, "leaveTypeCode": "ANNUAL", "from": "2027-03-07", "to": "2027-03-11", "halfDay": false, "days": 5, "status": "approved", "version": 2 }""",
        ["/api/erp-hr/leave/HQ/E-002/3/reject"] = """{ "companyCode": "HQ", "employeeNumber": "E-002", "sequence": 3, "leaveTypeCode": "ANNUAL", "from": "2027-03-07", "to": "2027-03-11", "halfDay": false, "days": 5, "status": "rejected", "version": 2 }""",
        ["/api/erp-hr/attendance/HQ/2027/3"] = """
            { "companyCode": "HQ", "year": 2027, "month": 3, "closed": false, "periodVersion": 0,
              "rows": [ { "employeeNumber": "E-001", "employeeNameEn": "Mona Adel", "employeeNameAr": "منى عادل", "daysWorked": 21, "absenceDays": 1, "lateMinutes": 20, "overtimeHours": 4, "unpaidLeaveDays": 4, "version": 2 },
                        { "employeeNumber": "E-002", "employeeNameEn": "Omar Said", "employeeNameAr": "عمر سعيد", "unpaidLeaveDays": 0 } ] }
            """,
        ["/api/erp-hr/attendance/HQ/2027/3/E-001"] = """{ "employeeNumber": "E-001", "employeeNameEn": "Mona Adel", "employeeNameAr": "منى عادل", "unpaidLeaveDays": 0, "version": 3 }""",
        ["/api/erp-hr/attendance/HQ/2027/3/E-002"] = """{ "employeeNumber": "E-002", "employeeNameEn": "Omar Said", "employeeNameAr": "عمر سعيد", "unpaidLeaveDays": 0, "version": 0 }""",
        ["/api/erp-hr/attendance/HQ/2027/3/import"] = """{ "saved": 2 }""",
        ["/api/erp-hr/attendance/HQ/2027/3/close"] = """{ "companyCode": "HQ", "year": 2027, "month": 3, "closed": true, "version": 1 }""",
        ["/api/erp-hr/attendance/HQ/2027/3/reopen"] = """{ "companyCode": "HQ", "year": 2027, "month": 3, "closed": false, "version": 2 }""",
        ["/api/erp-hr/employees/HQ/E-001/status"] = """{ "companyCode": "HQ", "number": "E-001", "nameEn": "Mona Adel", "nameAr": "منى عادل", "hireDate": "2027-01-01", "status": "left", "version": 3 }"""
    };

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.AbsolutePath.TrimEnd('/');
        Calls.Add((request.Method.Method, path));
        LastBody = request.Content is null ? null : request.Content.ReadAsStringAsync(cancellationToken).GetAwaiter().GetResult();
        if (LastBody is not null) BodyOf[path] = LastBody;
        return Task.FromResult(Answers.TryGetValue(path, out var json)
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") }
            : new HttpResponseMessage(HttpStatusCode.NotFound));
    }
}
