using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Recipefy.Migrations
{
    /// <inheritdoc />
    public partial class UseWebpRecipeImages : Migration
    {
        // The bundled recipe photos were converted from PNG to WebP. Seeded recipes store the photo's address,
        // so databases created before the change would keep pointing at files that no longer exist.
        private static readonly string[] Photos = ["green-salad", "hero-pasta", "pancakes", "salmon-bowl", "tomato-soup"];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) => Rename(migrationBuilder, "png", "webp");

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) => Rename(migrationBuilder, "webp", "png");

        private static void Rename(MigrationBuilder migrationBuilder, string from, string to)
        {
            foreach (var photo in Photos)
            {
                migrationBuilder.Sql($"UPDATE Recipes SET ImageUrl = '/recipes/{photo}.{to}' WHERE ImageUrl = '/recipes/{photo}.{from}';");
            }
        }
    }
}
