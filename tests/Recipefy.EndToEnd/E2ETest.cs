using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Microsoft.Playwright.NUnit;

namespace Recipefy.EndToEnd;

/// <summary>A throwaway account. Names are unique per test because all tests share one database per run.</summary>
public record TestUser(string Username, string Email, string Password)
{
    public static TestUser New()
    {
        var id = Guid.NewGuid().ToString("N")[..8];
        return new TestUser($"chef{id}", $"chef{id}@example.test", "Passw0rd!x");
    }
}

/// <summary>Base class for the tests: a fresh browser page that points at the running app, plus shared steps.</summary>
public abstract class E2ETest : PageTest
{
    public override BrowserNewContextOptions ContextOptions() => new() { BaseURL = AppServer.BaseUrl };

    /// <summary>Opens a page and waits for the live (SignalR) connection, so typing isn't lost when the page "wakes up".</summary>
    protected async Task GotoAsync(string path)
    {
        await Page.GotoAsync(path);
        await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
    }

    protected async Task SignUpAsync(TestUser user)
    {
        await GotoAsync("/sign-up");
        await FillSignUpFormAsync(user.Username, user.Email, user.Password, user.Password);
        await Page.GetByRole(AriaRole.Button, new() { Name = "Create your account" }).ClickAsync();
    }

    protected async Task FillSignUpFormAsync(string username, string email, string password, string confirmPassword)
    {
        await Page.Locator("input[name='registerModel.Username']").FillAsync(username);
        await Page.Locator("input[name='registerModel.Email']").FillAsync(email);
        await Page.Locator("input[name='registerModel.Password']").FillAsync(password);
        await Page.Locator("input[name='registerModel.ConfirmPassword']").FillAsync(confirmPassword);
    }

    /// <summary>Fills in and submits the sign-in form on whatever page is currently open.</summary>
    protected async Task SubmitSignInFormAsync(string email, string password)
    {
        await Page.Locator("input[name='loginModel.Email']").FillAsync(email);
        await Page.Locator("input[name='loginModel.Password']").FillAsync(password);
        await Page.GetByRole(AriaRole.Button, new() { Name = "Sign in to Recipefy" }).ClickAsync();
    }

    /// <summary>Creates the account, then signs in and waits for the dashboard.</summary>
    protected async Task RegisterAndSignInAsync(TestUser user)
    {
        await SignUpAsync(user);
        await Expect(Page).ToHaveURLAsync(new Regex("/sign-in$"));
        await SubmitSignInFormAsync(user.Email, user.Password);
        await Expect(Page).ToHaveURLAsync(new Regex("/dashboard$"));
    }

    protected static Regex UrlEndingWith(string path) => new(Regex.Escape(path) + "$");
}
