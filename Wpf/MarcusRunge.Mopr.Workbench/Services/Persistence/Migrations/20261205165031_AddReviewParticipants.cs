using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MarcusRunge.Mopr.Workbench.Services.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261205165031_AddReviewParticipants : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ReviewParticipants",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                AddedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                AddedByUserId = table.Column<int>(type: "int", nullable: false),
                EntityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                IncludeInMyReviews = table.Column<bool>(type: "bit", nullable: false),
                Role = table.Column<int>(type: "int", nullable: false),
                ReviewThreadId = table.Column<int>(type: "int", nullable: false),
                UserId = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ReviewParticipants", x => x.Id);
                table.ForeignKey(
                    name: "FK_ReviewParticipants_ReviewThreads_ReviewThreadId",
                    column: x => x.ReviewThreadId,
                    principalTable: "ReviewThreads",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_ReviewParticipants_Users_AddedByUserId",
                    column: x => x.AddedByUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ReviewParticipants_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ReviewParticipants_AddedByUserId",
            table: "ReviewParticipants",
            column: "AddedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_ReviewParticipants_EntityId",
            table: "ReviewParticipants",
            column: "EntityId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ReviewParticipants_ReviewThreadId_UserId",
            table: "ReviewParticipants",
            columns: new[] { "ReviewThreadId", "UserId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ReviewParticipants_UserId_IncludeInMyReviews",
            table: "ReviewParticipants",
            columns: new[] { "UserId", "IncludeInMyReviews" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ReviewParticipants");
    }
}
