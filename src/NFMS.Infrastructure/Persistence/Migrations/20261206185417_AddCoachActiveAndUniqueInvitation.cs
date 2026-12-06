using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NFMS.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddCoachActiveAndUniqueInvitation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "Coaches",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_Matches_InvitationId",
                table: "Matches",
                column: "InvitationId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Matches_InvitationId",
                table: "Matches");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "Coaches");
        }
    }
}
