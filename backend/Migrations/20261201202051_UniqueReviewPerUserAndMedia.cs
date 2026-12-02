using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Palette.Api.Migrations
{
    /// <inheritdoc />
    public partial class UniqueReviewPerUserAndMedia : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_REVIEWS_UserId",
                table: "REVIEWS");

            migrationBuilder.CreateIndex(
                name: "IX_REVIEWS_UserId_MediaId",
                table: "REVIEWS",
                columns: new[] { "UserId", "MediaId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_REVIEWS_UserId_MediaId",
                table: "REVIEWS");

            migrationBuilder.CreateIndex(
                name: "IX_REVIEWS_UserId",
                table: "REVIEWS",
                column: "UserId");
        }
    }
}
