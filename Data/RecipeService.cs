using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Recipefy.Models;

namespace Recipefy.Data;

/// <summary>
/// Create, read, update and delete recipes. Pages call this instead of using the database directly.
/// Each call opens its own short-lived DbContext, which is the safe way to use EF Core from Blazor Server.
/// </summary>
public class RecipeService(IDbContextFactory<ApplicationDbContext> dbFactory)
{
    public async Task<List<Recipe>> GetOwnedAsync(string ownerId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        return await db.Recipes
            .AsNoTracking()
            .Where(recipe => recipe.OwnerId == ownerId)
            .OrderByDescending(recipe => recipe.CreatedAt)
            .ThenByDescending(recipe => recipe.Id)
            .ToListAsync();
    }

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
        await db.SaveChangesAsync();
        return recipe.Slug;
    }

    /// <summary>Updates the recipe if it exists and belongs to the user. The slug (its web address) does not change.</summary>
    public async Task<bool> UpdateAsync(string slug, string ownerId, RecipeInput input)
    {
        await using var db = await dbFactory.CreateDbContextAsync();

        var recipe = await db.Recipes.FirstOrDefaultAsync(r => r.Slug == slug && r.OwnerId == ownerId);
        if (recipe is null) return false;

        Apply(recipe, input);
        await db.SaveChangesAsync();
        return true;
    }

    /// <summary>Deletes the recipe if it exists and belongs to the user.</summary>
    public async Task<bool> DeleteAsync(string slug, string ownerId)
    {
        await using var db = await dbFactory.CreateDbContextAsync();
        var deleted = await db.Recipes.Where(r => r.Slug == slug && r.OwnerId == ownerId).ExecuteDeleteAsync();
        return deleted > 0;
    }

    private static void Apply(Recipe recipe, RecipeInput input)
    {
        recipe.Title = input.Title.Trim();
        recipe.Description = NullIfBlank(input.Description);
        recipe.Category = input.Category;
        recipe.Minutes = input.Minutes;
        recipe.Servings = input.Servings;
        recipe.ImageUrl = NullIfBlank(input.ImageUrl);
        recipe.Ingredients = Clean(input.Ingredients);
        recipe.Instructions = Clean(input.Instructions);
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

    private static string Slugify(string title)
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
