using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cerebroid.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class BatchMemberEndsAt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "EndsAt",
                table: "ScheduledMembershipBatchMembers",
                type: "INTEGER",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EndsAt",
                table: "ScheduledMembershipBatchMembers");
        }
    }
}
