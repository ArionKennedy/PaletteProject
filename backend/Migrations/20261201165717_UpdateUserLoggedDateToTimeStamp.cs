using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Palette.Api.Migrations
{
    /// <inheritdoc />
    public partial class UpdateUserLoggedDateToTimeStamp : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "LoggedDate",
                table: "USER_MEDIA_LOGS",
                newName: "LoggedAt");

            migrationBuilder.Sql("""
                ALTER TABLE "USER_MEDIA_LOGS"
                ALTER COLUMN "LoggedAt" TYPE timestamp with time zone
                USING ("LoggedAt"::timestamp AT TIME ZONE 'UTC');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                ALTER TABLE "USER_MEDIA_LOGS"
                ALTER COLUMN "LoggedAt" TYPE date
                USING (("LoggedAt" AT TIME ZONE 'UTC')::date);
                """);

            migrationBuilder.RenameColumn(
                name: "LoggedAt",
                table: "USER_MEDIA_LOGS",
                newName: "LoggedDate");
        }
    }
}
