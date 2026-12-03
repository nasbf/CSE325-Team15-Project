using System.ComponentModel.DataAnnotations;

namespace Recipefy.Models;

public class Ingredient
{
    public int Id { get; set; }

    [Required, MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    public List<RecipeIngredient> RecipeIngredients { get; set; } = [];
    public List<ShoppingListItem> ShoppingListItems { get; set; } = [];
}
