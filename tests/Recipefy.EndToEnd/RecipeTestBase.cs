using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Recipefy.EndToEnd;

/// <summary>What a test types into the create-recipe form.</summary>
public record RecipeDraft(
    string Title,
    string Category = "Dinner",
    string? Description = null,
    int? Minutes = null,
    int? Servings = null,
    bool IsPublic = false,
    string[]? Ingredients = null,
    string[]? Steps = null)
{
    /// <summary>A draft with a unique title (the name plus 8 random characters).</summary>
    public static RecipeDraft New(string name, string category = "Dinner") =>
        new($"{name} {Guid.NewGuid():N}"[..(name.Length + 9)], category);
}

/// <summary>Shared steps for tests that create and look at recipes.</summary>
public abstract class RecipeTestBase : E2ETest
{
    protected ILocator RecipeCard(string title, IPage? page = null) =>
        (page ?? Page).Locator(".recipe-card").Filter(new() { HasText = title });

    /// <summary>The heart button on a recipe card.</summary>
    protected ILocator Heart(string title, IPage? page = null) => RecipeCard(title, page).Locator(".save-button");

    /// <summary>Fills the create/edit form with the draft (rows are added as needed).</summary>
    protected async Task FillRecipeFormAsync(RecipeDraft draft, IPage? page = null)
    {
        page ??= Page;
        await page.Locator("#recipe-title").FillAsync(draft.Title);
        if (draft.Description is not null) await page.Locator("#recipe-description").FillAsync(draft.Description);
        await page.Locator("#recipe-category").SelectOptionAsync(draft.Category);
        if (draft.Minutes is not null) await page.Locator("#recipe-minutes").FillAsync(draft.Minutes.ToString()!);
        if (draft.Servings is not null) await page.Locator("#recipe-servings").FillAsync(draft.Servings.ToString()!);
        if (draft.IsPublic) await page.Locator("#recipe-public").CheckAsync();

        await FillRowsAsync(draft.Ingredients, "Ingredient", "Add an ingredient", page);
        await FillRowsAsync(draft.Steps, "Step", "Add a step", page);
    }

    private static async Task FillRowsAsync(string[]? rows, string label, string addButton, IPage page)
    {
        for (var index = 0; index < (rows?.Length ?? 0); index++)
        {
            if (index > 0) await page.GetByRole(AriaRole.Button, new() { Name = addButton }).ClickAsync();
            await page.GetByLabel($"{label} {index + 1}", new() { Exact = true }).FillAsync(rows![index]);
        }
    }

    /// <summary>Creates the recipe through the form and returns its address (slug) once its page has opened.</summary>
    protected async Task<string> CreateRecipeAsync(RecipeDraft draft, IPage? page = null)
    {
        page ??= Page;
        await GotoAsync("/recipes/new", page);
        await FillRecipeFormAsync(draft, page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Save recipe" }).ClickAsync();
        await Expect(page).ToHaveURLAsync(new Regex(@"/recipes/(?!new$)[^/]+$"));
        await Expect(page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync(draft.Title);
        return new Uri(page.Url).AbsolutePath.Split('/').Last();
    }

    /// <summary>Opens the owner's edit page, switches sharing on or off, and saves.</summary>
    protected async Task SetSharingAsync(string slug, bool share)
    {
        await GotoAsync($"/recipes/{slug}/edit");
        if (share) await Page.Locator("#recipe-public").CheckAsync();
        else await Page.Locator("#recipe-public").UncheckAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Save changes" }).ClickAsync();
        await Expect(Page).ToHaveURLAsync(UrlEndingWith($"/recipes/{slug}"));
        await Expect(Page.Locator(".visibility-pill")).ToHaveTextAsync(share ? "Public" : "Private");
    }

    protected async Task ExpectNotFoundAsync(IPage page) =>
        await Expect(page.GetByRole(AriaRole.Heading, new() { Name = "We couldn't find that page." })).ToBeVisibleAsync();
}
