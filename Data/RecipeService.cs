using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Recipefy.Models;

namespace Recipefy.Data;

/// <summary>
/// Create, read, update and delete recipes, plus the global catalog and favorites. Pages call this instead of
/// using the database directly. Each call opens its own short-lived DbContext, which is the safe way to use
/// EF Core from Blazor Server.
/// </summary>
/// <remarks>
/// Visibility rule used throughout: a recipe is visible to its owner, and to everyone else only if it is public.
/// </remarks>
public class RecipeService(IDbContextFactory<ApplicationDbContext> dbFactory)
{
    /// <summary>The user's own recipes (public or private), newest first.</summary>
    public async Task<List<RecipeView>> GetOwnedAsync(string ownerId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await ToViewsAsync(db, db.Recipes.Where(recipe => recipe.OwnerId == ownerId), ownerId);
    }

    /// <summary>The global catalog: every public recipe, newest first. <paramref name="viewerId"/> (if signed in) marks their favorites.</summary>
    public async Task<List<RecipeView>> GetPublicAsync(string? viewerId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await ToViewsAsync(db, db.Recipes.Where(recipe => recipe.IsPublic), viewerId);
    }

    /// <summary>Recipes the user has hearted that they can still see: their own, or other people's public ones.</summary>
    public async Task<List<RecipeView>> GetFavoritesAsync(string userId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var favorites = db.Recipes.Where(recipe =>
            db.Favorites.Any(favorite => favorite.UserId == userId && favorite.RecipeId == recipe.Id)
            && (recipe.IsPublic || recipe.OwnerId == userId));
        return await ToViewsAsync(db, favorites, userId);
    }

    /// <summary>One recipe for display, or null if it does not exist or the viewer is not allowed to see it.</summary>
    public async Task<RecipeView?> GetVisibleAsync(string slug, string? viewerId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var recipe = await db.Recipes
            .Include(recipe => recipe.RecipeIngredients)
            .FirstOrDefaultAsync(recipe =>
                recipe.Slug == slug && (recipe.IsPublic || recipe.OwnerId == viewerId));
        if (recipe is null)
        {
            return null;
        }

        // Older recipes only stored plain text; materialize it for the ingredient component's shopping-list actions.
        await SynchronizeIngredientsAsync(db, recipe);
        await db.SaveChangesAsync();
        return (await ToViewsAsync(db, db.Recipes.Where(item => item.Id == recipe.Id), viewerId)).FirstOrDefault();
    }

