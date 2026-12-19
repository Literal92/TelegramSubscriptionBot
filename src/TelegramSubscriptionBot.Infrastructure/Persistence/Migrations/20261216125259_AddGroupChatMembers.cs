using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TelegramSubscriptionBot.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddGroupChatMembers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "group_chat_members",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    GroupId = table.Column<Guid>(type: "uuid", nullable: false),
                    TelegramUserId = table.Column<long>(type: "bigint", nullable: false),
                    Username = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    FirstName = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    LastName = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    TelegramStatus = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    IsBot = table.Column<bool>(type: "boolean", nullable: false),
                    IsPresent = table.Column<bool>(type: "boolean", nullable: false),
                    FirstSeenAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    LastSeenAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_group_chat_members", x => x.Id);
                    table.ForeignKey(
                        name: "FK_group_chat_members_managed_groups_GroupId",
                        column: x => x.GroupId,
                        principalTable: "managed_groups",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_group_chat_members_GroupId_IsPresent",
                table: "group_chat_members",
                columns: new[] { "GroupId", "IsPresent" });

            migrationBuilder.CreateIndex(
                name: "IX_group_chat_members_GroupId_TelegramUserId",
                table: "group_chat_members",
                columns: new[] { "GroupId", "TelegramUserId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "group_chat_members");
        }
    }
}
