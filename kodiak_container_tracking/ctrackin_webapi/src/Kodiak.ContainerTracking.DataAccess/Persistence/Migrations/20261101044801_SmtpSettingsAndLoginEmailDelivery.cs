using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kodiak.ContainerTracking.DataAccess.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SmtpSettingsAndLoginEmailDelivery : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "consigneeLoginEmail",
                schema: "ctracking",
                columns: table => new
                {
                    appUserId = table.Column<int>(type: "integer", nullable: false),
                    accountVersion = table.Column<long>(type: "bigint", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    message = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    protectedPassword = table.Column<string>(type: "text", nullable: true),
                    attempts = table.Column<int>(type: "integer", nullable: false),
                    createdOn = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    lastAttemptOn = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    sentOn = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    leaseUntil = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    version = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_consigneeLoginEmail", x => x.appUserId);
                    table.ForeignKey(
                        name: "FK_consigneeLoginEmail_applicationUser_appUserId",
                        column: x => x.appUserId,
                        principalSchema: "ctracking",
                        principalTable: "applicationUser",
                        principalColumn: "appUserId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "smtpEmailConfiguration",
                schema: "ctracking",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false),
                    enabled = table.Column<bool>(type: "boolean", nullable: false),
                    host = table.Column<string>(type: "character varying(253)", maxLength: 253, nullable: false),
                    port = table.Column<int>(type: "integer", nullable: false),
                    security = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    userName = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    protectedPassword = table.Column<string>(type: "text", nullable: true),
                    fromAddress = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    fromName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    applicationUrl = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    version = table.Column<long>(type: "bigint", nullable: false),
                    updatedOn = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updatedBy = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_smtpEmailConfiguration", x => x.id);
                    table.CheckConstraint("ck_smtp_singleton", "\"id\" = 1");
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "consigneeLoginEmail",
                schema: "ctracking");

            migrationBuilder.DropTable(
                name: "smtpEmailConfiguration",
                schema: "ctracking");
        }
    }
}