    /// <summary>The recipe entity (used by the edit page, which checks the owner itself).</summary>
    public async Task<Recipe?> GetBySlugAsync(string slug)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.Recipes.AsNoTracking().FirstOrDefaultAsync(recipe => recipe.Slug == slug);
    }

    /// <summary>Saves a new recipe for the user and returns its slug.</summary>
    public async Task<string> CreateAsync(string ownerId, RecipeInput input)
    {
        await using var db = await dbFactory.CreateDbContextAsync();

        var recipe = new Recipe { OwnerId = ownerId, Slug = await UniqueSlugAsync(db, input.Title) };
        Apply(recipe, input);

        db.Recipes.Add(recipe);
        await SynchronizeIngredientsAsync(db, recipe);
        await db.SaveChangesAsync();
        return recipe.Slug;
    }

    /// <summary>Updates the recipe if it exists and belongs to the user. The slug (its web address) does not change.</summary>
    public async Task<bool> UpdateAsync(string slug, string ownerId, RecipeInput input)
    {
        await using var db = await dbFactory.CreateDbContextAsync();

        var recipe = await db.Recipes
            .Include(recipe => recipe.RecipeIngredients)
            .FirstOrDefaultAsync(recipe => recipe.Slug == slug && recipe.OwnerId == ownerId);
        if (recipe is null) return false;

        Apply(recipe, input);
        await SynchronizeIngredientsAsync(db, recipe);
        await db.SaveChangesAsync();
        return true;
    }

    /// <summary>Deletes the recipe (and the favorites pointing at it) if it exists and belongs to the user.</summary>
    public async Task<bool> DeleteAsync(string slug, string ownerId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var deleted = await db.Recipes.Where(r => r.Slug == slug && r.OwnerId == ownerId).ExecuteDeleteAsync();
        return deleted > 0;
    }

    /// <summary>Hearts or un-hearts a recipe. Returns false if the recipe does not exist or the user cannot see it.</summary>
    public async Task<bool> SetFavoriteAsync(string userId, string slug, bool favorite)
    {
        await using var db = await dbFactory.CreateDbContextAsync();

        var recipeId = await db.Recipes
            .Where(recipe => recipe.Slug == slug && (recipe.IsPublic || recipe.OwnerId == userId))
            .Select(recipe => (int?)recipe.Id)
            .FirstOrDefaultAsync();
        if (recipeId is null) return false;

        var existing = db.Favorites.Where(f => f.UserId == userId && f.RecipeId == recipeId);
        if (favorite)
        {
            if (!await existing.AnyAsync())
            {
                db.Favorites.Add(new Favorite { UserId = userId, RecipeId = recipeId.Value });
                await db.SaveChangesAsync();
            }
        }
        else
        {
            await existing.ExecuteDeleteAsync();
        }

        return true;
    }

    /// <summary>Turns recipes into display models with the owner's username and whether the viewer hearted each one.</summary>
    private static async Task<List<RecipeView>> ToViewsAsync(ApplicationDbContext db, IQueryable<Recipe> recipes, string? viewerId)
    {
        var rows = await (
            from recipe in recipes
            join user in db.Users on recipe.OwnerId equals user.Id
            orderby recipe.CreatedAt descending, recipe.Id descending
            select new
            {
                Recipe = recipe,
                user.UserName,
                IsFavorite = viewerId != null
                    && db.Favorites.Any(favorite => favorite.UserId == viewerId && favorite.RecipeId == recipe.Id),
            })
            .AsNoTracking()
            .ToListAsync();

        return rows.Select(row => RecipeView.From(row.Recipe, row.UserName, row.IsFavorite)).ToList();
    }

    private static void Apply(Recipe recipe, RecipeInput input)
    {
        recipe.Title = input.Title.Trim();
        recipe.Description = NullIfBlank(input.Description);
        recipe.Category = input.Category;
        recipe.Minutes = input.Minutes;
        recipe.Servings = input.Servings;
        recipe.ImageUrl = NullIfBlank(input.ImageUrl);
        recipe.IsPublic = input.IsPublic;
        recipe.Ingredients = Clean(input.Ingredients);
        recipe.Instructions = Clean(input.Instructions);
    }

    private static async Task SynchronizeIngredientsAsync(ApplicationDbContext db, Recipe recipe)
    {
        var unmatched = recipe.RecipeIngredients.ToList();
        var ingredientsByName = new Dictionary<string, Ingredient>(StringComparer.Ordinal);

        foreach (var displayText in recipe.Ingredients)
        {
            var existing = unmatched.FirstOrDefault(item =>
                string.Equals(item.DisplayText, displayText, StringComparison.Ordinal));
            if (existing is not null)
            {
                unmatched.Remove(existing);
                continue;
            }

            if (!ingredientsByName.TryGetValue(displayText, out var ingredient))
            {
                ingredient = await db.Ingredients.SingleOrDefaultAsync(item => item.Name == displayText);
                if (ingredient is null)
                {
                    ingredient = new Ingredient { Name = displayText };
                    db.Ingredients.Add(ingredient);
                }

                ingredientsByName.Add(displayText, ingredient);
            }

            recipe.RecipeIngredients.Add(new RecipeIngredient
            {
                Ingredient = ingredient,
                DisplayText = displayText
            });
        }

        if (unmatched.Count > 0)
        {
            db.RecipeIngredients.RemoveRange(unmatched);
        }
    }

    private static string? NullIfBlank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    private static List<string> Clean(IEnumerable<string> rows) =>
        rows.Select(row => row.Trim()).Where(row => row.Length > 0).ToList();

    /// <summary>A web-friendly address from the title; adds -2, -3... if it is taken (including by the sample recipes).</summary>
    private static async Task<string> UniqueSlugAsync(ApplicationDbContext db, string title)
    {
        var baseSlug = Slugify(title);
        var slug = baseSlug;

        for (var number = 2;
             MockRecipes.FindBySlug(slug) is not null || await db.Recipes.AnyAsync(recipe => recipe.Slug == slug);
             number++)
        {
            slug = $"{baseSlug}-{number}";
        }

        return slug;
    }

    public static string Slugify(string title)
    {
        var letters = new StringBuilder();
        foreach (var character in title.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark) letters.Append(character);
        }

        var slug = Regex.Replace(letters.ToString().ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
        if (slug.Length > 80) slug = slug[..80].Trim('-');
        return slug.Length > 0 ? slug : "recipe";
    }
}
