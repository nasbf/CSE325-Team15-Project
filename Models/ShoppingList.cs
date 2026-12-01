using System.ComponentModel.DataAnnotations;

namespace Recipefy.Models;

public class ShoppingList
{
    public int Id { get; set; }

    [Required, MaxLength(150)]
    public string Name { get; set; } = string.Empty;

    public string? OwnerId { get; set; }

    public List<ShoppingListItem> Items { get; set; } = [];
}
