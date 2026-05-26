using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cerebroid.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class ScheduleBatches : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ScheduledMembershipBatches",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    GroupId = table.Column<Guid>(type: "TEXT", nullable: false),
                    SourceGroupId = table.Column<Guid>(type: "TEXT", nullable: true),
                    StartsAt = table.Column<long>(type: "INTEGER", nullable: false),
                    EndsAt = table.Column<long>(type: "INTEGER", nullable: false),
                    Status = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    CreatedAt = table.Column<long>(type: "INTEGER", nullable: false),
                    StartedAt = table.Column<long>(type: "INTEGER", nullable: true),
                    CompletedAt = table.Column<long>(type: "INTEGER", nullable: true),
                    LastError = table.Column<string>(type: "TEXT", maxLength: 2048, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScheduledMembershipBatches", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ScheduledMembershipBatchMembers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    BatchId = table.Column<Guid>(type: "TEXT", nullable: false),
                    UserId = table.Column<Guid>(type: "TEXT", nullable: false),
                    UserDisplayName = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    UserPrincipalName = table.Column<string>(type: "TEXT", maxLength: 256, nullable: true),
                    Status = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    AddedAt = table.Column<long>(type: "INTEGER", nullable: true),
                    RemovedAt = table.Column<long>(type: "INTEGER", nullable: true),
                    LastError = table.Column<string>(type: "TEXT", maxLength: 2048, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScheduledMembershipBatchMembers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ScheduledMembershipBatchMembers_ScheduledMembershipBatches_BatchId",
                        column: x => x.BatchId,
                        principalTable: "ScheduledMembershipBatches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledMembershipBatches_GroupId",
                table: "ScheduledMembershipBatches",
                column: "GroupId");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledMembershipBatches_Status",
                table: "ScheduledMembershipBatches",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledMembershipBatchMembers_BatchId_UserId",
                table: "ScheduledMembershipBatchMembers",
                columns: new[] { "BatchId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledMembershipBatchMembers_Status",
                table: "ScheduledMembershipBatchMembers",
                column: "Status");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ScheduledMembershipBatchMembers");

            migrationBuilder.DropTable(
                name: "ScheduledMembershipBatches");
        }
    }
}
