using System.ComponentModel.DataAnnotations;

namespace Recipefy.Models;

/// <summary>The create/edit recipe form. Blank ingredient and step rows are dropped when it is saved.</summary>
public class RecipeInput
{
    [Required(ErrorMessage = "Recipe name is required.")]
    [MaxLength(100, ErrorMessage = "Keep the name under 100 characters.")]
    public string Title { get; set; } = "";

    [MaxLength(500, ErrorMessage = "Keep the description under 500 characters.")]
    public string? Description { get; set; }

    [Required(ErrorMessage = "Please choose a category.")]
    public string Category { get; set; } = "";

    [Range(1, 1440, ErrorMessage = "Enter a time between 1 and 1440 minutes.")]
    public int? Minutes { get; set; }

    [Range(1, 100, ErrorMessage = "Enter between 1 and 100 servings.")]
    public int? Servings { get; set; }

    [MaxLength(2000, ErrorMessage = "That web address is too long.")]
    [RegularExpression(@"^https?://\S+$", ErrorMessage = "Enter a full web address that starts with http:// or https://.")]
    public string? ImageUrl { get; set; }

    /// <summary>Share the recipe to the global catalog. Off (private) unless the owner opts in.</summary>
    public bool IsPublic { get; set; }

    public List<string> Ingredients { get; set; } = [""];

    public List<string> Instructions { get; set; } = [""];

    public static RecipeInput FromRecipe(Recipe recipe) => new()
    {
        Title = recipe.Title,
        Description = recipe.Description,
        Category = recipe.Category,
        Minutes = recipe.Minutes,
        Servings = recipe.Servings,
        ImageUrl = recipe.ImageUrl,
        IsPublic = recipe.IsPublic,
        Ingredients = recipe.Ingredients.Count > 0 ? [.. recipe.Ingredients] : [""],
        Instructions = recipe.Instructions.Count > 0 ? [.. recipe.Instructions] : [""],
    };
}
