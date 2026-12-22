using System;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace ModularBlazor.Module.ERP.HR.Infrastructure.Data.Migrations.MySql
{
    /// <inheritdoc />
    public partial class Attendance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "erp_hr_attendance_periods",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    TenantId = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    Year = table.Column<int>(type: "int", nullable: false),
                    Month = table.Column<int>(type: "int", nullable: false),
                    IsClosed = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    ClosedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    ClosedBy = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: true),
                    Version = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_hr_attendance_periods", x => x.Id);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "erp_hr_attendance_records",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    TenantId = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    EmployeeNumber = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false),
                    Year = table.Column<int>(type: "int", nullable: false),
                    Month = table.Column<int>(type: "int", nullable: false),
                    DaysWorked = table.Column<decimal>(type: "decimal(5,1)", precision: 5, scale: 1, nullable: false),
                    AbsenceDays = table.Column<decimal>(type: "decimal(5,1)", precision: 5, scale: 1, nullable: false),
                    LateMinutes = table.Column<int>(type: "int", nullable: false),
                    OvertimeHours = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false),
                    Note = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true),
                    Version = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_hr_attendance_records", x => x.Id);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_erp_hr_attendance_periods_TenantId",
                table: "erp_hr_attendance_periods",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_hr_attendance_periods_TenantId_CompanyCode_Year_Month",
                table: "erp_hr_attendance_periods",
                columns: new[] { "TenantId", "CompanyCode", "Year", "Month" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_erp_hr_attendance_records_TenantId",
                table: "erp_hr_attendance_records",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_hr_attendance_records_TenantId_CompanyCode_Year_Month_Em~",
                table: "erp_hr_attendance_records",
                columns: new[] { "TenantId", "CompanyCode", "Year", "Month", "EmployeeNumber" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "erp_hr_attendance_periods");

            migrationBuilder.DropTable(
                name: "erp_hr_attendance_records");
        }
    }
}
