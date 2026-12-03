using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Recipefy.EndToEnd;

/// <summary>The meals of a day. The names match the planner's data-slot attributes.</summary>
public enum Meal { Breakfast, MorningSnack, Lunch, AfternoonSnack, Dinner, EveningSnack }

public class MealPlannerTests : RecipeTestBase
{
    /// <summary>The Monday of the current week: the first day the planner shows.</summary>
    private static DateOnly ThisMonday()
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        return today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
    }

    // ---------- the calendar ----------

    [Test]
    public async Task The_planner_is_for_signed_in_users()
    {
        await GotoAsync("/meal-planner");

        await Expect(Page).ToHaveURLAsync(new Regex(@"/sign-in\?ReturnUrl=%2Fmeal-planner$"));
    }

    [Test]
    public async Task The_sidebar_opens_a_week_calendar_starting_on_monday_with_six_meals_a_day()
    {
        await RegisterAndSignInAsync(TestUser.New());

        await Page.GetByRole(AriaRole.Link, new() { Name = "Meal planner" }).ClickAsync();
        await Expect(Page).ToHaveURLAsync(UrlEndingWith("/meal-planner"));
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Meal planner");

        var monday = ThisMonday();
        await Expect(Page.Locator(".planner-day")).ToHaveCountAsync(7);
        await Expect(Page.Locator(".planner-day").First).ToHaveAttributeAsync("data-date", monday.ToString("yyyy-MM-dd"));
        await Expect(Page.Locator(".planner-day").Last).ToHaveAttributeAsync("data-date", monday.AddDays(6).ToString("yyyy-MM-dd"));
        await Expect(Page.Locator(".planner-day-head strong")).ToHaveTextAsync(["Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun"]);
        await Expect(Page.Locator(".planner-day").First.Locator(".planner-slot-label")).ToHaveTextAsync(
            ["Breakfast", "Morning snack", "Lunch", "Afternoon snack", "Dinner", "Evening snack"]);
        await Expect(Page.Locator(".planner-slot")).ToHaveCountAsync(42);

        // Today is highlighted, and the sidebar item is active.
        var today = DateOnly.FromDateTime(DateTime.Now);
        await Expect(Page.Locator(".planner-day.today")).ToHaveAttributeAsync("data-date", today.ToString("yyyy-MM-dd"));
        await Expect(Page.Locator(".nav-item.active")).ToHaveAttributeAsync("aria-label", "Meal planner");
    }

    [Test]
    public async Task Browsing_weeks_keeps_each_weeks_plan_separate()
    {
        await RegisterAndSignInAsync(TestUser.New());
        var thisWeek = RecipeDraft.New("This week dish");
        var nextWeek = RecipeDraft.New("Next week dish");
        await CreateRecipeAsync(thisWeek);
        await CreateRecipeAsync(nextWeek);
        await GotoAsync("/meal-planner");
        var monday = ThisMonday();
        await PlanAsync(monday, Meal.Breakfast, thisWeek.Title);

        await Page.GetByRole(AriaRole.Button, new() { Name = "Next week" }).ClickAsync();
        await Expect(Page.Locator(".planner-day").First).ToHaveAttributeAsync("data-date", monday.AddDays(7).ToString("yyyy-MM-dd"));
        await Expect(Slot(monday.AddDays(7), Meal.Breakfast).GetByRole(AriaRole.Button, new() { Name = "Add recipe" })).ToBeVisibleAsync();
        await PlanAsync(monday.AddDays(7), Meal.Breakfast, nextWeek.Title);

        await Page.GetByRole(AriaRole.Button, new() { Name = "Previous week" }).ClickAsync();
        await Expect(Slot(monday, Meal.Breakfast)).ToContainTextAsync(thisWeek.Title);

        await Page.GetByRole(AriaRole.Button, new() { Name = "Next week" }).ClickAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Next week" }).ClickAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = "This week" }).ClickAsync();
        await Expect(Page.Locator(".planner-day").First).ToHaveAttributeAsync("data-date", monday.ToString("yyyy-MM-dd"));
        await Expect(Slot(monday, Meal.Breakfast)).ToContainTextAsync(thisWeek.Title);

        await Page.GetByRole(AriaRole.Button, new() { Name = "Next week" }).ClickAsync();
        await Expect(Slot(monday.AddDays(7), Meal.Breakfast)).ToContainTextAsync(nextWeek.Title);
    }

    // ---------- choosing, changing and removing ----------

    [Test]
    public async Task A_user_without_recipes_is_invited_to_add_one_when_picking()
    {
        await RegisterAndSignInAsync(TestUser.New());
        await GotoAsync("/meal-planner");

        await Slot(ThisMonday(), Meal.Breakfast).GetByRole(AriaRole.Button, new() { Name = "Add recipe" }).ClickAsync();

        var picker = Page.GetByRole(AriaRole.Dialog);
        await Expect(picker.GetByRole(AriaRole.Heading, new() { Name = "No recipes to choose from yet" })).ToBeVisibleAsync();
        await Expect(picker.GetByRole(AriaRole.Link, new() { Name = "Add a recipe" })).ToBeVisibleAsync();
        await Expect(picker.GetByRole(AriaRole.Link, new() { Name = "Browse the catalog" })).ToBeVisibleAsync();

        await picker.GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();
        await Expect(picker).ToHaveCountAsync(0);
    }

    [Test]
    public async Task Choosing_a_recipe_for_a_meal_puts_it_on_the_calendar_and_keeps_it()
    {
        await RegisterAndSignInAsync(TestUser.New());
        var draft = RecipeDraft.New("Wednesday supper", "Dinner");
        var slug = await CreateRecipeAsync(draft);
        await GotoAsync("/meal-planner");
        var wednesday = ThisMonday().AddDays(2);

        await PlanAsync(wednesday, Meal.Dinner, draft.Title);

        // The title links to the recipe, and nothing else on that day was filled.
        await Expect(Slot(wednesday, Meal.Dinner).GetByRole(AriaRole.Link, new() { Name = draft.Title })).ToHaveAttributeAsync("href", $"/recipes/{slug}");
        await Expect(Day(wednesday).Locator(".planner-meal")).ToHaveCountAsync(1);

        await GotoAsync("/meal-planner");
        await Expect(Slot(wednesday, Meal.Dinner)).ToContainTextAsync(draft.Title);
    }

    [Test]
    public async Task Every_day_and_meal_can_have_its_own_recipe()
    {
        await RegisterAndSignInAsync(TestUser.New());
        var pancakes = RecipeDraft.New("Planner pancakes", "Breakfast");
        var soup = RecipeDraft.New("Planner soup", "Lunch");
        await CreateRecipeAsync(pancakes);
        await CreateRecipeAsync(soup);
        await GotoAsync("/meal-planner");
        var monday = ThisMonday();

        await PlanAsync(monday, Meal.Breakfast, pancakes.Title);
        await PlanAsync(monday, Meal.Lunch, soup.Title);
        await PlanAsync(monday.AddDays(6), Meal.EveningSnack, pancakes.Title); // the same recipe can be planned again

        await Expect(Slot(monday, Meal.Breakfast)).ToContainTextAsync(pancakes.Title);
        await Expect(Slot(monday, Meal.Lunch)).ToContainTextAsync(soup.Title);
        await Expect(Slot(monday.AddDays(6), Meal.EveningSnack)).ToContainTextAsync(pancakes.Title);
        await Expect(Page.Locator(".planner-meal")).ToHaveCountAsync(3);
    }

    [Test]
    public async Task Changing_a_planned_meal_swaps_the_recipe()
    {
        await RegisterAndSignInAsync(TestUser.New());
        var first = RecipeDraft.New("First choice");
        var second = RecipeDraft.New("Second choice");
        await CreateRecipeAsync(first);
        await CreateRecipeAsync(second);
        await GotoAsync("/meal-planner");
        var tuesday = ThisMonday().AddDays(1);
        await PlanAsync(tuesday, Meal.Lunch, first.Title);

        await Slot(tuesday, Meal.Lunch).GetByRole(AriaRole.Button, new() { Name = "Change recipe" }).ClickAsync();
        await Page.GetByRole(AriaRole.Dialog).GetByRole(AriaRole.Button, new() { Name = $"Choose {second.Title}" }).ClickAsync();

        await Expect(Slot(tuesday, Meal.Lunch)).ToContainTextAsync(second.Title);
        await Expect(Slot(tuesday, Meal.Lunch)).Not.ToContainTextAsync(first.Title);
        await Expect(Page.Locator(".planner-meal")).ToHaveCountAsync(1);

        await GotoAsync("/meal-planner");
        await Expect(Slot(tuesday, Meal.Lunch)).ToContainTextAsync(second.Title);
    }

    [Test]
    public async Task Removing_a_recipe_clears_that_meal_and_leaves_the_others()
    {
        await RegisterAndSignInAsync(TestUser.New());
        var draft = RecipeDraft.New("Easy come easy go");
        await CreateRecipeAsync(draft);
        await GotoAsync("/meal-planner");
        var monday = ThisMonday();
        await PlanAsync(monday, Meal.Breakfast, draft.Title);
        await PlanAsync(monday, Meal.Lunch, draft.Title);

        await Slot(monday, Meal.Breakfast).GetByRole(AriaRole.Button, new() { Name = "Remove recipe" }).ClickAsync();

        await Expect(Slot(monday, Meal.Breakfast).GetByRole(AriaRole.Button, new() { Name = "Add recipe" })).ToBeVisibleAsync();
        await Expect(Slot(monday, Meal.Lunch)).ToContainTextAsync(draft.Title);

        await GotoAsync("/meal-planner");
        await Expect(Slot(monday, Meal.Breakfast).GetByRole(AriaRole.Button, new() { Name = "Add recipe" })).ToBeVisibleAsync();
        await Expect(Slot(monday, Meal.Lunch)).ToContainTextAsync(draft.Title);
    }

    [Test]
    public async Task The_picker_can_be_searched_and_closing_it_changes_nothing()
    {
        await RegisterAndSignInAsync(TestUser.New());
        var apple = RecipeDraft.New("Apple crumble", "Dessert");
        var bean = RecipeDraft.New("Bean chili", "Dinner");
        await CreateRecipeAsync(apple);
        await CreateRecipeAsync(bean);
        await GotoAsync("/meal-planner");
        var monday = ThisMonday();

        await Slot(monday, Meal.Dinner).GetByRole(AriaRole.Button, new() { Name = "Add recipe" }).ClickAsync();
        var picker = Page.GetByRole(AriaRole.Dialog);
        await Expect(picker.Locator(".picker-item")).ToHaveCountAsync(2);

        await picker.GetByLabel("Search your recipes").FillAsync("chili");
        await Expect(picker.Locator(".picker-item")).ToHaveCountAsync(1);
        await Expect(picker.GetByRole(AriaRole.Button, new() { Name = $"Choose {bean.Title}" })).ToBeVisibleAsync();

        await picker.GetByLabel("Search your recipes").FillAsync("zzz-nothing");
        await Expect(picker.GetByText("No recipes match that search.")).ToBeVisibleAsync();

        await picker.GetByRole(AriaRole.Button, new() { Name = "Close" }).ClickAsync();
        await Expect(picker).ToHaveCountAsync(0);
        await Expect(Slot(monday, Meal.Dinner).GetByRole(AriaRole.Button, new() { Name = "Add recipe" })).ToBeVisibleAsync();
        await Expect(Page.Locator(".planner-meal")).ToHaveCountAsync(0);
    }

    // ---------- whose recipes, whose plan ----------

    [Test]
    public async Task Plans_belong_to_the_user_who_made_them()
    {
        await RegisterAndSignInAsync(TestUser.New());
        var draft = RecipeDraft.New("Only my plan") with { IsPublic = true };
        await CreateRecipeAsync(draft);
        await GotoAsync("/meal-planner");
        await PlanAsync(ThisMonday(), Meal.Breakfast, draft.Title);

        var (other, _) = await NewSignedInVisitorAsync();
        await GotoAsync("/meal-planner", other);

        await Expect(other.Locator(".planner-day")).ToHaveCountAsync(7);
        await Expect(other.Locator(".planner-meal")).ToHaveCountAsync(0);
    }

    [Test]
    public async Task The_picker_offers_my_recipes_and_my_favorites_but_not_everything_else()
    {
        await RegisterAndSignInAsync(TestUser.New());
        var shared = RecipeDraft.New("Shared by them") with { IsPublic = true };
        var notHearted = RecipeDraft.New("Public but not hearted") with { IsPublic = true };
        var secret = RecipeDraft.New("Their secret");
        await CreateRecipeAsync(shared);
        await CreateRecipeAsync(notHearted);
        await CreateRecipeAsync(secret);

        var (me, _) = await NewSignedInVisitorAsync();
        var mine = RecipeDraft.New("My own dish");
        await CreateRecipeAsync(mine, me);
        await GotoAsync("/catalog", me);
        await Heart(shared.Title, me).ClickAsync();
        await Expect(Heart(shared.Title, me)).ToHaveAttributeAsync("aria-pressed", "true");

        await GotoAsync("/meal-planner", me);
        await Slot(ThisMonday(), Meal.Dinner, me).GetByRole(AriaRole.Button, new() { Name = "Add recipe" }).ClickAsync();

        var picker = me.GetByRole(AriaRole.Dialog);
        await Expect(picker.Locator(".picker-item")).ToHaveCountAsync(2);
        await Expect(picker.GetByRole(AriaRole.Button, new() { Name = $"Choose {mine.Title}" })).ToContainTextAsync("Yours");
        await Expect(picker.GetByRole(AriaRole.Button, new() { Name = $"Choose {shared.Title}" })).ToContainTextAsync("Favorite");
        await Expect(picker.GetByRole(AriaRole.Button, new() { Name = $"Choose {notHearted.Title}" })).ToHaveCountAsync(0);
        await Expect(picker.GetByRole(AriaRole.Button, new() { Name = $"Choose {secret.Title}" })).ToHaveCountAsync(0);
    }

    [Test]
    public async Task A_favorite_from_someone_else_can_be_planned()
    {
        await RegisterAndSignInAsync(TestUser.New());
        var draft = RecipeDraft.New("Borrowed recipe") with { IsPublic = true };
        var slug = await CreateRecipeAsync(draft);

        var (me, _) = await NewSignedInVisitorAsync();
        await GotoAsync("/catalog", me);
        await Heart(draft.Title, me).ClickAsync();
        await Expect(Heart(draft.Title, me)).ToHaveAttributeAsync("aria-pressed", "true");

        await GotoAsync("/meal-planner", me);
        var friday = ThisMonday().AddDays(4);
        await PlanAsync(friday, Meal.Dinner, draft.Title, me);

        await Expect(Slot(friday, Meal.Dinner, me).GetByRole(AriaRole.Link, new() { Name = draft.Title })).ToHaveAttributeAsync("href", $"/recipes/{slug}");
    }

    // ---------- changes that affect a plan ----------

    [Test]
    public async Task A_recipe_that_goes_private_leaves_other_peoples_plans_and_returns_when_shared_again()
    {
        await RegisterAndSignInAsync(TestUser.New());
        var draft = RecipeDraft.New("In and out of plans") with { IsPublic = true };
        var slug = await CreateRecipeAsync(draft);

        var (me, _) = await NewSignedInVisitorAsync();
        await GotoAsync("/catalog", me);
        await Heart(draft.Title, me).ClickAsync();
        await Expect(Heart(draft.Title, me)).ToHaveAttributeAsync("aria-pressed", "true");
        await GotoAsync("/meal-planner", me);
        var monday = ThisMonday();
        await PlanAsync(monday, Meal.Lunch, draft.Title, me);

        await SetSharingAsync(slug, share: false);
        await GotoAsync("/meal-planner", me);
        await Expect(Slot(monday, Meal.Lunch, me).GetByRole(AriaRole.Button, new() { Name = "Add recipe" })).ToBeVisibleAsync();

        await SetSharingAsync(slug, share: true);
        await GotoAsync("/meal-planner", me);
        await Expect(Slot(monday, Meal.Lunch, me)).ToContainTextAsync(draft.Title);
    }

    [Test]
    public async Task Deleting_a_recipe_removes_it_from_the_calendar()
    {
        await RegisterAndSignInAsync(TestUser.New());
        var draft = RecipeDraft.New("Soon deleted");
        var slug = await CreateRecipeAsync(draft);
        await GotoAsync("/meal-planner");
        var monday = ThisMonday();
        await PlanAsync(monday, Meal.Dinner, draft.Title);

        await GotoAsync($"/recipes/{slug}");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Delete", Exact = true }).ClickAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Yes, delete it" }).ClickAsync();
        await Expect(Page).ToHaveURLAsync(UrlEndingWith("/dashboard"));

        await GotoAsync("/meal-planner");
        await Expect(Slot(monday, Meal.Dinner).GetByRole(AriaRole.Button, new() { Name = "Add recipe" })).ToBeVisibleAsync();
        await Expect(Page.Locator(".planner-meal")).ToHaveCountAsync(0);
    }

    // ---------- helpers ----------

    private ILocator Day(DateOnly day, IPage? page = null) =>
        (page ?? Page).Locator($".planner-day[data-date='{day:yyyy-MM-dd}']");

    private ILocator Slot(DateOnly day, Meal slot, IPage? page = null) =>
        Day(day, page).Locator($".planner-slot[data-slot='{slot}']");

    /// <summary>Opens the picker for a meal, chooses the recipe, and waits for it to appear on the calendar.</summary>
    private async Task PlanAsync(DateOnly day, Meal slot, string recipeTitle, IPage? page = null)
    {
        page ??= Page;
        await Slot(day, slot, page).GetByRole(AriaRole.Button, new() { Name = "Add recipe" }).ClickAsync();
        await page.GetByRole(AriaRole.Dialog).GetByRole(AriaRole.Button, new() { Name = $"Choose {recipeTitle}" }).ClickAsync();
        await Expect(Slot(day, slot, page)).ToContainTextAsync(recipeTitle);
        await Expect(page.GetByRole(AriaRole.Dialog)).ToHaveCountAsync(0);
    }
}
