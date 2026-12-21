using MarcusRunge.Mopr.Workbench.Services.Persistence.Contexts;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MarcusRunge.Mopr.Workbench.Services.Persistence.Migrations;

[DbContext(typeof(PersistenceDbContext))]
[Migration("20261221190000_ProtectMeasurementReviewReferences")]
public sealed class ProtectMeasurementReviewReferences : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Refuse to add the constraint when existing reviews reference missing measurements.
        migrationBuilder.Sql("""
            IF EXISTS (SELECT 1 FROM dbo.ReviewThreads AS r LEFT JOIN dbo.Measurements AS m ON m.EntityId = r.SubjectEntityId WHERE m.Id IS NULL)
                THROW 51001, 'ReviewThreads contains references to missing Measurements. Repair the data before applying this migration.', 1;
            """);
        migrationBuilder.DropIndex(name: "IX_Measurements_EntityId", table: "Measurements");
        migrationBuilder.AddUniqueConstraint(name: "AK_Measurements_EntityId", table: "Measurements", column: "EntityId");
        migrationBuilder.CreateIndex(name: "IX_ReviewThreads_SubjectEntityId", table: "ReviewThreads", column: "SubjectEntityId");
        migrationBuilder.AddForeignKey(name: "FK_ReviewThreads_Measurements_SubjectEntityId", table: "ReviewThreads", column: "SubjectEntityId", principalTable: "Measurements", principalColumn: "EntityId", onDelete: ReferentialAction.Restrict);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(name: "FK_ReviewThreads_Measurements_SubjectEntityId", table: "ReviewThreads");
        migrationBuilder.DropIndex(name: "IX_ReviewThreads_SubjectEntityId", table: "ReviewThreads");
        migrationBuilder.DropUniqueConstraint(name: "AK_Measurements_EntityId", table: "Measurements");
        migrationBuilder.CreateIndex(name: "IX_Measurements_EntityId", table: "Measurements", column: "EntityId", unique: true);
    }
}
