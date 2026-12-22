using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModularBlazor.Module.ERP.HR.Infrastructure.Data.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Leave : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "erp_hr_holidays",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    Date = table.Column<string>(type: "NVARCHAR2(10)", nullable: false),
                    NameEn = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_hr_holidays", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "erp_hr_leave_requests",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    EmployeeNumber = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    Sequence = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LeaveTypeCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    From = table.Column<string>(type: "NVARCHAR2(10)", nullable: false),
                    To = table.Column<string>(type: "NVARCHAR2(10)", nullable: false),
                    HalfDay = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    Days = table.Column<decimal>(type: "DECIMAL(6,1)", precision: 6, scale: 1, nullable: false),
                    Reason = table.Column<string>(type: "NVARCHAR2(500)", maxLength: 500, nullable: true),
                    Status = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    SubmittedAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    DecidedBy = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: true),
                    DecidedAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    DecisionNote = table.Column<string>(type: "NVARCHAR2(500)", maxLength: 500, nullable: true),
                    Version = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_hr_leave_requests", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "erp_hr_leave_settings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    DaysOffText = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    Version = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_hr_leave_settings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "erp_hr_leave_types",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    Code = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    NameEn = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    IsPaid = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    HasBalance = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    MaxCarryOver = table.Column<decimal>(type: "DECIMAL(6,1)", precision: 6, scale: 1, nullable: false),
                    IsActive = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    Version = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_hr_leave_types", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "leave_type_tiers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    FromYearsOfService = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    DaysPerYear = table.Column<decimal>(type: "DECIMAL(6,1)", precision: 6, scale: 1, nullable: false),
                    LeaveTypeId = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_leave_type_tiers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_leave_type_tiers_erp_hr_leave_types_LeaveTypeId",
                        column: x => x.LeaveTypeId,
                        principalTable: "erp_hr_leave_types",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_erp_hr_holidays_TenantId",
                table: "erp_hr_holidays",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_hr_holidays_TenantId_CompanyCode_Date",
                table: "erp_hr_holidays",
                columns: new[] { "TenantId", "CompanyCode", "Date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_erp_hr_leave_requests_TenantId",
                table: "erp_hr_leave_requests",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_hr_leave_requests_TenantId_CompanyCode_EmployeeNumber_Sequence",
                table: "erp_hr_leave_requests",
                columns: new[] { "TenantId", "CompanyCode", "EmployeeNumber", "Sequence" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_erp_hr_leave_requests_TenantId_CompanyCode_Status_From",
                table: "erp_hr_leave_requests",
                columns: new[] { "TenantId", "CompanyCode", "Status", "From" });

            migrationBuilder.CreateIndex(
                name: "IX_erp_hr_leave_settings_TenantId",
                table: "erp_hr_leave_settings",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_hr_leave_settings_TenantId_CompanyCode",
                table: "erp_hr_leave_settings",
                columns: new[] { "TenantId", "CompanyCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_erp_hr_leave_types_TenantId",
                table: "erp_hr_leave_types",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_hr_leave_types_TenantId_CompanyCode_Code",
                table: "erp_hr_leave_types",
                columns: new[] { "TenantId", "CompanyCode", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_leave_type_tiers_LeaveTypeId",
                table: "leave_type_tiers",
                column: "LeaveTypeId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "erp_hr_holidays");

            migrationBuilder.DropTable(
                name: "erp_hr_leave_requests");

            migrationBuilder.DropTable(
                name: "erp_hr_leave_settings");

            migrationBuilder.DropTable(
                name: "leave_type_tiers");

            migrationBuilder.DropTable(
                name: "erp_hr_leave_types");
        }
    }
}
