using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Recipefy.EndToEnd;

/// <summary>
/// The shopping list: ticking off the ingredients you already have, saving the rest, and the list page.
/// The ingredient picker lives on the landing page and shows the first saved recipe (Huevos rancheros, six
/// ingredients), which only exists in the demo data, so these tests run against their own copy of the app started
/// with <c>Database:Seed</c> on. Every test signs up its own cook, so shopping lists never leak between tests.
/// </summary>
public class ShoppingListTests : RecipeTestBase
{
    private const string MarkButton = "Mark ingredients you already have";
    private const string AddButton = "Add unchecked ingredients to shopping list";
    private const string EverythingOnHand = "Everything is marked as already on hand.";

    /// <summary>What the six Huevos rancheros ingredients become on the list: name, then quantity and unit.</summary>
    private static readonly (string Name, string Quantity)[] OnePortion =
    [
        ("Corn tortillas", @"4\s*pieces"),
        ("Egg", @"4\s*pieces"),
        ("Crushed tomatoes", @"400\s*g"),
        ("Chipotle in adobo", @"1\s*piece"),
        ("Onion", @"0\.5\s*piece"),
        ("Garlic", @"2\s*cloves"),
    ];

    private static readonly AppInstance SeededApp = new();

    [OneTimeSetUp]
    public async Task StartSeededApp() => await SeededApp.StartAsync(seed: true);

    [OneTimeTearDown]
    public void StopSeededApp() => SeededApp.Stop();

    public override BrowserNewContextOptions ContextOptions() => new() { BaseURL = SeededApp.BaseUrl };

    // ---------- steps ----------

    private ILocator Mark(string ingredient, IPage? page = null) =>
        (page ?? Page).Locator(".ingredient-selection").Filter(new() { HasText = ingredient }).Locator("input");

    private ILocator ListRow(string ingredient, IPage? page = null) =>
        (page ?? Page).Locator(".shopping-list-items li").Filter(new() { HasText = ingredient });

    private static ILocator ShowUnchecked(IPage page, int count) =>
        page.GetByRole(AriaRole.Button, new() { Name = $"Show unchecked ingredients ({count})" });

    private async Task StartMarkingAsync(IPage? page = null)
    {
        page ??= Page;
        await GotoAsync("/", page);
        await page.GetByRole(AriaRole.Button, new() { Name = MarkButton }).ClickAsync();
    }

    /// <summary>Opens the landing page, marks the given ingredients as already on hand and shows what is left.</summary>
    private async Task PreviewAsync(string[] alreadyHave, IPage? page = null)
    {
        page ??= Page;
        await StartMarkingAsync(page);
        foreach (var ingredient in alreadyHave) await Mark(ingredient, page).CheckAsync();
        await ShowUnchecked(page, 6 - alreadyHave.Length).ClickAsync();
    }

    /// <summary>Adds everything except what the cook already has, and waits for the confirmation.</summary>
    private async Task AddToListAsync(string[] alreadyHave, IPage? page = null)
    {
        page ??= Page;
        await PreviewAsync(alreadyHave, page);
        await page.GetByRole(AriaRole.Button, new() { Name = AddButton }).ClickAsync();
        await Expect(page.GetByRole(AriaRole.Status)).ToContainTextAsync("added to your shopping list");
    }

    private async Task<TestUser> SignedInCookAsync(IPage? page = null)
    {
        var user = TestUser.New();
        await RegisterAndSignInAsync(user, page);
        return user;
    }

    private async Task ExpectListAsync((string Name, string Quantity)[] items, IPage? page = null)
    {
        page ??= Page;
        await Expect(page.Locator(".shopping-list-items li")).ToHaveCountAsync(items.Length);
        foreach (var (name, quantity) in items)
        {
            await Expect(ListRow(name, page)).ToHaveCountAsync(1);
            await Expect(ListRow(name, page).Locator(".shopping-item-quantity"))
                .ToHaveTextAsync(new Regex($@"^\s*{quantity}\s*$"));
        }
    }

    // ---------- the page and how to get there ----------

