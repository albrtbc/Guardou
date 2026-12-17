using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Guardou.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddBlobs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Blobs",
                columns: table => new
                {
                    Key = table.Column<string>(type: "TEXT", nullable: false),
                    OwnerId = table.Column<string>(type: "TEXT", nullable: false),
                    Size = table.Column<long>(type: "INTEGER", nullable: false),
                    Hash = table.Column<byte[]>(type: "BLOB", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Blobs", x => x.Key);
                });

            migrationBuilder.Sql(
                """
                INSERT INTO "Blobs" ("Key", "OwnerId", "Size", "Hash")
                SELECT "StorageKey", "OwnerId", MAX("Size"), NULL
                FROM "Items"
                WHERE "StorageKey" IS NOT NULL
                GROUP BY "StorageKey", "OwnerId";
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Items_StorageKey",
                table: "Items",
                column: "StorageKey");

            migrationBuilder.CreateIndex(
                name: "IX_Blobs_OwnerId_Hash",
                table: "Blobs",
                columns: new[] { "OwnerId", "Hash" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Blobs");

            migrationBuilder.DropIndex(
                name: "IX_Items_StorageKey",
                table: "Items");
        }
    }
}
