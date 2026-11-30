using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Recipefy.EndToEnd;

public class RecipeTests : E2ETest
{
    private record RecipeDraft(
        string Title,
        string Category = "Dinner",
        string? Description = null,
        int? Minutes = null,
        int? Servings = null,
        string[]? Ingredients = null,
        string[]? Steps = null)
    {
        public static RecipeDraft New(string name, string category = "Dinner") => new($"{name} {Guid.NewGuid():N}"[..(name.Length + 9)], category);
    }

    // ---------- create ----------

    [Test]
    public async Task Creating_a_recipe_opens_its_page_and_adds_it_to_the_dashboard()
    {
        await RegisterAndSignInAsync(TestUser.New());
        var draft = RecipeDraft.New("Lemon tart", "Dessert") with
        {
            Description = "Bright and buttery.",
            Minutes = 45,
            Servings = 6,
            Ingredients = ["3 lemons", "1 cup sugar"],
            Steps = ["Zest the lemons.", "Bake until set."],
        };

        await Page.GetByRole(AriaRole.Link, new() { Name = "Add a recipe" }).ClickAsync();
        await Expect(Page).ToHaveURLAsync(UrlEndingWith("/recipes/new"));
        await FillRecipeFormAsync(draft);
        await Page.GetByRole(AriaRole.Button, new() { Name = "Save recipe" }).ClickAsync();

        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync(draft.Title);
        await Expect(Page.Locator(".detail-description")).ToHaveTextAsync("Bright and buttery.");
        await Expect(Page.Locator(".detail-facts")).ToContainTextAsync("45 min");
        await Expect(Page.Locator(".detail-facts")).ToContainTextAsync("6 servings");
        await Expect(Page.Locator(".ingredients-list li")).ToHaveTextAsync(["3 lemons", "1 cup sugar"]);
        await Expect(Page.Locator(".instructions-list li p")).ToHaveTextAsync(["Zest the lemons.", "Bake until set."]);
        await Expect(Page.GetByRole(AriaRole.Link, new() { Name = "Edit recipe" })).ToBeVisibleAsync();

        await Page.GetByRole(AriaRole.Link, new() { Name = "Back to all recipes" }).ClickAsync();
        await Expect(Page).ToHaveURLAsync(UrlEndingWith("/dashboard"));
        await Expect(RecipeCard(draft.Title)).ToHaveCountAsync(1);
        await Expect(Page.Locator(".stat-block strong").First).ToHaveTextAsync("1");
    }

    [Test]
    public async Task A_recipe_with_only_a_name_and_category_is_fine()
    {
        await RegisterAndSignInAsync(TestUser.New());
        var draft = RecipeDraft.New("Plain toast", "Breakfast");

        await CreateRecipeAsync(draft);

        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync(draft.Title);
        await Expect(Page.Locator(".ingredients-panel")).ToContainTextAsync("No ingredients listed yet.");
        await Expect(Page.Locator(".instructions-panel")).ToContainTextAsync("No steps written yet.");
    }

