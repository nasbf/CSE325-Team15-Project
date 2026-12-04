namespace Recipefy.Models;

/// <summary>What the recipe pages and cards show. Built from a saved <see cref="Recipe"/> or from the sample data.</summary>
public record RecipeView(
    int Id,
    string Slug,
    string Title,
    string? Image,
    string Category,
    string? Time,
    string Rating,
    string Tag,
    string Color,
    string? Description,
    int? Servings,
    IReadOnlyList<string> Ingredients,
    IReadOnlyList<string> Instructions,
    string? OwnerId = null,
    bool IsPublic = false,
    string? AuthorName = null,
    bool IsFavorite = false)
{
    // Placeholders: users can't rate or tag recipes yet, so every saved recipe shows these so the pages
    // look like the design. Replace with real data once ratings and tags exist.
    private const string PlaceholderRating = "4.8";
    private const string PlaceholderTag = "From your kitchen";

    /// <param name="authorName">The owner's username, shown in the catalog.</param>
    /// <param name="isFavorite">Whether the person viewing it has hearted it.</param>
    public static RecipeView From(Recipe recipe, string? authorName = null, bool isFavorite = false) => new(
        Id: recipe.Id,
        Slug: recipe.Slug,
        Title: recipe.Title,
        Image: recipe.ImageUrl,
        Category: recipe.Category,
        Time: FormatMinutes(recipe.Minutes),
        Rating: PlaceholderRating,
        Tag: PlaceholderTag,
        Color: recipe.Id % 2 == 0 ? "green" : "orange",
        Description: recipe.Description,
        Servings: recipe.Servings,
        Ingredients: recipe.Ingredients,
        Instructions: recipe.Instructions,
        OwnerId: recipe.OwnerId,
        IsPublic: recipe.IsPublic,
        AuthorName: authorName,
        IsFavorite: isFavorite);

    private static string? FormatMinutes(int? minutes) => minutes switch
    {
        null => null,
        < 60 => $"{minutes} min",
        _ when minutes % 60 == 0 => $"{minutes / 60} h",
        _ => $"{minutes / 60} h {minutes % 60} min",
    };
}
