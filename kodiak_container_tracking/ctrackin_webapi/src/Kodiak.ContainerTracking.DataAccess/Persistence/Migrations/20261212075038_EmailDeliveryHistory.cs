using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Kodiak.ContainerTracking.DataAccess.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class EmailDeliveryHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "emailHistory",
                schema: "ctracking",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    appUserId = table.Column<int>(type: "integer", nullable: false),
                    accountVersion = table.Column<long>(type: "bigint", nullable: false),
                    partyId = table.Column<int>(type: "integer", nullable: false),
                    partyType = table.Column<int>(type: "integer", nullable: false),
                    recipient = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    recipientName = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    subject = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    message = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    createdOn = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    completedOn = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_emailHistory", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_emailHistory_appUserId_accountVersion",
                schema: "ctracking",
                table: "emailHistory",
                columns: new[] { "appUserId", "accountVersion" });

            migrationBuilder.CreateIndex(
                name: "IX_emailHistory_createdOn",
                schema: "ctracking",
                table: "emailHistory",
                column: "createdOn");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "emailHistory",
                schema: "ctracking");
        }
    }
}
