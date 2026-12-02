namespace Recipefy.Models;

/// <summary>A user's favorite: the link between a user (AspNetUsers) and a recipe they hearted.</summary>
public class Favorite
{
    public string UserId { get; set; } = "";

    public int RecipeId { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
