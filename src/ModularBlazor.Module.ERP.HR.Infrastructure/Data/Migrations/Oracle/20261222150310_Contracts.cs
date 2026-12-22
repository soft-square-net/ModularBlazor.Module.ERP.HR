using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ModularBlazor.Module.ERP.HR.Infrastructure.Data.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Contracts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "erp_hr_contracts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
                    TenantId = table.Column<string>(type: "NVARCHAR2(64)", maxLength: 64, nullable: false),
                    CompanyCode = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    EmployeeNumber = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    Sequence = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    Type = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    StartDate = table.Column<string>(type: "NVARCHAR2(10)", nullable: false),
                    EndDate = table.Column<string>(type: "NVARCHAR2(10)", nullable: true),
                    ProbationMonths = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    JobTitleEn = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    JobTitleAr = table.Column<string>(type: "NVARCHAR2(200)", maxLength: 200, nullable: false),
                    Grade = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: true),
                    WorkingDaysPerWeek = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TerminatedOn = table.Column<string>(type: "NVARCHAR2(10)", nullable: true),
                    TerminationReason = table.Column<string>(type: "NVARCHAR2(500)", maxLength: 500, nullable: true),
                    Version = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_erp_hr_contracts", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_erp_hr_contracts_TenantId",
                table: "erp_hr_contracts",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_erp_hr_contracts_TenantId_CompanyCode_EmployeeNumber_Sequence",
                table: "erp_hr_contracts",
                columns: new[] { "TenantId", "CompanyCode", "EmployeeNumber", "Sequence" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "erp_hr_contracts");
        }
    }
}
