using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MarcusRunge.Mopr.Workbench.Services.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261204222942_AddReviewPersistence : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ReviewThreads",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                EntityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                SubjectType = table.Column<int>(type: "int", nullable: false),
                SubjectEntityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                StudyInstanceUid = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                SeriesInstanceUid = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                SopInstanceUid = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                FrameIndex = table.Column<int>(type: "int", nullable: false),
                SubjectDisplayTextSnapshot = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                State = table.Column<int>(type: "int", nullable: false),
                Priority = table.Column<int>(type: "int", nullable: false),
                CreatedByUserId = table.Column<int>(type: "int", nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                AssignedToUserId = table.Column<int>(type: "int", nullable: true),
                ResponseRequiredFromUserId = table.Column<int>(type: "int", nullable: true),
                ResponseDueAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                ResolvedByUserId = table.Column<int>(type: "int", nullable: true),
                ResolvedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                ClosedByUserId = table.Column<int>(type: "int", nullable: true),
                ClosedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                Version = table.Column<int>(type: "int", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ReviewThreads", x => x.Id);
                table.ForeignKey(
                    name: "FK_ReviewThreads_Users_AssignedToUserId",
                    column: x => x.AssignedToUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ReviewThreads_Users_ClosedByUserId",
                    column: x => x.ClosedByUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ReviewThreads_Users_CreatedByUserId",
                    column: x => x.CreatedByUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ReviewThreads_Users_ResolvedByUserId",
                    column: x => x.ResolvedByUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_ReviewThreads_Users_ResponseRequiredFromUserId",
                    column: x => x.ResponseRequiredFromUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ReviewComments",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                EntityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ReviewThreadId = table.Column<int>(type: "int", nullable: false),
                AuthorUserId = table.Column<int>(type: "int", nullable: false),
                CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                Text = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ReviewComments", x => x.Id);
                table.ForeignKey(
                    name: "FK_ReviewComments_ReviewThreads_ReviewThreadId",
                    column: x => x.ReviewThreadId,
                    principalTable: "ReviewThreads",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_ReviewComments_Users_AuthorUserId",
                    column: x => x.AuthorUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ReviewEvents",
            columns: table => new
            {
                Id = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                EntityId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ReviewThreadId = table.Column<int>(type: "int", nullable: false),
                ActorUserId = table.Column<int>(type: "int", nullable: false),
                OccurredAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                EventType = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                DataJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ReviewEvents", x => x.Id);
                table.ForeignKey(
                    name: "FK_ReviewEvents_ReviewThreads_ReviewThreadId",
                    column: x => x.ReviewThreadId,
                    principalTable: "ReviewThreads",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_ReviewEvents_Users_ActorUserId",
                    column: x => x.ActorUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_ReviewComments_AuthorUserId",
            table: "ReviewComments",
            column: "AuthorUserId");

        migrationBuilder.CreateIndex(
            name: "IX_ReviewComments_EntityId",
            table: "ReviewComments",
            column: "EntityId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ReviewComments_ReviewThreadId",
            table: "ReviewComments",
            column: "ReviewThreadId");

        migrationBuilder.CreateIndex(
            name: "IX_ReviewEvents_ActorUserId",
            table: "ReviewEvents",
            column: "ActorUserId");

        migrationBuilder.CreateIndex(
            name: "IX_ReviewEvents_EntityId",
            table: "ReviewEvents",
            column: "EntityId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ReviewEvents_ReviewThreadId",
            table: "ReviewEvents",
            column: "ReviewThreadId");

        migrationBuilder.CreateIndex(
            name: "IX_ReviewThreads_AssignedToUserId",
            table: "ReviewThreads",
            column: "AssignedToUserId");

        migrationBuilder.CreateIndex(
            name: "IX_ReviewThreads_ClosedByUserId",
            table: "ReviewThreads",
            column: "ClosedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_ReviewThreads_CreatedByUserId",
            table: "ReviewThreads",
            column: "CreatedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_ReviewThreads_EntityId",
            table: "ReviewThreads",
            column: "EntityId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_ReviewThreads_ResolvedByUserId",
            table: "ReviewThreads",
            column: "ResolvedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_ReviewThreads_ResponseRequiredFromUserId_State",
            table: "ReviewThreads",
            columns: new[] { "ResponseRequiredFromUserId", "State" });

        migrationBuilder.CreateIndex(
            name: "IX_ReviewThreads_SubjectType_SubjectEntityId_StudyInstanceUid_SeriesInstanceUid_SopInstanceUid_FrameIndex",
            table: "ReviewThreads",
            columns: new[] { "SubjectType", "SubjectEntityId", "StudyInstanceUid", "SeriesInstanceUid", "SopInstanceUid", "FrameIndex" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "ReviewComments");

        migrationBuilder.DropTable(
            name: "ReviewEvents");

        migrationBuilder.DropTable(
            name: "ReviewThreads");
    }
}
