using Microsoft.Playwright;

namespace Recipefy.EndToEnd;

/// <summary>
/// The demo data (Data/SeedData.cs): four cooks, ten recipes each, eight of them public. These tests run against
/// their own copy of the app started with <c>Database:Seed</c> on; every other test class uses an empty database.
/// </summary>
public class SeedDataTests : RecipeTestBase
{
    private const string DemoPassword = "Qwerty12345.";

    private const string Santi = "santi.chaparro280@gmail.com";
    private const string Mauricio = "maureyes.dev@gmail.com";
    private const string Lmvt = "lmvt.07@gmail.com";
    private const string Nasbf = "nasbf@gmail.com";

    private static readonly string[] Cooks = [Santi, Mauricio, Lmvt, Nasbf];

    private static readonly string[] PrivateRecipes =
    [
        "Abuela's empanadas", "Midnight hot chocolate",
        "Family BBQ sauce", "Late night ramen upgrade",
        "Mom's lasagna", "Peanut butter energy bites",
        "Dad's chili", "Homemade granola",
    ];

    private static readonly AppInstance SeededApp = new();

    [OneTimeSetUp]
    public async Task StartSeededApp() => await SeededApp.StartAsync(seed: true);

    [OneTimeTearDown]
    public void StopSeededApp() => SeededApp.Stop();

    public override BrowserNewContextOptions ContextOptions() => new() { BaseURL = SeededApp.BaseUrl };

    private async Task SignInAsync(string email, IPage? page = null)
    {
        page ??= Page;
        await GotoAsync("/sign-in", page);
        await SubmitSignInFormAsync(email, DemoPassword, page);
        await Expect(page).ToHaveURLAsync(UrlEndingWith("/dashboard"));
    }

    /// <summary>Fails if any picture on the page didn't load (a broken address leaves it with no width).</summary>
    private async Task ExpectPicturesLoadedAsync(IPage? page = null)
    {
        page ??= Page;
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
        var pictures = await page.EvaluateAsync<string[]>(
            "() => Array.from(document.images).map(image => (image.complete && image.naturalWidth > 0 ? 'ok ' : 'BROKEN ') + image.getAttribute('src'))");

        Assert.That(pictures, Is.Not.Empty, "the page shows no pictures at all");
        Assert.That(pictures.Where(picture => picture.StartsWith("BROKEN")), Is.Empty);
    }

    [Test]
    public async Task The_landing_page_picture_loads()
    {
        await GotoAsync("/");

        await ExpectPicturesLoadedAsync();
    }

    [Test]
    public async Task The_dashboard_pictures_load()
    {
        await SignInAsync(Mauricio);

        await ExpectPicturesLoadedAsync();
    }

    [Test]
    public async Task The_catalog_pictures_load()
    {
        await GotoAsync("/catalog");

        await ExpectPicturesLoadedAsync();
    }

    [Test]
    public async Task A_sample_recipe_page_picture_loads()
    {
        await GotoAsync("/recipes/lemon-ricotta-pasta");

        await ExpectPicturesLoadedAsync();
    }

    [TestCase(Santi)]
    [TestCase(Mauricio)]
    [TestCase(Lmvt)]
    [TestCase(Nasbf)]
    public async Task Each_demo_cook_signs_in_with_the_shared_password_and_has_ten_recipes_eight_of_them_public(string email)
    {
        await SignInAsync(email);

        await Expect(Page.Locator(".recipe-card")).ToHaveCountAsync(10);
        await Expect(Page.Locator(".recipe-visibility")).ToHaveCountAsync(8);
    }

    [Test]
    public async Task The_catalog_lists_the_thirty_two_public_recipes_from_all_four_cooks_and_no_private_ones()
    {
        await GotoAsync("/catalog");

        await Expect(Page.Locator(".recipe-card")).ToHaveCountAsync(32);
        foreach (var title in PrivateRecipes) await Expect(RecipeCard(title)).ToHaveCountAsync(0);

        await Expect(RecipeCard("Arepas con queso")).ToContainTextAsync("santi");
        await Expect(RecipeCard("Fluffy buttermilk pancakes")).ToContainTextAsync("maureyes");
        await Expect(RecipeCard("Shakshuka")).ToContainTextAsync("lmvt");
        await Expect(RecipeCard("Chocolate chip cookies")).ToContainTextAsync("nasbf");
    }

