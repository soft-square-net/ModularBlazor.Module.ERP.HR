using System;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace ModularBlazor.Module.ERP.HR.Infrastructure.Data.Migrations.MySql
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
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    TenantId = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    NameEn = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_hr_holidays", x => x.Id);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "erp_hr_leave_requests",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    TenantId = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    EmployeeNumber = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    Sequence = table.Column<int>(type: "int", nullable: false),
                    LeaveTypeCode = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    From = table.Column<DateOnly>(type: "date", nullable: false),
                    To = table.Column<DateOnly>(type: "date", nullable: false),
                    HalfDay = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    Days = table.Column<decimal>(type: "decimal(6,1)", precision: 6, scale: 1, nullable: false),
                    Reason = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true),
                    Status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    SubmittedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    DecidedBy = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true),
                    DecidedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    DecisionNote = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true),
                    Version = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_hr_leave_requests", x => x.Id);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "erp_hr_leave_settings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    TenantId = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    DaysOffText = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_hr_leave_settings", x => x.Id);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "erp_hr_leave_types",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    TenantId = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    Code = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    NameEn = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false),
                    IsPaid = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    HasBalance = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    MaxCarryOver = table.Column<decimal>(type: "decimal(6,1)", precision: 6, scale: 1, nullable: false),
                    IsActive = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    Version = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_hr_leave_types", x => x.Id);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "leave_type_tiers",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    FromYearsOfService = table.Column<int>(type: "int", nullable: false),
                    DaysPerYear = table.Column<decimal>(type: "decimal(6,1)", precision: 6, scale: 1, nullable: false),
                    LeaveTypeId = table.Column<int>(type: "int", nullable: false)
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
                })
                .Annotation("MySQL:Charset", "utf8mb4");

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
                name: "IX_erp_hr_leave_requests_TenantId_CompanyCode_EmployeeNumber_Se~",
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
