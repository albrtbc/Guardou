using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Guardou.Infrastructure.Indexing.Migrations
{
    /// <inheritdoc />
    public partial class RemoveIndexStarred : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""ALTER TABLE "IndexEntries" DROP COLUMN "Starred";""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Starred",
                table: "IndexEntries",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);
        }
    }
}
