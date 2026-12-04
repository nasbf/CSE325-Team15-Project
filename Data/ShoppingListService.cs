using Microsoft.EntityFrameworkCore;
using Recipefy.Models;

namespace Recipefy.Data;

public class ShoppingListService(IDbContextFactory<ApplicationDbContext> dbFactory)
{
    private const string DefaultListName = "My shopping list";

    public async Task<List<RecipeIngredient>> GetRecipeIngredientsAsync(int recipeId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.RecipeIngredients
            .AsNoTracking()
            .Where(item => item.RecipeId == recipeId)
            .Include(item => item.Ingredient)
            .OrderBy(item => item.Id)
            .ToListAsync();
    }

    public async Task<List<ShoppingList>> GetForUserAsync(string userId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.ShoppingLists
            .AsNoTracking()
            .Where(list => list.OwnerId == userId)
            .Include(list => list.Items)
            .ThenInclude(item => item.Ingredient)
            .OrderBy(list => list.Name)
            .ToListAsync();
    }

    public async Task<bool> RenameAsync(int listId, string userId, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        var trimmedName = name.Trim();
        if (trimmedName.Length > 150)
        {
            throw new ArgumentOutOfRangeException(nameof(name), "Shopping list names cannot exceed 150 characters.");
        }

        await using var db = await dbFactory.CreateDbContextAsync();
        var shoppingList = await db.ShoppingLists
            .FirstOrDefaultAsync(list => list.Id == listId && list.OwnerId == userId);

        if (shoppingList is null)
        {
            return false;
        }

        shoppingList.Name = trimmedName;
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<int> AddRecipeIngredientsAsync(
        string userId,
        int recipeId,
        IReadOnlyCollection<int> recipeIngredientIds)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(userId);

        var selectedIds = recipeIngredientIds.Distinct().ToArray();
        if (selectedIds.Length == 0)
        {
            return 0;
        }

        await using var db = await dbFactory.CreateDbContextAsync();

        var canViewRecipe = await db.Recipes.AnyAsync(recipe =>
            recipe.Id == recipeId && (recipe.IsPublic || recipe.OwnerId == userId));
        if (!canViewRecipe)
        {
            throw new UnauthorizedAccessException("The recipe is not available to this user.");
        }

        var selectedIngredients = await db.RecipeIngredients
            .Where(item => item.RecipeId == recipeId && selectedIds.Contains(item.Id))
            .ToListAsync();
        if (selectedIngredients.Count != selectedIds.Length)
        {
            throw new ArgumentException("All selected ingredients must belong to the requested recipe.", nameof(recipeIngredientIds));
        }

        var shoppingList = await db.ShoppingLists
            .Include(list => list.Items)
            .Where(list => list.OwnerId == userId)
            .OrderBy(list => list.Id)
            .FirstOrDefaultAsync();

        if (shoppingList is null)
        {
            shoppingList = new ShoppingList
            {
                Name = DefaultListName,
                OwnerId = userId
            };
            db.ShoppingLists.Add(shoppingList);
        }

        foreach (var recipeIngredient in selectedIngredients)
        {
            var unitKey = NormalizeUnit(recipeIngredient.Unit);
            var existingItem = recipeIngredient.Quantity.HasValue
                ? shoppingList.Items.FirstOrDefault(item =>
                    item.IngredientId == recipeIngredient.IngredientId
                    && item.Quantity.HasValue
                    && NormalizeUnit(item.Unit) == unitKey)
                : null;

            if (existingItem is not null)
            {
                existingItem.Quantity += recipeIngredient.Quantity;
                existingItem.IsChecked = false;
                continue;
            }

            shoppingList.Items.Add(new ShoppingListItem
            {
                IngredientId = recipeIngredient.IngredientId,
                Quantity = recipeIngredient.Quantity,
                Unit = string.IsNullOrWhiteSpace(recipeIngredient.Unit) ? null : recipeIngredient.Unit.Trim(),
                IsChecked = false
            });
        }

        await db.SaveChangesAsync();
        return selectedIngredients.Count;
    }

    private static string? NormalizeUnit(string? unit)
    {
        if (string.IsNullOrWhiteSpace(unit))
        {
            return null;
        }

        return unit.Trim().ToLowerInvariant() switch
        {
            "cup" or "cups" => "cup",
            "tsp" or "teaspoon" or "teaspoons" => "teaspoon",
            "tbsp" or "tablespoon" or "tablespoons" => "tablespoon",
            "piece" or "pieces" or "pc" or "pcs" => "piece",
            "clove" or "cloves" => "clove",
            _ => unit.Trim().ToLowerInvariant()
        };
    }
}
