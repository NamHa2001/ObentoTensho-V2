using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ObentoTensho.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class GameTickets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Nickname",
                table: "Users",
                type: "nvarchar(20)",
                nullable: true,
                collation: "Latin1_General_100_CI_AS");

            migrationBuilder.AddColumn<DateTime>(
                name: "NicknameChangedAtUtc",
                table: "Users",
                type: "datetime2(3)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TicketLedger",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Delta = table.Column<int>(type: "int", nullable: false),
                    Type = table.Column<byte>(type: "tinyint", nullable: false),
                    ReferenceId = table.Column<string>(type: "varchar(100)", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(300)", nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TicketLedger", x => x.Id);
                    table.CheckConstraint("CK_TicketLedger_Delta", "[Delta] <> 0");
                    table.CheckConstraint("CK_TicketLedger_Type", "[Type] BETWEEN 0 AND 9");
                    table.ForeignKey(
                        name: "FK_TicketLedger_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "TicketLots",
                columns: table => new
                {
                    LedgerId = table.Column<long>(type: "bigint", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RemainingCount = table.Column<int>(type: "int", nullable: false),
                    ExpiresAtUtc = table.Column<DateTime>(type: "datetime2(3)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TicketLots", x => x.LedgerId);
                    table.CheckConstraint("CK_TicketLots_RemainingCount", "[RemainingCount] >= 0");
                    table.ForeignKey(
                        name: "FK_TicketLots_TicketLedger_LedgerId",
                        column: x => x.LedgerId,
                        principalTable: "TicketLedger",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_TicketLots_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_Users_Nickname",
                table: "Users",
                column: "Nickname",
                unique: true,
                filter: "[Nickname] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_TicketLedger_UserId_Id",
                table: "TicketLedger",
                columns: new[] { "UserId", "Id" });

            migrationBuilder.CreateIndex(
                name: "IX_TicketLedger_UserId_Type_ReferenceId",
                table: "TicketLedger",
                columns: new[] { "UserId", "Type", "ReferenceId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TicketLots_ExpiresAtUtc",
                table: "TicketLots",
                column: "ExpiresAtUtc",
                filter: "[RemainingCount] > 0");

            migrationBuilder.CreateIndex(
                name: "IX_TicketLots_UserId_ExpiresAtUtc",
                table: "TicketLots",
                columns: new[] { "UserId", "ExpiresAtUtc" },
                filter: "[RemainingCount] > 0");

            // BR-GAM-01: sổ cái vé chỉ thêm — tài khoản ứng dụng không sửa/xóa được
            migrationBuilder.Sql("DENY UPDATE, DELETE ON OBJECT::dbo.TicketLedger TO [ot_app_runtime];");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TicketLots");

            migrationBuilder.DropTable(
                name: "TicketLedger");

            migrationBuilder.DropIndex(
                name: "IX_Users_Nickname",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "Nickname",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "NicknameChangedAtUtc",
                table: "Users");
        }
    }
}
