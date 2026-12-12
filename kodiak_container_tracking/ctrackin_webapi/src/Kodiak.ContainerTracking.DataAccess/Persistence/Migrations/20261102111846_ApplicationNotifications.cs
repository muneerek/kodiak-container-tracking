using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Kodiak.ContainerTracking.DataAccess.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ApplicationNotifications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "applicationNotification",
                schema: "ctracking",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    recipientUserId = table.Column<int>(type: "integer", nullable: false),
                    containerId = table.Column<int>(type: "integer", nullable: false),
                    eventKey = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    kind = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    title = table.Column<string>(type: "character varying(180)", maxLength: 180, nullable: false),
                    message = table.Column<string>(type: "character varying(1600)", maxLength: 1600, nullable: false),
                    containerCode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    createdOn = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    readOn = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_applicationNotification", x => x.id);
                    table.ForeignKey(
                        name: "FK_applicationNotification_applicationUser_recipientUserId",
                        column: x => x.recipientUserId,
                        principalSchema: "ctracking",
                        principalTable: "applicationUser",
                        principalColumn: "appUserId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_applicationNotification_containerRegistration_containerId",
                        column: x => x.containerId,
                        principalSchema: "ctracking",
                        principalTable: "containerRegistration",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_applicationNotification_containerId",
                schema: "ctracking",
                table: "applicationNotification",
                column: "containerId");

            migrationBuilder.CreateIndex(
                name: "IX_applicationNotification_recipientUserId_eventKey",
                schema: "ctracking",
                table: "applicationNotification",
                columns: new[] { "recipientUserId", "eventKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_applicationNotification_recipientUserId_id",
                schema: "ctracking",
                table: "applicationNotification",
                columns: new[] { "recipientUserId", "id" });

            migrationBuilder.CreateIndex(
                name: "IX_applicationNotification_recipientUserId_readOn",
                schema: "ctracking",
                table: "applicationNotification",
                columns: new[] { "recipientUserId", "readOn" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "applicationNotification",
                schema: "ctracking");
        }
    }
}
