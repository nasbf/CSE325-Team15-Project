namespace Recipefy.Models;

/// <summary>A recipe saved by a user. This is the database entity; pages display it through <see cref="RecipeView"/>.</summary>
public class Recipe
{
    public int Id { get; set; }

    /// <summary>The recipe's address (/recipes/{Slug}). Unique, and kept even if the title is edited later.</summary>
    public string Slug { get; set; } = "";

    /// <summary>The id of the user (AspNetUsers) who owns the recipe.</summary>
    public string OwnerId { get; set; } = "";

    public string Title { get; set; } = "";

    public string? Description { get; set; }

    public string Category { get; set; } = "";

    public int? Minutes { get; set; }

    public int? Servings { get; set; }

    public string? ImageUrl { get; set; }

    /// <summary>Shared with everyone: listed in the global catalog and viewable by anyone. Private (false) recipes are visible to their owner only.</summary>
    public bool IsPublic { get; set; }

    public List<string> Ingredients { get; set; } = [];

    public List<RecipeIngredient> RecipeIngredients { get; set; } = [];

    public List<string> Instructions { get; set; } = [];

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
