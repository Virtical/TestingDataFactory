using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TestingDataFactory.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddDatasetArtifacts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DatasetArtifacts",
                schema: "testing-data-factory",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Bucket = table.Column<string>(type: "text", nullable: false),
                    ObjectKey = table.Column<string>(type: "text", nullable: false),
                    Format = table.Column<string>(type: "text", nullable: false),
                    FileName = table.Column<string>(type: "text", nullable: false),
                    ContentType = table.Column<string>(type: "text", nullable: false),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    Seed = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    StoredAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DatasetArtifacts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DatasetArtifacts_Users_UserId",
                        column: x => x.UserId,
                        principalSchema: "testing-data-factory",
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DatasetArtifacts_UserId",
                schema: "testing-data-factory",
                table: "DatasetArtifacts",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_DatasetArtifacts_UserId_CreatedAt_Id",
                schema: "testing-data-factory",
                table: "DatasetArtifacts",
                columns: new[] { "UserId", "CreatedAt", "Id" },
                descending: new[] { false, true, false },
                filter: "\"StoredAt\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DatasetArtifacts",
                schema: "testing-data-factory");
        }
    }
}
