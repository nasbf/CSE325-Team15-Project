using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Recipefy.EndToEnd;

/// <summary>The global catalog (public recipes) and favorites. The catalog is shared by every test in a run, so tests look for their own uniquely named recipes.</summary>
public class CatalogTests : RecipeTestBase
{
    // ---------- who can see what ----------

    [Test]
    public async Task The_share_checkbox_starts_off_and_is_remembered_when_editing()
    {
        await RegisterAndSignInAsync(TestUser.New());
        await GotoAsync("/recipes/new");
        await Expect(Page.Locator("#recipe-public")).Not.ToBeCheckedAsync();

        await CreateRecipeAsync(RecipeDraft.New("Remembered share") with { IsPublic = true });
        await Page.GetByRole(AriaRole.Link, new() { Name = "Edit recipe" }).ClickAsync();

        await Expect(Page.Locator("#recipe-public")).ToBeCheckedAsync();
    }

    [Test]
    public async Task A_recipe_is_private_unless_its_owner_shares_it()
    {
        await RegisterAndSignInAsync(TestUser.New());
        var draft = RecipeDraft.New("Secret sauce");
        var slug = await CreateRecipeAsync(draft);
        await Expect(Page.Locator(".visibility-pill")).ToHaveTextAsync("Private");

        // Not in the catalog, and the link only works for the owner.
        var (other, _) = await NewSignedInVisitorAsync();
        await GotoAsync("/catalog", other);
        await Expect(RecipeCard(draft.Title, other)).ToHaveCountAsync(0);
        await GotoAsync($"/recipes/{slug}", other);
        await ExpectNotFoundAsync(other);

        var visitor = await NewVisitorPageAsync();
        await GotoAsync($"/recipes/{slug}", visitor);
        await ExpectNotFoundAsync(visitor);

        // The owner still sees it.
        await GotoAsync($"/recipes/{slug}");
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync(draft.Title);
    }

    [Test]
    public async Task A_shared_recipe_shows_up_in_the_catalog_for_everyone_with_its_author()
    {
        var owner = TestUser.New();
        await RegisterAndSignInAsync(owner);
        var draft = RecipeDraft.New("Shared salad", "Lunch") with { IsPublic = true, Ingredients = ["lettuce"] };
        var slug = await CreateRecipeAsync(draft);
        await Expect(Page.Locator(".visibility-pill")).ToHaveTextAsync("Public");

        // A signed-out visitor can browse the catalog and open the recipe.
        var visitor = await NewVisitorPageAsync();
        await GotoAsync("/catalog", visitor);
        await Expect(RecipeCard(draft.Title, visitor)).ToHaveCountAsync(1);
        await Expect(RecipeCard(draft.Title, visitor)).ToContainTextAsync($"by {owner.Username}");

        await RecipeCard(draft.Title, visitor).GetByRole(AriaRole.Link, new() { Name = draft.Title, Exact = true }).ClickAsync();
        await Expect(visitor).ToHaveURLAsync(UrlEndingWith($"/recipes/{slug}"));
        await Expect(visitor.Locator(".detail-category")).ToContainTextAsync($"BY {owner.Username.ToUpperInvariant()}");
        await Expect(visitor.Locator(".ingredients-list li")).ToHaveTextAsync(["lettuce"]);

        // So can another signed-in user, who gets no edit or delete buttons.
        var (other, _) = await NewSignedInVisitorAsync();
        await GotoAsync("/catalog", other);
        await Expect(RecipeCard(draft.Title, other)).ToHaveCountAsync(1);
        await GotoAsync($"/recipes/{slug}", other);
        await Expect(other.GetByRole(AriaRole.Link, new() { Name = "Edit recipe" })).ToHaveCountAsync(0);
        await Expect(other.GetByRole(AriaRole.Button, new() { Name = "Delete", Exact = true })).ToHaveCountAsync(0);
    }

    [Test]
    public async Task The_owner_can_stop_and_resume_sharing()
    {
        await RegisterAndSignInAsync(TestUser.New());
        var draft = RecipeDraft.New("On and off", "Snack") with { IsPublic = true };
        var slug = await CreateRecipeAsync(draft);
        var (other, _) = await NewSignedInVisitorAsync();
        await GotoAsync("/catalog", other);
        await Expect(RecipeCard(draft.Title, other)).ToHaveCountAsync(1);

        await SetSharingAsync(slug, share: false);
        await GotoAsync("/catalog", other);
        await Expect(RecipeCard(draft.Title, other)).ToHaveCountAsync(0);
        await GotoAsync($"/recipes/{slug}", other);
        await ExpectNotFoundAsync(other);

        await SetSharingAsync(slug, share: true);
        await GotoAsync("/catalog", other);
        await Expect(RecipeCard(draft.Title, other)).ToHaveCountAsync(1);
    }

    // ---------- favorites ----------

