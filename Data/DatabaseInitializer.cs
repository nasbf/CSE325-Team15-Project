using Microsoft.EntityFrameworkCore;
using Recipefy.Models;

namespace Recipefy.Data;

public static class DatabaseInitializer
{
    public static async Task InitializeAsync(ApplicationDbContext dbContext)
    {
        await dbContext.Database.MigrateAsync();

        if (await dbContext.Ingredients.AnyAsync()
            || await dbContext.Recipes.AnyAsync()
            || await dbContext.ShoppingLists.AnyAsync())
        {
            return;
        }

        var ownerId = await dbContext.Users
            .OrderBy(user => user.Id)
            .Select(user => user.Id)
            .FirstOrDefaultAsync();
        if (ownerId is null)
        {
            return;
        }

        var flour = new Ingredient { Name = "All-purpose flour" };
        var milk = new Ingredient { Name = "Milk" };
        var egg = new Ingredient { Name = "Egg" };
        var bakingPowder = new Ingredient { Name = "Baking powder" };

        dbContext.Recipes.Add(new Recipe
        {
            Slug = "pancakes",
            OwnerId = ownerId,
            Title = "Pancakes",
            Category = "Breakfast",
            Ingredients =
            [
                "1 cup all-purpose flour, sifted",
                "1 cup milk",
                "1 large egg, lightly beaten",
                "2 teaspoons baking powder"
            ],
            Instructions = ["Mix the ingredients and cook on a hot griddle until golden."],
            RecipeIngredients =
            [
                new RecipeIngredient
                {
                    Ingredient = flour,
                    DisplayText = "1 cup all-purpose flour, sifted",
                    Quantity = 1,
                    Unit = "cup"
                },
                new RecipeIngredient
                {
                    Ingredient = milk,
                    DisplayText = "1 cup milk",
                    Quantity = 1,
                    Unit = "cup"
                },
                new RecipeIngredient
                {
                    Ingredient = egg,
                    DisplayText = "1 large egg, lightly beaten",
                    Quantity = 1,
                    Unit = "piece"
                },
                new RecipeIngredient
                {
                    Ingredient = bakingPowder,
                    DisplayText = "2 teaspoons baking powder",
                    Quantity = 2,
                    Unit = "teaspoons"
                }
            ]
        });

        await dbContext.SaveChangesAsync();
    }
}
