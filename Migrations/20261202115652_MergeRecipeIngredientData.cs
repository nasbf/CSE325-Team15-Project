using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Recipefy.Migrations
{
    /// <inheritdoc />
    public partial class MergeRecipeIngredientData : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                UPDATE "RecipeIngredients"
                SET "DisplayText" = CASE
                    WHEN (SELECT "Title" FROM "Recipes" WHERE "Id" = "RecipeIngredients"."RecipeId") = 'Pancakes'
                        AND (SELECT "Name" FROM "Ingredients" WHERE "Id" = "RecipeIngredients"."IngredientId") = 'All-purpose flour'
                        THEN '1 cup all-purpose flour, sifted'
                    WHEN (SELECT "Title" FROM "Recipes" WHERE "Id" = "RecipeIngredients"."RecipeId") = 'Pancakes'
                        AND (SELECT "Name" FROM "Ingredients" WHERE "Id" = "RecipeIngredients"."IngredientId") = 'Milk'
                        THEN '1 cup milk'
                    WHEN (SELECT "Title" FROM "Recipes" WHERE "Id" = "RecipeIngredients"."RecipeId") = 'Pancakes'
                        AND (SELECT "Name" FROM "Ingredients" WHERE "Id" = "RecipeIngredients"."IngredientId") = 'Egg'
                        THEN '1 large egg, lightly beaten'
                    WHEN (SELECT "Title" FROM "Recipes" WHERE "Id" = "RecipeIngredients"."RecipeId") = 'Pancakes'
                        AND (SELECT "Name" FROM "Ingredients" WHERE "Id" = "RecipeIngredients"."IngredientId") = 'Baking powder'
                        THEN '2 teaspoons baking powder'
                    ELSE trim(
                        CASE
                            WHEN "Quantity" IS NULL THEN ''
                            WHEN "Quantity" = CAST("Quantity" AS INTEGER)
                                THEN CAST(CAST("Quantity" AS INTEGER) AS TEXT)
                            ELSE CAST("Quantity" AS TEXT)
                        END
                        || CASE
                            WHEN "Unit" IS NOT NULL AND "Unit" <> '' THEN ' ' || "Unit"
                            ELSE ''
                        END
                        || ' ' || (
                            SELECT lower("Name")
                            FROM "Ingredients"
                            WHERE "Ingredients"."Id" = "RecipeIngredients"."IngredientId"
                        )
                    )
                END
                WHERE trim(COALESCE("DisplayText", '')) = '';

                UPDATE "Recipes"
                SET "Ingredients" = (
                    SELECT json_group_array("DisplayText")
                    FROM "RecipeIngredients"
                    WHERE "RecipeIngredients"."RecipeId" = "Recipes"."Id"
                )
                WHERE EXISTS (
                    SELECT 1
                    FROM "RecipeIngredients"
                    WHERE "RecipeIngredients"."RecipeId" = "Recipes"."Id"
                );
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Keep the readable ingredient text if this data-only migration is rolled back.
        }
    }
}
