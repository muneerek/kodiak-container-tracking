using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kodiak.ContainerTracking.DataAccess.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class EmployeeUserTypeAndAccess : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_user_type",
                schema: "ctracking",
                table: "applicationUser");

            migrationBuilder.AddCheckConstraint(
                name: "ck_user_type",
                schema: "ctracking",
                table: "applicationUser",
                sql: "\"userType\" IN (0, 1, 2, 3, 4)");
            migrationBuilder.Sql("""
                WITH migrated AS (
                    UPDATE ctracking."applicationUser" u
                    SET "userType" = 4, "version" = u."version" + 1
                    WHERE u."userType" = 0 AND EXISTS (
                        SELECT 1 FROM ctracking."employeeDetails" e WHERE e."employeeId" = u."linkedUniqueId")
                    RETURNING u."appUserId", u."version"
                )
                UPDATE ctracking."consigneeLoginEmail" email
                SET "accountVersion" = migrated."version", "version" = email."version" + 1
                FROM migrated WHERE email."appUserId" = migrated."appUserId"
                  AND email."accountVersion" = migrated."version" - 1 AND email."status" IN ('Pending','Failed');
                """);

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE ctracking.\"applicationUser\" SET \"userType\" = 0, \"version\" = \"version\" + 1 WHERE \"userType\" = 4;");
            migrationBuilder.DropCheckConstraint(
                name: "ck_user_type",
                schema: "ctracking",
                table: "applicationUser");

            migrationBuilder.AddCheckConstraint(
                name: "ck_user_type",
                schema: "ctracking",
                table: "applicationUser",
                sql: "\"userType\" IN (0, 1, 2, 3)");
        }
    }
}