    [Test]
    public async Task A_private_demo_recipe_is_only_viewable_by_its_owner()
    {
        var other = await NewVisitorPageAsync();
        await SignInAsync(Mauricio, other);
        await GotoAsync("/recipes/abuela-s-empanadas", other);
        await ExpectNotFoundAsync(other);

        await SignInAsync(Santi);
        await GotoAsync("/recipes/abuela-s-empanadas");
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Abuela's empanadas" })).ToBeVisibleAsync();
        await Expect(Page.Locator(".visibility-pill")).ToHaveTextAsync("Private");
    }

    [Test]
    public async Task A_cook_can_favorite_another_cooks_public_recipe()
    {
        await SignInAsync(Lmvt);
        await GotoAsync("/catalog");
        await Heart("Chocolate chip cookies").ClickAsync();
        await Expect(Heart("Chocolate chip cookies")).ToHaveAttributeAsync("aria-pressed", "true");
    }

    [Test]
    public async Task A_guest_must_sign_in_to_save_unchecked_ingredients()
    {
        await GotoAsync("/");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Mark ingredients you already have" }).ClickAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Show unchecked ingredients (6)" }).ClickAsync();

        await Expect(Page.GetByRole(AriaRole.Link, new() { Name = "Sign in to save ingredients" })).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Add unchecked ingredients to shopping list" })).ToHaveCountAsync(0);
    }

    [Test]
    public async Task A_legacy_recipe_with_text_ingredients_can_save_them_to_the_shopping_list()
    {
        await SignInAsync(Nasbf);
        await GotoAsync("/recipes/arepas-con-queso");

        await Expect(Page.Locator(".ingredients-list li")).ToHaveCountAsync(5);
        await Page.GetByRole(AriaRole.Button, new() { Name = "Mark ingredients you already have" }).ClickAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Show unchecked ingredients (5)" }).ClickAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Add unchecked ingredients to shopping list" }).ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Status)).ToContainTextAsync("5 ingredients added");

        await GotoAsync("/shopping-list");
        await Expect(Page.Locator(".shopping-item-name").Filter(new() { HasText = "2 cups pre-cooked white corn flour" })).ToHaveCountAsync(1);
        await Expect(Page.Locator(".shopping-item-name").Filter(new() { HasText = "200 g mozzarella, sliced" })).ToHaveCountAsync(1);
    }

    [Test]
    public async Task A_cook_can_save_unchecked_ingredients_and_combine_matching_units()
    {
        await SignInAsync(Nasbf);
        await GotoAsync("/");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Mark ingredients you already have" }).ClickAsync();
        await Page.Locator(".ingredient-selection input").Nth(1).CheckAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Show unchecked ingredients (5)" }).ClickAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Add unchecked ingredients to shopping list" }).ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Status)).ToContainTextAsync("5 ingredients added");

        await GotoAsync("/shopping-list");
        await Expect(Page.Locator(".shopping-list-items li")).ToHaveCountAsync(5);
        await Expect(Page.Locator(".shopping-item-name").Filter(new() { HasText = "Egg" })).ToHaveCountAsync(0);
        await Expect(Page.Locator(".shopping-list-card > header h2")).ToHaveTextAsync("My shopping list");

        await Page.Locator(".shopping-list-name-edit").ClickAsync();
        await Page.GetByLabel("Shopping list name").FillAsync("Weekly groceries");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Save", Exact = true }).ClickAsync();
        await Expect(Page.Locator(".shopping-list-card > header h2")).ToHaveTextAsync("Weekly groceries");
        await Page.ReloadAsync();
        await Expect(Page.Locator(".shopping-list-card > header h2")).ToHaveTextAsync("Weekly groceries");

        await GotoAsync("/");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Mark ingredients you already have" }).ClickAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Show unchecked ingredients (6)" }).ClickAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Add unchecked ingredients to shopping list" }).ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Status)).ToContainTextAsync("6 ingredients added");

        await GotoAsync("/shopping-list");
        await Expect(Page.Locator(".shopping-list-items li")).ToHaveCountAsync(6);
        await Expect(Page.Locator(".shopping-list-card > header h2")).ToHaveTextAsync("Weekly groceries");
        var tortillas = Page.Locator(".shopping-list-items li")
            .Filter(new() { HasText = "Corn tortillas" })
            .Locator(".shopping-item-quantity");
        await Expect(tortillas).ToContainTextAsync("8");
        await Expect(tortillas).ToContainTextAsync("pieces");
    }
}
