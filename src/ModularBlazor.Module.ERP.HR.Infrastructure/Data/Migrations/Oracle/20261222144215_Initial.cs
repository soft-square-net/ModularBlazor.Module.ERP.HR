using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModularBlazor.Module.ERP.HR.Infrastructure.Data.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "erp_hr_companies",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    Code = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    NameEn = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    BaseCurrency = table.Column<string>(type: "NVARCHAR2(3)", maxLength: 3, nullable: false),
                    IsActive = table.Column<bool>(type: "BOOLEAN", nullable: false),
                    SourceVersion = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_hr_companies", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "erp_hr_employees",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    Number = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    NameEn = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    NameAr = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    NationalId = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: true),
                    BirthDate = table.Column<string>(type: "NVARCHAR2(10)", nullable: true),
                    HireDate = table.Column<string>(type: "NVARCHAR2(10)", nullable: false),
                    Email = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: true),
                    Phone = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: true),
                    Status = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    LeftOn = table.Column<string>(type: "NVARCHAR2(10)", nullable: true),
                    LeftReason = table.Column<string>(type: "NVARCHAR2(500)", maxLength: 500, nullable: true),
                    DepartmentUnitId = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DepartmentPath = table.Column<string>(type: "NVARCHAR2(1024)", maxLength: 1024, nullable: true),
                    PersonUserId = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: true),
                    ManagerNumber = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: true),
                    Version = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_hr_employees", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "erp_hr_integration_inbox",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    Type = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    Source = table.Column<string>(type: "NVARCHAR2(100)", maxLength: 100, nullable: false),
                    ProcessedAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_hr_integration_inbox", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "erp_hr_integration_outbox",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    Type = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    Envelope = table.Column<string>(type: "NVARCHAR2(2000)", nullable: false),
                    OccurredAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: false),
                    SentAt = table.Column<DateTimeOffset>(type: "TIMESTAMP(7) WITH TIME ZONE", nullable: true),
                    Attempts = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LastError = table.Column<string>(type: "NVARCHAR2(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_hr_integration_outbox", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_erp_hr_companies_TenantId",
                table: "erp_hr_companies",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_hr_companies_TenantId_Code",
                table: "erp_hr_companies",
                columns: new[] { "TenantId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_erp_hr_employees_TenantId",
                table: "erp_hr_employees",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_hr_employees_TenantId_CompanyCode_Number",
                table: "erp_hr_employees",
                columns: new[] { "TenantId", "CompanyCode", "Number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_erp_hr_employees_TenantId_CompanyCode_PersonUserId",
                table: "erp_hr_employees",
                columns: new[] { "TenantId", "CompanyCode", "PersonUserId" },
                unique: true,
                filter: "\"PersonUserId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_erp_hr_employees_TenantId_DepartmentPath",
                table: "erp_hr_employees",
                columns: new[] { "TenantId", "DepartmentPath" });

            migrationBuilder.CreateIndex(
                name: "IX_erp_hr_integration_inbox_ProcessedAt",
                table: "erp_hr_integration_inbox",
                column: "ProcessedAt");

            migrationBuilder.CreateIndex(
                name: "IX_erp_hr_integration_outbox_SentAt_OccurredAt",
                table: "erp_hr_integration_outbox",
                columns: new[] { "SentAt", "OccurredAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "erp_hr_companies");

            migrationBuilder.DropTable(
                name: "erp_hr_employees");

            migrationBuilder.DropTable(
                name: "erp_hr_integration_inbox");

            migrationBuilder.DropTable(
                name: "erp_hr_integration_outbox");
        }
    }
}
