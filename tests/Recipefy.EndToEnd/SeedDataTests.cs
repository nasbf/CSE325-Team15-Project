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
}
