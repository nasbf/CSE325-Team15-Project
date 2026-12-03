namespace Recipefy.Models;

/// <summary>One recipe a user planned for one meal on one day. A user has at most one entry per date and slot.</summary>
public class MealPlanEntry
{
    public string UserId { get; set; } = "";

    public DateOnly Date { get; set; }

    public MealSlot Slot { get; set; }

    public int RecipeId { get; set; }
}
