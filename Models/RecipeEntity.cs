using System.ComponentModel.DataAnnotations;

namespace Recipefy.Models;

public class RecipeEntity
{
    public int Id { get; set; }

    [Required, MaxLength(150)]
    public string Name { get; set; } = string.Empty;

    public List<RecipeIngredient> Ingredients { get; set; } = [];
}
