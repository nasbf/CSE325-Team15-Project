using Microsoft.EntityFrameworkCore;
using Recipefy.Models;

namespace Recipefy.Data;

/// <summary>A recipe placed on a day and meal of someone's plan.</summary>
public record PlannedMeal(DateOnly Date, MealSlot Slot, RecipeView Recipe);

/// <summary>
/// The weekly meal planner: which recipe a user picked for each day and meal.
/// Like <see cref="RecipeService"/>, each call opens its own short-lived DbContext.
/// </summary>
/// <remarks>
/// A plan entry only shows while its recipe is visible to the user (their own, or public). If the owner makes a
/// recipe private it disappears from other people's plans and comes back if it is shared again; deleting a
/// recipe removes its entries.
/// </remarks>
public class MealPlanService(IDbContextFactory<ApplicationDbContext> dbFactory)
{
    /// <summary>The user's planned meals for the seven days starting at <paramref name="weekStart"/>.</summary>
    public async Task<List<PlannedMeal>> GetWeekAsync(string userId, DateOnly weekStart)
    {
        var weekEnd = weekStart.AddDays(6);

        await using var db = await dbFactory.CreateDbContextAsync();
        var rows = await (
            from entry in db.MealPlan
            where entry.UserId == userId && entry.Date >= weekStart && entry.Date <= weekEnd
            join recipe in db.Recipes on entry.RecipeId equals recipe.Id
            where recipe.IsPublic || recipe.OwnerId == userId
            select new { entry.Date, entry.Slot, Recipe = recipe })
            .AsNoTracking()
            .ToListAsync();

        return rows.Select(row => new PlannedMeal(row.Date, row.Slot, RecipeView.From(row.Recipe))).ToList();
    }

    /// <summary>Puts a recipe in a slot, replacing what was there. Returns false if the user cannot see that recipe.</summary>
    public async Task<bool> SetMealAsync(string userId, DateOnly date, MealSlot slot, string recipeSlug)
    {
        await using var db = await dbFactory.CreateDbContextAsync();

        var recipeId = await db.Recipes
            .Where(recipe => recipe.Slug == recipeSlug && (recipe.IsPublic || recipe.OwnerId == userId))
            .Select(recipe => (int?)recipe.Id)
            .FirstOrDefaultAsync();
        if (recipeId is null) return false;

        var entry = await db.MealPlan.FindAsync(userId, date, slot);
        if (entry is null)
        {
            db.MealPlan.Add(new MealPlanEntry { UserId = userId, Date = date, Slot = slot, RecipeId = recipeId.Value });
        }
        else
        {
            entry.RecipeId = recipeId.Value;
        }

        await db.SaveChangesAsync();
        return true;
    }

    /// <summary>Empties a slot. Returns false if there was nothing in it.</summary>
    public async Task<bool> RemoveMealAsync(string userId, DateOnly date, MealSlot slot)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var removed = await db.MealPlan
            .Where(entry => entry.UserId == userId && entry.Date == date && entry.Slot == slot)
            .ExecuteDeleteAsync();
        return removed > 0;
    }
}
