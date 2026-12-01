using System.ComponentModel.DataAnnotations;

namespace Recipefy.Models;

public class RecipeIngredient
{
    public int Id { get; set; }

    public int RecipeId { get; set; }
    public RecipeEntity Recipe { get; set; } = null!;

    public int IngredientId { get; set; }
    public Ingredient Ingredient { get; set; } = null!;

    [Required, MaxLength(300)]
    public string DisplayText { get; set; } = string.Empty;

    public decimal? Quantity { get; set; }

    [MaxLength(30)]
    public string? Unit { get; set; }

    [MaxLength(200)]
    public string? Notes { get; set; }
}
