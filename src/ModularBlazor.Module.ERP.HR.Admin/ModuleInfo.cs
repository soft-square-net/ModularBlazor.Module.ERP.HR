using soft.square.net.ModularBlazor.Abstractions;
using soft.square.net.ModularBlazor.Abstractions.Shell;

// Default settings of this client module: read by the WebApi's client-modules core module when the file is uploaded.
// Open to every signed-in user: what each one may do is decided by the API (erp-hr.* permissions in the user's
// tenant), and the page shows its answer.
[assembly: ClientModule(Name = "HR", Layout = "default", RoutePrefixes = new[] { "erp-hr" },
    Dependencies = new[] { "ModularBlazor.Module.ERP.HR.Client" }, Styles = new[] { "erp-hr.css" })]

// Its group in the main menu. The title is English; i18n/ar.json translates it.
[assembly: MenuGroup("hr", "Human resources", Icon = "users", Order = 56)]
[assembly: MenuLink("erp-hr-employees", "Employees", "erp-hr", Parent = "hr", Order = 0)]
[assembly: MenuLink("erp-hr-leave", "Leave", "erp-hr/leave", Parent = "hr", Order = 1)]
[assembly: MenuLink("erp-hr-leave-setup", "Leave setup", "erp-hr/leave-setup", Parent = "hr", Order = 2)]
[assembly: MenuLink("erp-hr-attendance", "Attendance", "erp-hr/attendance", Parent = "hr", Order = 3)]