    [Test]
    public async Task Hearting_a_catalog_recipe_adds_it_to_the_users_dashboard_favorites()
    {
        var owner = TestUser.New();
        await RegisterAndSignInAsync(owner);
        var draft = RecipeDraft.New("Favorite pie", "Dessert") with { IsPublic = true };
        await CreateRecipeAsync(draft);

        var (fan, _) = await NewSignedInVisitorAsync();
        await GotoAsync("/catalog", fan);
        await Expect(Heart(draft.Title, fan)).ToHaveAttributeAsync("aria-pressed", "false");
        await Heart(draft.Title, fan).ClickAsync();
        await Expect(Heart(draft.Title, fan)).ToHaveAttributeAsync("aria-pressed", "true");

        // It is not one of the fan's own recipes, but it shows under Favorites, with its author.
        await GotoAsync("/dashboard", fan);
        await Expect(RecipeCard(draft.Title, fan)).ToHaveCountAsync(0);
        await fan.GetByRole(AriaRole.Button, new() { Name = "Favorites", Exact = true }).ClickAsync();
        await Expect(RecipeCard(draft.Title, fan)).ToHaveCountAsync(1);
        await Expect(RecipeCard(draft.Title, fan)).ToContainTextAsync($"by {owner.Username}");

        // It is still hearted after reloading the catalog; un-hearting removes it from Favorites.
        await GotoAsync("/catalog", fan);
        await Expect(Heart(draft.Title, fan)).ToHaveAttributeAsync("aria-pressed", "true");
        await Heart(draft.Title, fan).ClickAsync();
        await Expect(Heart(draft.Title, fan)).ToHaveAttributeAsync("aria-pressed", "false");
        await GotoAsync("/dashboard", fan);
        await fan.GetByRole(AriaRole.Button, new() { Name = "Favorites", Exact = true }).ClickAsync();
        await Expect(fan.GetByRole(AriaRole.Heading, new() { Name = "No favorites yet" })).ToBeVisibleAsync();
    }

    [Test]
    public async Task Favorites_can_also_be_added_and_removed_from_the_recipe_page()
    {
        await RegisterAndSignInAsync(TestUser.New());
        var draft = RecipeDraft.New("Page favorite") with { IsPublic = true };
        var slug = await CreateRecipeAsync(draft);

        var (fan, _) = await NewSignedInVisitorAsync();
        await GotoAsync($"/recipes/{slug}", fan);
        await fan.GetByRole(AriaRole.Button, new() { Name = "Add to favorites" }).ClickAsync();
        await Expect(fan.GetByRole(AriaRole.Button, new() { Name = "Saved to favorites" })).ToHaveAttributeAsync("aria-pressed", "true");

        await GotoAsync("/dashboard", fan);
        await fan.GetByRole(AriaRole.Button, new() { Name = "Favorites", Exact = true }).ClickAsync();
        await Expect(RecipeCard(draft.Title, fan)).ToHaveCountAsync(1);

        await GotoAsync($"/recipes/{slug}", fan);
        await fan.GetByRole(AriaRole.Button, new() { Name = "Saved to favorites" }).ClickAsync();
        await Expect(fan.GetByRole(AriaRole.Button, new() { Name = "Add to favorites" })).ToBeVisibleAsync();
    }

    [Test]
    public async Task Users_can_favorite_their_own_recipes_too()
    {
        await RegisterAndSignInAsync(TestUser.New());
        var draft = RecipeDraft.New("My own favorite");
        await CreateRecipeAsync(draft);

        await GotoAsync("/dashboard");
        await Heart(draft.Title).ClickAsync();
        await Expect(Heart(draft.Title)).ToHaveAttributeAsync("aria-pressed", "true");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Favorites", Exact = true }).ClickAsync();
        await Expect(RecipeCard(draft.Title)).ToHaveCountAsync(1);
    }

    [Test]
    public async Task A_signed_out_visitor_who_hearts_a_recipe_is_asked_to_sign_in_and_comes_back_to_the_catalog()
    {
        await RegisterAndSignInAsync(TestUser.New());
        var draft = RecipeDraft.New("Needs an account") with { IsPublic = true };
        await CreateRecipeAsync(draft);
        var (_, member) = await NewSignedInVisitorAsync();

        var visitor = await NewVisitorPageAsync();
        await GotoAsync("/catalog", visitor);
        await Heart(draft.Title, visitor).ClickAsync();

        await Expect(visitor).ToHaveURLAsync(new Regex(@"/sign-in\?ReturnUrl=%2Fcatalog$"));
        await SubmitSignInFormAsync(member.Email, member.Password, visitor);
        await Expect(visitor).ToHaveURLAsync(UrlEndingWith("/catalog"));
        await Expect(RecipeCard(draft.Title, visitor)).ToHaveCountAsync(1);
    }

    [Test]
    public async Task Sample_recipes_open_for_everyone_but_cannot_be_favorited()
    {
        await RegisterAndSignInAsync(TestUser.New());

        await GotoAsync("/recipes/miso-salmon-bowl");

        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToHaveTextAsync("Miso salmon bowl");
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Add to favorites" })).ToHaveCountAsync(0);
    }

    // ---------- changes that affect other people's views ----------

