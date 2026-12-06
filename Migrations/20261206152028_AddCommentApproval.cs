using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SonGun.Migrations
{
    /// <inheritdoc />
    public partial class AddCommentApproval : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "OnaylandiMi",
                table: "Yorumlar",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "OnaylandiMi",
                table: "Yorumlar");
        }
    }
}
