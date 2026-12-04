namespace Recipefy.Models;

/// <summary>The six meals of a day, in the order the planner shows them.</summary>
public enum MealSlot
{
    Breakfast,
    MorningSnack,
    Lunch,
    AfternoonSnack,
    Dinner,
    EveningSnack,
}

public static class MealSlots
{
    public static readonly MealSlot[] All = Enum.GetValues<MealSlot>();

    public static string DisplayName(this MealSlot slot) => slot switch
    {
        MealSlot.Breakfast => "Breakfast",
        MealSlot.MorningSnack => "Morning snack",
        MealSlot.Lunch => "Lunch",
        MealSlot.AfternoonSnack => "Afternoon snack",
        MealSlot.Dinner => "Dinner",
        MealSlot.EveningSnack => "Evening snack",
        _ => slot.ToString(),
    };
}