    [Test]
    public async Task The_shopping_list_is_for_signed_in_users()
    {
        await GotoAsync("/shopping-list");

        await Expect(Page).ToHaveURLAsync(new Regex(@"/sign-in\?ReturnUrl=%2Fshopping-list$"));
    }

    [Test]
    public async Task A_new_cook_is_invited_to_fill_the_list()
    {
        await SignedInCookAsync();
        await GotoAsync("/shopping-list");

        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Shopping list", Level = 1 })).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Your list is waiting to be filled." })).ToBeVisibleAsync();
        await Expect(Page.Locator(".shopping-list-card")).ToHaveCountAsync(0);

        await Page.GetByRole(AriaRole.Link, new() { Name = "Browse recipes" }).ClickAsync();
        await Expect(Page).ToHaveURLAsync(UrlEndingWith("/dashboard"));
    }

    [Test]
    public async Task The_dashboard_sidebar_opens_the_shopping_list_and_a_link_leads_back()
    {
        await SignedInCookAsync();

        await Page.GetByRole(AriaRole.Link, new() { Name = "Shopping list", Exact = true }).ClickAsync();
        await Expect(Page).ToHaveURLAsync(UrlEndingWith("/shopping-list"));
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Shopping list", Level = 1 })).ToBeVisibleAsync();

        await Page.GetByRole(AriaRole.Link, new() { Name = "Back to your kitchen" }).ClickAsync();
        await Expect(Page).ToHaveURLAsync(UrlEndingWith("/dashboard"));
    }

    [Test]
    public async Task A_sample_recipe_shows_its_own_ingredients_and_can_be_shopped()
    {
        await GotoAsync("/recipes/lemon-ricotta-pasta");

        await Expect(Page.Locator(".ingredients-list li").First).ToContainTextAsync("rigatoni");
        await Expect(Page.Locator(".ingredients-panel")).Not.ToContainTextAsync("Corn tortillas");
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = MarkButton })).ToBeVisibleAsync();
    }

    [Test]
    public async Task A_sample_recipe_saves_its_text_ingredients_to_the_shopping_list()
    {
        await SignedInCookAsync();
        await GotoAsync("/recipes/lemon-ricotta-pasta");

        await Page.GetByRole(AriaRole.Button, new() { Name = MarkButton }).ClickAsync();
        await ShowUnchecked(Page, 8).ClickAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = AddButton }).ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Status)).ToContainTextAsync("8 ingredients added");

        await GotoAsync("/shopping-list");
        await Expect(Page.Locator(".shopping-item-name")).ToHaveCountAsync(8);
        await Expect(Page.Locator(".shopping-item-name").Filter(new() { HasText = "12 oz rigatoni or your favorite short pasta" })).ToHaveCountAsync(1);
    }

    // ---------- choosing what you already have ----------

    [Test]
    public async Task The_recipe_shows_all_of_its_ingredients_before_anything_is_marked()
    {
        await GotoAsync("/");

        await Expect(Page.Locator(".ingredients-list li")).ToHaveCountAsync(6);
        await Expect(Page.Locator(".ingredients-list")).ToContainTextAsync("4 corn tortillas");
        await Expect(Page.Locator(".ingredients-list")).ToContainTextAsync("2 cloves garlic");
        await Expect(Page.Locator(".ingredient-selection")).ToHaveCountAsync(0);
    }

    [Test]
    public async Task Marking_ingredients_updates_the_count_and_cancel_starts_over()
    {
        await StartMarkingAsync();
        await Expect(Page.Locator(".ingredient-selection")).ToHaveCountAsync(6);
        await Expect(ShowUnchecked(Page, 6)).ToBeVisibleAsync();

        await Mark("Egg").CheckAsync();
        await Mark("Garlic").CheckAsync();
        await Expect(ShowUnchecked(Page, 4)).ToBeVisibleAsync();

        await Mark("Garlic").UncheckAsync();
        await Expect(ShowUnchecked(Page, 5)).ToBeVisibleAsync();

        await Page.GetByRole(AriaRole.Button, new() { Name = "Cancel" }).ClickAsync();
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = MarkButton })).ToBeVisibleAsync();

        await Page.GetByRole(AriaRole.Button, new() { Name = MarkButton }).ClickAsync();
        await Expect(ShowUnchecked(Page, 6)).ToBeVisibleAsync();
    }

    [Test]
    public async Task The_preview_shows_only_what_is_still_needed_and_editing_keeps_the_ticks()
    {
        await PreviewAsync(["Egg", "Garlic"]);

        var preview = Page.Locator(".unchecked-ingredient-preview");
        await Expect(preview.GetByRole(AriaRole.Heading, new() { Name = "Ingredients to shop for" })).ToBeVisibleAsync();
        await Expect(preview.Locator("li")).ToHaveCountAsync(4);
        await Expect(preview).ToContainTextAsync("4 corn tortillas");
        await Expect(preview).Not.ToContainTextAsync("4 eggs");
        await Expect(preview).Not.ToContainTextAsync("garlic");

        await preview.GetByRole(AriaRole.Button, new() { Name = "Edit selection" }).ClickAsync();
        await Expect(Mark("Egg")).ToBeCheckedAsync();
        await Expect(Mark("Garlic")).ToBeCheckedAsync();
        await Expect(Mark("Onion")).Not.ToBeCheckedAsync();
        await Expect(ShowUnchecked(Page, 4)).ToBeVisibleAsync();
    }

    [Test]
    public async Task Having_everything_already_means_there_is_nothing_to_add()
    {
        await SignedInCookAsync();
        await PreviewAsync(OnePortion.Select(item => item.Name).ToArray());

        await Expect(Page.GetByText(EverythingOnHand)).ToBeVisibleAsync();
        await Expect(Page.Locator(".unchecked-ingredient-preview li")).ToHaveCountAsync(0);
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = AddButton })).ToHaveCountAsync(0);
    }

    // ---------- saving to the list ----------

    [Test]
    public async Task A_guest_can_plan_but_is_asked_to_sign_in_to_save_and_comes_back_to_the_landing_page()
    {
        var (_, cook) = await NewSignedInVisitorAsync();

        await PreviewAsync(["Egg"]);
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = AddButton })).ToHaveCountAsync(0);
        await Page.GetByRole(AriaRole.Link, new() { Name = "Sign in to save ingredients" }).ClickAsync();

        await Expect(Page).ToHaveURLAsync(new Regex(@"/sign-in\?ReturnUrl=%2F$"));
        await SubmitSignInFormAsync(cook.Email, cook.Password);

        await Expect(Page).ToHaveURLAsync(new Regex($@"^{Regex.Escape(SeededApp.BaseUrl)}/$"));
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = MarkButton })).ToBeVisibleAsync();
    }

    [Test]
    public async Task Saving_the_unchecked_ingredients_puts_them_on_the_shopping_list_with_their_amounts()
    {
        await SignedInCookAsync();
        await PreviewAsync(["Egg"]);
        await Page.GetByRole(AriaRole.Button, new() { Name = AddButton }).ClickAsync();

        await Expect(Page.GetByRole(AriaRole.Status)).ToContainTextAsync("5 ingredients added to your shopping list.");
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = AddButton })).ToHaveCountAsync(0);

        await Page.GetByRole(AriaRole.Link, new() { Name = "View shopping list" }).ClickAsync();
        await Expect(Page).ToHaveURLAsync(UrlEndingWith("/shopping-list"));
        await Expect(Page.Locator(".shopping-list-card > header h2")).ToHaveTextAsync("My shopping list");
        await Expect(Page.Locator(".shopping-list-card > header span")).ToHaveTextAsync("5 items");
        await ExpectListAsync(OnePortion.Where(item => item.Name != "Egg").ToArray());
    }

    [Test]
    public async Task Saving_everything_lists_all_six_ingredients()
    {
        await SignedInCookAsync();
        await AddToListAsync([]);

        await GotoAsync("/shopping-list");
        await Expect(Page.Locator(".shopping-list-card > header span")).ToHaveTextAsync("6 items");
        await ExpectListAsync(OnePortion);
        await Expect(Page.Locator(".shopping-item-checked")).ToHaveCountAsync(0);
    }

    [Test]
    public async Task A_single_ingredient_is_worded_in_the_singular()
    {
        await SignedInCookAsync();
        await AddToListAsync(["Corn tortillas", "Egg", "Crushed tomatoes", "Chipotle in adobo", "Onion"]);

        await Expect(Page.GetByRole(AriaRole.Status)).ToContainTextAsync("1 ingredient added to your shopping list.");
        await GotoAsync("/shopping-list");
        await Expect(Page.Locator(".shopping-list-card > header span")).ToHaveTextAsync("1 item");
        await ExpectListAsync([("Garlic", @"2\s*cloves")]);
    }

    [Test]
    public async Task Saving_the_same_recipe_again_adds_up_the_matching_amounts()
    {
        await SignedInCookAsync();
        await AddToListAsync([]);
        await AddToListAsync([]);

        await GotoAsync("/shopping-list");
        await Expect(Page.Locator(".shopping-list-card")).ToHaveCountAsync(1);
        await Expect(Page.Locator(".shopping-list-card > header span")).ToHaveTextAsync("6 items");
        await ExpectListAsync(
        [
            ("Corn tortillas", @"8\s*pieces"),
            ("Egg", @"8\s*pieces"),
            ("Crushed tomatoes", @"800\s*g"),
            ("Chipotle in adobo", @"2\s*piece"),
            ("Onion", @"1\s*piece"),
            ("Garlic", @"4\s*cloves"),
        ]);
    }

    [Test]
    public async Task Saving_only_some_ingredients_later_adds_to_what_is_already_there()
    {
        await SignedInCookAsync();
        await AddToListAsync(["Corn tortillas", "Crushed tomatoes", "Chipotle in adobo", "Onion", "Garlic"]);
        await GotoAsync("/shopping-list");
        await ExpectListAsync([("Egg", @"4\s*pieces")]);

        await AddToListAsync(["Egg", "Crushed tomatoes", "Chipotle in adobo", "Onion", "Garlic"]);
        await GotoAsync("/shopping-list");
        await ExpectListAsync([("Egg", @"4\s*pieces"), ("Corn tortillas", @"4\s*pieces")]);

        await AddToListAsync(["Corn tortillas", "Crushed tomatoes", "Chipotle in adobo", "Onion", "Garlic"]);
        await GotoAsync("/shopping-list");
        await ExpectListAsync([("Egg", @"8\s*pieces"), ("Corn tortillas", @"4\s*pieces")]);
    }

    // ---------- whose list it is ----------

    [Test]
    public async Task Each_cook_has_their_own_shopping_list()
    {
        await SignedInCookAsync();
        await AddToListAsync([]);

        var (other, _) = await NewSignedInVisitorAsync();
        await GotoAsync("/shopping-list", other);
        await Expect(other.GetByRole(AriaRole.Heading, new() { Name = "Your list is waiting to be filled." })).ToBeVisibleAsync();
        await Expect(other.Locator(".shopping-list-items li")).ToHaveCountAsync(0);

        await AddToListAsync(["Egg", "Onion", "Garlic", "Chipotle in adobo", "Crushed tomatoes"], other);
        await GotoAsync("/shopping-list", other);
        await ExpectListAsync([("Corn tortillas", @"4\s*pieces")], other);

        await GotoAsync("/shopping-list");
        await ExpectListAsync(OnePortion);
    }

    [Test]
    public async Task The_list_is_kept_when_the_cook_signs_out_and_back_in()
    {
        var cook = await SignedInCookAsync();
        await AddToListAsync(["Egg"]);
        await GotoAsync("/shopping-list");
        await ExpectListAsync(OnePortion.Where(item => item.Name != "Egg").ToArray());

        await Page.GetByRole(AriaRole.Button, new() { Name = "Sign out" }).ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex($@"^{Regex.Escape(SeededApp.BaseUrl)}/$"));
        await GotoAsync("/shopping-list");
        await Expect(Page).ToHaveURLAsync(new Regex(@"/sign-in\?ReturnUrl=%2Fshopping-list$"));

        await SubmitSignInFormAsync(cook.Email, cook.Password);
        await Expect(Page).ToHaveURLAsync(UrlEndingWith("/shopping-list"));
        await ExpectListAsync(OnePortion.Where(item => item.Name != "Egg").ToArray());
    }
}