    [Test]
    public async Task A_new_user_sees_an_empty_dashboard_that_invites_them_to_add_a_recipe()
    {
        await RegisterAndSignInAsync(TestUser.New());

        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "No recipes yet" })).ToBeVisibleAsync();
        await Page.GetByRole(AriaRole.Link, new() { Name = "Add your first recipe" }).ClickAsync();
        await Expect(Page).ToHaveURLAsync(UrlEndingWith("/recipes/new"));
    }

    [Test]
    public async Task Saving_without_a_name_or_category_explains_what_is_missing()
    {
        await RegisterAndSignInAsync(TestUser.New());
        await GotoAsync("/recipes/new");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Save recipe" }).ClickAsync();

        await Expect(Page.Locator(".validation-message").Filter(new() { HasText = "Recipe name is required." })).ToBeVisibleAsync();
        await Expect(Page.Locator(".validation-message").Filter(new() { HasText = "Please choose a category." })).ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync(UrlEndingWith("/recipes/new"));
    }

    [Test]
    public async Task A_photo_address_must_be_a_web_address()
    {
        await RegisterAndSignInAsync(TestUser.New());
        await GotoAsync("/recipes/new");
        await FillRecipeFormAsync(RecipeDraft.New("Photo test") with { });
        await Page.Locator("#recipe-image").FillAsync("not-a-web-address");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Save recipe" }).ClickAsync();

        await Expect(Page.Locator(".validation-message").Filter(new() { HasText = "Enter a full web address" })).ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync(UrlEndingWith("/recipes/new"));
    }

    [Test]
    public async Task Ingredient_and_step_rows_can_be_added_and_removed()
    {
        await RegisterAndSignInAsync(TestUser.New());
        await GotoAsync("/recipes/new");

        // One row to start with, and it cannot be removed.
        await Expect(Page.GetByLabel("Remove ingredient 1")).ToBeDisabledAsync();
        await Expect(Page.GetByLabel("Remove step 1")).ToBeDisabledAsync();

        await Page.GetByLabel("Ingredient 1", new() { Exact = true }).FillAsync("flour");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Add an ingredient" }).ClickAsync();
        await Page.GetByLabel("Ingredient 2", new() { Exact = true }).FillAsync("eggs");
        await Expect(Page.GetByLabel("Remove ingredient 1")).ToBeEnabledAsync();

        // Removing the first row moves the second one up.
        await Page.GetByLabel("Remove ingredient 1").ClickAsync();
        await Expect(Page.GetByLabel("Ingredient 2", new() { Exact = true })).ToHaveCountAsync(0);
        await Expect(Page.GetByLabel("Ingredient 1", new() { Exact = true })).ToHaveValueAsync("eggs");

        await Page.GetByLabel("Step 1", new() { Exact = true }).FillAsync("mix");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Add a step" }).ClickAsync();
        await Expect(Page.GetByLabel("Step 2", new() { Exact = true })).ToBeVisibleAsync();
    }

    [Test]
    public async Task Two_recipes_with_the_same_name_get_different_addresses()
    {
        await RegisterAndSignInAsync(TestUser.New());
        var draft = RecipeDraft.New("Twin soup");

        var first = await CreateRecipeAsync(draft);
        var second = await CreateRecipeAsync(draft);

        Assert.That(second, Is.Not.EqualTo(first));
        Assert.That(second, Does.EndWith("-2"));
    }

    // ---------- read / who can see what ----------

    [Test]
    public async Task The_dashboard_lists_only_the_signed_in_users_own_recipes()
    {
        await RegisterAndSignInAsync(TestUser.New());
        var mine = RecipeDraft.New("Mine only");
        await CreateRecipeAsync(mine);

        var (otherPage, _) = await NewSignedInVisitorAsync();
        await Expect(otherPage.GetByRole(AriaRole.Heading, new() { Name = "No recipes yet" })).ToBeVisibleAsync();
        await Expect(otherPage.GetByText(mine.Title)).ToHaveCountAsync(0);

        await GotoAsync("/dashboard");
        await Expect(RecipeCard(mine.Title)).ToHaveCountAsync(1);
    }

    [Test]
    public async Task Anyone_with_the_link_can_open_a_recipe_but_only_the_owner_sees_edit_and_delete()
    {
        await RegisterAndSignInAsync(TestUser.New());
        var draft = RecipeDraft.New("Shared stew") with { Ingredients = ["carrots"] };
        var slug = await CreateRecipeAsync(draft);

        var visitor = await NewVisitorPageAsync();
        await GotoAsync($"/recipes/{slug}", visitor);

        await Expect(visitor.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync(draft.Title);
        await Expect(visitor.Locator(".ingredients-list li")).ToHaveTextAsync(["carrots"]);
        await Expect(visitor.GetByRole(AriaRole.Link, new() { Name = "Edit recipe" })).ToHaveCountAsync(0);
        await Expect(visitor.GetByRole(AriaRole.Button, new() { Name = "Delete", Exact = true })).ToHaveCountAsync(0);
        await Expect(visitor.GetByRole(AriaRole.Link, new() { Name = "Sign in to save" })).ToBeVisibleAsync();
    }

    [Test]
    public async Task A_signed_out_visitor_who_opens_the_edit_page_is_sent_to_sign_in()
    {
        await RegisterAndSignInAsync(TestUser.New());
        var slug = await CreateRecipeAsync(RecipeDraft.New("Private edit"));

        var visitor = await NewVisitorPageAsync();
        await GotoAsync($"/recipes/{slug}/edit", visitor);

        await Expect(visitor).ToHaveURLAsync(new Regex($@"/sign-in\?ReturnUrl=%2Frecipes%2F{Regex.Escape(slug)}%2Fedit$"));
    }

    [Test]
    public async Task Another_signed_in_user_cannot_edit_someone_elses_recipe()
    {
        await RegisterAndSignInAsync(TestUser.New());
        var draft = RecipeDraft.New("Not yours");
        var slug = await CreateRecipeAsync(draft);

        var (other, _) = await NewSignedInVisitorAsync();
        await GotoAsync($"/recipes/{slug}", other);
        await Expect(other.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync(draft.Title);
        await Expect(other.GetByRole(AriaRole.Link, new() { Name = "Edit recipe" })).ToHaveCountAsync(0);
        await Expect(other.GetByRole(AriaRole.Button, new() { Name = "Delete", Exact = true })).ToHaveCountAsync(0);

        await GotoAsync($"/recipes/{slug}/edit", other);
        await Expect(other.GetByRole(AriaRole.Heading, new() { Name = "We couldn't find that page." })).ToBeVisibleAsync();
    }

    [Test]
    public async Task The_dashboard_category_tabs_and_search_filter_the_list()
    {
        await RegisterAndSignInAsync(TestUser.New());
        var breakfast = RecipeDraft.New("Morning oats", "Breakfast");
        var dinner = RecipeDraft.New("Evening curry", "Dinner");
        await CreateRecipeAsync(breakfast);
        await CreateRecipeAsync(dinner);
        await GotoAsync("/dashboard");
        await Expect(Page.Locator(".recipe-card")).ToHaveCountAsync(2);

        await Page.GetByRole(AriaRole.Tab, new() { Name = "Breakfast" }).ClickAsync();
        await Expect(RecipeCard(breakfast.Title)).ToHaveCountAsync(1);
        await Expect(RecipeCard(dinner.Title)).ToHaveCountAsync(0);

        await Page.GetByRole(AriaRole.Tab, new() { Name = "All recipes" }).ClickAsync();
        await Expect(Page.Locator(".recipe-card")).ToHaveCountAsync(2);

        await Page.GetByLabel("Search recipes").FillAsync("curry");
        await Expect(RecipeCard(dinner.Title)).ToHaveCountAsync(1);
        await Expect(RecipeCard(breakfast.Title)).ToHaveCountAsync(0);

        await Page.GetByLabel("Search recipes").FillAsync("zzz-nothing-matches");
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "No recipes found just yet" })).ToBeVisibleAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Show all recipes" }).ClickAsync();
        await Expect(Page.Locator(".recipe-card")).ToHaveCountAsync(2);
    }

    // ---------- update ----------

    [Test]
    public async Task Editing_a_recipe_saves_the_changes_and_keeps_its_address()
    {
        await RegisterAndSignInAsync(TestUser.New());
        var draft = RecipeDraft.New("Draft pie", "Dessert") with { Ingredients = ["apples"], Steps = ["slice"] };
        var slug = await CreateRecipeAsync(draft);

        await Page.GetByRole(AriaRole.Link, new() { Name = "Edit recipe" }).ClickAsync();
        await Expect(Page).ToHaveURLAsync(UrlEndingWith($"/recipes/{slug}/edit"));
        await Expect(Page.Locator("#recipe-title")).ToHaveValueAsync(draft.Title);
        await Expect(Page.GetByLabel("Ingredient 1", new() { Exact = true })).ToHaveValueAsync("apples");

        var newTitle = draft.Title + " (improved)";
        await Page.Locator("#recipe-title").FillAsync(newTitle);
        await Page.Locator("#recipe-description").FillAsync("Now with cinnamon.");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Add an ingredient" }).ClickAsync();
        await Page.GetByLabel("Ingredient 2", new() { Exact = true }).FillAsync("cinnamon");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Save changes" }).ClickAsync();

        await Expect(Page).ToHaveURLAsync(UrlEndingWith($"/recipes/{slug}"));
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync(newTitle);
        await Expect(Page.Locator(".detail-description")).ToHaveTextAsync("Now with cinnamon.");
        await Expect(Page.Locator(".ingredients-list li")).ToHaveTextAsync(["apples", "cinnamon"]);
    }

    [Test]
    public async Task Editing_still_requires_a_name()
    {
        await RegisterAndSignInAsync(TestUser.New());
        await CreateRecipeAsync(RecipeDraft.New("Needs a name"));
        await Page.GetByRole(AriaRole.Link, new() { Name = "Edit recipe" }).ClickAsync();

        await Page.Locator("#recipe-title").FillAsync("");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Save changes" }).ClickAsync();

        await Expect(Page.Locator(".validation-message").Filter(new() { HasText = "Recipe name is required." })).ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync(new Regex("/edit$"));
    }

    // ---------- delete ----------

    [Test]
    public async Task Deleting_a_recipe_asks_first_and_then_removes_it()
    {
        await RegisterAndSignInAsync(TestUser.New());
        var draft = RecipeDraft.New("Doomed dish");
        var slug = await CreateRecipeAsync(draft);

        // Changing your mind keeps the recipe.
        await Page.GetByRole(AriaRole.Button, new() { Name = "Delete", Exact = true }).ClickAsync();
        await Expect(Page.GetByText("Delete this recipe?")).ToBeVisibleAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Keep it" }).ClickAsync();
        await Expect(Page.GetByText("Delete this recipe?")).ToHaveCountAsync(0);
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync(draft.Title);

        // Confirming removes it everywhere.
        await Page.GetByRole(AriaRole.Button, new() { Name = "Delete", Exact = true }).ClickAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Yes, delete it" }).ClickAsync();
        await Expect(Page).ToHaveURLAsync(UrlEndingWith("/dashboard"));
        await Expect(RecipeCard(draft.Title)).ToHaveCountAsync(0);
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "No recipes yet" })).ToBeVisibleAsync();

        await GotoAsync($"/recipes/{slug}");
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "We couldn't find that page." })).ToBeVisibleAsync();
    }

    // ---------- helpers ----------

    private ILocator RecipeCard(string title) => Page.Locator(".recipe-card").Filter(new() { HasText = title });

    /// <summary>Fills the create/edit form with the draft (rows are added as needed).</summary>
    private async Task FillRecipeFormAsync(RecipeDraft draft)
    {
        await Page.Locator("#recipe-title").FillAsync(draft.Title);
        if (draft.Description is not null) await Page.Locator("#recipe-description").FillAsync(draft.Description);
        await Page.Locator("#recipe-category").SelectOptionAsync(draft.Category);
        if (draft.Minutes is not null) await Page.Locator("#recipe-minutes").FillAsync(draft.Minutes.ToString()!);
        if (draft.Servings is not null) await Page.Locator("#recipe-servings").FillAsync(draft.Servings.ToString()!);

        await FillRowsAsync(draft.Ingredients, "Ingredient", "Add an ingredient");
        await FillRowsAsync(draft.Steps, "Step", "Add a step");
    }

    private async Task FillRowsAsync(string[]? rows, string label, string addButton)
    {
        for (var index = 0; index < (rows?.Length ?? 0); index++)
        {
            if (index > 0) await Page.GetByRole(AriaRole.Button, new() { Name = addButton }).ClickAsync();
            await Page.GetByLabel($"{label} {index + 1}", new() { Exact = true }).FillAsync(rows![index]);
        }
    }

    /// <summary>Creates the recipe through the form and returns its address (slug) once its page has opened.</summary>
    private async Task<string> CreateRecipeAsync(RecipeDraft draft)
    {
        await GotoAsync("/recipes/new");
        await FillRecipeFormAsync(draft);
        await Page.GetByRole(AriaRole.Button, new() { Name = "Save recipe" }).ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(@"/recipes/(?!new$)[^/]+$"));
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync(draft.Title);
        return new Uri(Page.Url).AbsolutePath.Split('/').Last();
    }
}
