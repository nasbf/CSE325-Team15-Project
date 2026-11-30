using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Recipefy.EndToEnd;

public class ProtectedRoutesTests : E2ETest
{
    [TestCase("/dashboard", "%2Fdashboard")]
    [TestCase("/recipes/new", "%2Frecipes%2Fnew")]
    public async Task A_signed_out_visitor_is_sent_to_sign_in(string path, string encodedReturnUrl)
    {
        await GotoAsync(path);

        await Expect(Page).ToHaveURLAsync(new Regex($@"/sign-in\?ReturnUrl={encodedReturnUrl}$"));
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Welcome back." })).ToBeVisibleAsync();
    }

    [Test]
    public async Task Following_an_in_app_link_to_a_protected_page_while_signed_out_also_goes_to_sign_in()
    {
        await GotoAsync("/");

        await Page.GetByRole(AriaRole.Link, new() { Name = "Explore the recipe box" }).ClickAsync();

        await Expect(Page).ToHaveURLAsync(new Regex(@"/sign-in\?ReturnUrl=%2Fdashboard$"));
    }

    [Test]
    public async Task After_signing_in_the_visitor_lands_on_the_page_they_asked_for()
    {
        var user = TestUser.New();
        await SignUpAsync(user);
        await Expect(Page).ToHaveURLAsync(UrlEndingWith("/sign-in"));

        await GotoAsync("/recipes/new");
        await Expect(Page).ToHaveURLAsync(new Regex(@"/sign-in\?ReturnUrl=%2Frecipes%2Fnew$"));
        await SubmitSignInFormAsync(user.Email, user.Password);

        await Expect(Page).ToHaveURLAsync(UrlEndingWith("/recipes/new"));
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Bring your recipe to life." })).ToBeVisibleAsync();
    }

    [Test]
    public async Task A_signed_in_user_can_open_the_protected_pages()
    {
        await RegisterAndSignInAsync(TestUser.New());

        await GotoAsync("/recipes/new");
        await Expect(Page).ToHaveURLAsync(UrlEndingWith("/recipes/new"));
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Bring your recipe to life." })).ToBeVisibleAsync();

        await GotoAsync("/dashboard");
        await Expect(Page).ToHaveURLAsync(UrlEndingWith("/dashboard"));
    }

    [TestCase("/", "Your recipes.")]
    [TestCase("/sign-in", "Welcome back.")]
    [TestCase("/sign-up", "Make yourself at home.")]
    [TestCase("/recipes/miso-salmon-bowl", "Miso salmon bowl")]
    public async Task Public_pages_open_without_signing_in(string path, string heading)
    {
        await GotoAsync(path);

        await Expect(Page).ToHaveURLAsync(UrlEndingWith(path));
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToContainTextAsync(heading);
    }

    [Test]
    public async Task An_unknown_recipe_shows_the_not_found_page()
    {
        await GotoAsync("/recipes/does-not-exist");

        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "We couldn't find that page." })).ToBeVisibleAsync();
    }
}