    [Test]
    public async Task A_recipe_that_goes_private_leaves_other_peoples_favorites_and_returns_when_shared_again()
    {
        await RegisterAndSignInAsync(TestUser.New());
        var draft = RecipeDraft.New("Comes and goes") with { IsPublic = true };
        var slug = await CreateRecipeAsync(draft);

        var (fan, _) = await NewSignedInVisitorAsync();
        await GotoAsync("/catalog", fan);
        await Heart(draft.Title, fan).ClickAsync();
        await Expect(Heart(draft.Title, fan)).ToHaveAttributeAsync("aria-pressed", "true");

        await SetSharingAsync(slug, share: false);
        await ExpectFavoriteCountAsync(fan, draft.Title, 0);

        await SetSharingAsync(slug, share: true);
        await ExpectFavoriteCountAsync(fan, draft.Title, 1);
    }

    [Test]
    public async Task Deleting_a_shared_recipe_removes_it_from_the_catalog_and_from_favorites()
    {
        await RegisterAndSignInAsync(TestUser.New());
        var draft = RecipeDraft.New("Soon gone") with { IsPublic = true };
        var slug = await CreateRecipeAsync(draft);

        var (fan, _) = await NewSignedInVisitorAsync();
        await GotoAsync("/catalog", fan);
        await Heart(draft.Title, fan).ClickAsync();
        await Expect(Heart(draft.Title, fan)).ToHaveAttributeAsync("aria-pressed", "true");

        await GotoAsync($"/recipes/{slug}");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Delete", Exact = true }).ClickAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Yes, delete it" }).ClickAsync();
        await Expect(Page).ToHaveURLAsync(UrlEndingWith("/dashboard"));

        await GotoAsync("/catalog", fan);
        await Expect(RecipeCard(draft.Title, fan)).ToHaveCountAsync(0);
        await ExpectFavoriteCountAsync(fan, draft.Title, 0);
    }

    // ---------- browsing the catalog ----------

    [Test]
    public async Task The_catalog_can_be_filtered_by_category_and_searched()
    {
        await RegisterAndSignInAsync(TestUser.New());
        var breakfast = RecipeDraft.New("Catalog granola", "Breakfast") with { IsPublic = true };
        var dinner = RecipeDraft.New("Catalog lasagna", "Dinner") with { IsPublic = true };
        await CreateRecipeAsync(breakfast);
        await CreateRecipeAsync(dinner);

        var visitor = await NewVisitorPageAsync();
        await GotoAsync("/catalog", visitor);
        await Expect(RecipeCard(breakfast.Title, visitor)).ToHaveCountAsync(1);
        await Expect(RecipeCard(dinner.Title, visitor)).ToHaveCountAsync(1);

        await visitor.GetByRole(AriaRole.Tab, new() { Name = "Breakfast" }).ClickAsync();
        await Expect(RecipeCard(breakfast.Title, visitor)).ToHaveCountAsync(1);
        await Expect(RecipeCard(dinner.Title, visitor)).ToHaveCountAsync(0);

        await visitor.GetByRole(AriaRole.Tab, new() { Name = "All recipes" }).ClickAsync();
        await visitor.GetByLabel("Search the catalog").FillAsync(dinner.Title);
        await Expect(RecipeCard(dinner.Title, visitor)).ToHaveCountAsync(1);
        await Expect(RecipeCard(breakfast.Title, visitor)).ToHaveCountAsync(0);

        await visitor.GetByLabel("Search the catalog").FillAsync("zzz-nothing-matches");
        await Expect(visitor.GetByRole(AriaRole.Heading, new() { Name = "No recipes found just yet" })).ToBeVisibleAsync();
        await visitor.GetByRole(AriaRole.Button, new() { Name = "Show all recipes" }).ClickAsync();
        await Expect(RecipeCard(dinner.Title, visitor)).ToHaveCountAsync(1);
    }

    // ---------- helpers ----------

    /// <summary>Opens the owner's edit page, switches sharing on or off, and saves.</summary>
    private async Task SetSharingAsync(string slug, bool share)
    {
        await GotoAsync($"/recipes/{slug}/edit");
        if (share) await Page.Locator("#recipe-public").CheckAsync();
        else await Page.Locator("#recipe-public").UncheckAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Save changes" }).ClickAsync();
        await Expect(Page).ToHaveURLAsync(UrlEndingWith($"/recipes/{slug}"));
        await Expect(Page.Locator(".visibility-pill")).ToHaveTextAsync(share ? "Public" : "Private");
    }

    /// <summary>Checks whether a recipe is listed under the user's dashboard Favorites.</summary>
    private async Task ExpectFavoriteCountAsync(IPage page, string title, int count)
    {
        await GotoAsync("/dashboard", page);
        var favoritesButton = page.GetByRole(AriaRole.Button, new() { Name = "Favorites", Exact = true });
        await favoritesButton.ClickAsync();

        // Wait until the page has switched to the favorites view. Without this, "0 cards" can pass
        // before the favorites have even been shown.
        await Expect(favoritesButton).ToHaveAttributeAsync("aria-pressed", "true");
        await Expect(RecipeCard(title, page)).ToHaveCountAsync(count);
    }
}
