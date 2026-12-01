using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Recipefy.Migrations
{
    /// <inheritdoc />
    public partial class AddRecipeIngredientDisplayText : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DisplayText",
                table: "RecipeIngredients",
                type: "TEXT",
                maxLength: 300,
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "DisplayText",
                table: "RecipeIngredients");
        }
    }
}
