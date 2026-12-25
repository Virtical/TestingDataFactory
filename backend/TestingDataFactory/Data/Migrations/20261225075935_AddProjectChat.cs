using System;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TestingDataFactory.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddProjectChat : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ProjectChatEntries",
                schema: "testing-data-factory",
                columns: table => new
                {
                    ProjectId = table.Column<Guid>(type: "uuid", nullable: false),
                    Revision = table.Column<long>(type: "bigint", nullable: false),
                    Prompt = table.Column<string>(type: "text", nullable: true),
                    JobId = table.Column<Guid>(type: "uuid", nullable: true),
                    FileName = table.Column<string>(type: "text", nullable: true),
                    Specification = table.Column<string>(type: "text", nullable: true),
                    BuilderDocument = table.Column<JsonElement>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProjectChatEntries", x => new { x.ProjectId, x.Revision });
                    table.ForeignKey(
                        name: "FK_ProjectChatEntries_Projects_ProjectId",
                        column: x => x.ProjectId,
                        principalSchema: "testing-data-factory",
                        principalTable: "Projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ProjectChatEntries_SpecificationJobs_JobId",
                        column: x => x.JobId,
                        principalSchema: "testing-data-factory",
                        principalTable: "SpecificationJobs",
                        principalColumn: "JobId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ProjectChatEntries_JobId",
                schema: "testing-data-factory",
                table: "ProjectChatEntries",
                column: "JobId",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ProjectChatEntries",
                schema: "testing-data-factory");
        }
    }
}
