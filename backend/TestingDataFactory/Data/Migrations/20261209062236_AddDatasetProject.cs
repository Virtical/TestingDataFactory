using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TestingDataFactory.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddDatasetProject : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Старые тестовые артефакты не содержат сведений о проекте.
            migrationBuilder.Sql("TRUNCATE TABLE \"testing-data-factory\".\"DatasetArtifacts\";");

            migrationBuilder.DropIndex(
                name: "IX_DatasetArtifacts_UserId_CreatedAt_Id",
                schema: "testing-data-factory",
                table: "DatasetArtifacts");

            migrationBuilder.AddColumn<Guid>(
                name: "ProjectId",
                schema: "testing-data-factory",
                table: "DatasetArtifacts",
                type: "uuid",
                nullable: false);

            migrationBuilder.CreateIndex(
                name: "IX_DatasetArtifacts_ProjectId_CreatedAt_Id",
                schema: "testing-data-factory",
                table: "DatasetArtifacts",
                columns: new[] { "ProjectId", "CreatedAt", "Id" },
                descending: new[] { false, true, false },
                filter: "\"StoredAt\" IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_DatasetArtifacts_Projects_ProjectId",
                schema: "testing-data-factory",
                table: "DatasetArtifacts",
                column: "ProjectId",
                principalSchema: "testing-data-factory",
                principalTable: "Projects",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_DatasetArtifacts_Projects_ProjectId",
                schema: "testing-data-factory",
                table: "DatasetArtifacts");

            migrationBuilder.DropIndex(
                name: "IX_DatasetArtifacts_ProjectId_CreatedAt_Id",
                schema: "testing-data-factory",
                table: "DatasetArtifacts");

            migrationBuilder.DropColumn(
                name: "ProjectId",
                schema: "testing-data-factory",
                table: "DatasetArtifacts");

            migrationBuilder.CreateIndex(
                name: "IX_DatasetArtifacts_UserId_CreatedAt_Id",
                schema: "testing-data-factory",
                table: "DatasetArtifacts",
                columns: new[] { "UserId", "CreatedAt", "Id" },
                descending: new[] { false, true, false },
                filter: "\"StoredAt\" IS NOT NULL");
        }
    }
}
