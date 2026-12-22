using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModularBlazor.Module.ERP.HR.Infrastructure.Data.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class Leave : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "holidays",
                schema: "erp_hr",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    NameEn = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_holidays", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "leave_requests",
                schema: "erp_hr",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    EmployeeNumber = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Sequence = table.Column<int>(type: "int", nullable: false),
                    LeaveTypeCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    From = table.Column<DateOnly>(type: "date", nullable: false),
                    To = table.Column<DateOnly>(type: "date", nullable: false),
                    HalfDay = table.Column<bool>(type: "bit", nullable: false),
                    Days = table.Column<decimal>(type: "decimal(6,1)", precision: 6, scale: 1, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    SubmittedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    DecidedBy = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    DecidedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                    DecisionNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Version = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_leave_requests", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "leave_settings",
                schema: "erp_hr",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    DaysOffText = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_leave_settings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "leave_types",
                schema: "erp_hr",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    TenantId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Code = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    NameEn = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    IsPaid = table.Column<bool>(type: "bit", nullable: false),
                    HasBalance = table.Column<bool>(type: "bit", nullable: false),
                    MaxCarryOver = table.Column<decimal>(type: "decimal(6,1)", precision: 6, scale: 1, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_leave_types", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "leave_type_tiers",
                schema: "erp_hr",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FromYearsOfService = table.Column<int>(type: "int", nullable: false),
                    DaysPerYear = table.Column<decimal>(type: "decimal(6,1)", precision: 6, scale: 1, nullable: false),
                    LeaveTypeId = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_leave_type_tiers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_leave_type_tiers_leave_types_LeaveTypeId",
                        column: x => x.LeaveTypeId,
                        principalSchema: "erp_hr",
                        principalTable: "leave_types",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_holidays_TenantId",
                schema: "erp_hr",
                table: "holidays",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_holidays_TenantId_CompanyCode_Date",
                schema: "erp_hr",
                table: "holidays",
                columns: new[] { "TenantId", "CompanyCode", "Date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_leave_requests_TenantId",
                schema: "erp_hr",
                table: "leave_requests",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_leave_requests_TenantId_CompanyCode_EmployeeNumber_Sequence",
                schema: "erp_hr",
                table: "leave_requests",
                columns: new[] { "TenantId", "CompanyCode", "EmployeeNumber", "Sequence" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_leave_requests_TenantId_CompanyCode_Status_From",
                schema: "erp_hr",
                table: "leave_requests",
                columns: new[] { "TenantId", "CompanyCode", "Status", "From" });

            migrationBuilder.CreateIndex(
                name: "IX_leave_settings_TenantId",
                schema: "erp_hr",
                table: "leave_settings",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_leave_settings_TenantId_CompanyCode",
                schema: "erp_hr",
                table: "leave_settings",
                columns: new[] { "TenantId", "CompanyCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_leave_type_tiers_LeaveTypeId",
                schema: "erp_hr",
                table: "leave_type_tiers",
                column: "LeaveTypeId");

            migrationBuilder.CreateIndex(
                name: "IX_leave_types_TenantId",
                schema: "erp_hr",
                table: "leave_types",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_leave_types_TenantId_CompanyCode_Code",
                schema: "erp_hr",
                table: "leave_types",
                columns: new[] { "TenantId", "CompanyCode", "Code" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "holidays",
                schema: "erp_hr");

            migrationBuilder.DropTable(
                name: "leave_requests",
                schema: "erp_hr");

            migrationBuilder.DropTable(
                name: "leave_settings",
                schema: "erp_hr");

            migrationBuilder.DropTable(
                name: "leave_type_tiers",
                schema: "erp_hr");

            migrationBuilder.DropTable(
                name: "leave_types",
                schema: "erp_hr");
        }
    }
}
