using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Recipefy.EndToEnd;

/// <summary>The "recipefy." logo: the landing page for visitors, the dashboard for signed-in users.</summary>
public class LogoTests : E2ETest
{
    private ILocator Logos => Page.GetByRole(AriaRole.Link, new() { Name = "Recipefy home" });

    /// <summary>Every logo on the page (the landing page has two) must point at the same place.</summary>
    private async Task ExpectAllLogosPointToAsync(string href)
    {
        await Expect(Logos.First).ToBeVisibleAsync();
        var logos = await Logos.AllAsync();
        Assert.That(logos, Is.Not.Empty);
        foreach (var logo in logos) await Expect(logo).ToHaveAttributeAsync("href", href);
    }

    [TestCase("/")]
    [TestCase("/sign-in")]
    [TestCase("/sign-up")]
    [TestCase("/recipes/miso-salmon-bowl")]
    [TestCase("/recipes/does-not-exist")]
    public async Task When_signed_out_the_logo_goes_to_the_landing_page(string path)
    {
        await GotoAsync(path);

        await ExpectAllLogosPointToAsync("/");

        await Logos.First.ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(@"/$"));
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToContainTextAsync("Your recipes.");
    }

    [TestCase("/")]
    [TestCase("/dashboard")]
    [TestCase("/recipes/new")]
    [TestCase("/recipes/miso-salmon-bowl")]
    [TestCase("/recipes/does-not-exist")]
    [TestCase("/sign-in")]
    public async Task When_signed_in_the_logo_goes_to_the_dashboard(string path)
    {
        await RegisterAndSignInAsync(TestUser.New());
        await GotoAsync(path);

        await ExpectAllLogosPointToAsync("/dashboard");

        await Logos.First.ClickAsync();
        await Expect(Page).ToHaveURLAsync(UrlEndingWith("/dashboard"));
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToContainTextAsync("Good morning");
    }

    [Test]
    public async Task After_signing_out_the_logo_goes_back_to_the_landing_page()
    {
        await RegisterAndSignInAsync(TestUser.New());
        await ExpectAllLogosPointToAsync("/dashboard");

        await Page.GetByRole(AriaRole.Button, new() { Name = "Sign out" }).ClickAsync();

        await Expect(Page).ToHaveURLAsync(new Regex(@"/$"));
        await ExpectAllLogosPointToAsync("/");
    }
}
