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

/// <summary>
/// Base class for the tests: a fresh browser page that points at the running app, plus shared steps.
/// Steps use <see cref="PageTest.Page"/> unless a page is passed, so a test can also drive a second
/// visitor (another user, or someone who isn't signed in) in a separate browser session.
/// </summary>
public abstract class E2ETest : PageTest
{
    private readonly List<IBrowserContext> _extraSessions = [];

    public override BrowserNewContextOptions ContextOptions() => new() { BaseURL = AppServer.BaseUrl };

    [TearDown]
    public async Task CloseExtraSessions()
    {
        foreach (var session in _extraSessions) await session.CloseAsync();
        _extraSessions.Clear();
    }

    /// <summary>A second, separate browser session (its own cookies), e.g. another user or a signed-out visitor.</summary>
    protected async Task<IPage> NewVisitorPageAsync()
    {
        var session = await Browser.NewContextAsync(ContextOptions());
        _extraSessions.Add(session);
        return await session.NewPageAsync();
    }

    /// <summary>A second browser session where a new account has already signed up and signed in.</summary>
    protected async Task<(IPage Page, TestUser User)> NewSignedInVisitorAsync()
    {
        var page = await NewVisitorPageAsync();
        var user = TestUser.New();
        await RegisterAndSignInAsync(user, page);
        return (page, user);
    }

    /// <summary>Opens a page and waits for the live (SignalR) connection, so typing isn't lost when the page "wakes up".</summary>
    protected async Task GotoAsync(string path, IPage? page = null)
    {
        page ??= Page;
        await page.GotoAsync(path);
        await page.WaitForLoadStateAsync(LoadState.NetworkIdle);
    }

    protected async Task SignUpAsync(TestUser user, IPage? page = null)
    {
        page ??= Page;
        await GotoAsync("/sign-up", page);
        await FillSignUpFormAsync(user.Username, user.Email, user.Password, user.Password, page);
        await page.GetByRole(AriaRole.Button, new() { Name = "Create your account" }).ClickAsync();
    }

    protected async Task FillSignUpFormAsync(string username, string email, string password, string confirmPassword, IPage? page = null)
    {
        page ??= Page;
        await page.Locator("input[name='registerModel.Username']").FillAsync(username);
        await page.Locator("input[name='registerModel.Email']").FillAsync(email);
        await page.Locator("input[name='registerModel.Password']").FillAsync(password);
        await page.Locator("input[name='registerModel.ConfirmPassword']").FillAsync(confirmPassword);
    }

    /// <summary>Fills in and submits the sign-in form on whatever page is currently open.</summary>
    protected async Task SubmitSignInFormAsync(string email, string password, IPage? page = null)
    {
        page ??= Page;
        await page.Locator("input[name='loginModel.Email']").FillAsync(email);
        await page.Locator("input[name='loginModel.Password']").FillAsync(password);
        await page.GetByRole(AriaRole.Button, new() { Name = "Sign in to Recipefy" }).ClickAsync();
    }

    /// <summary>Creates the account, then signs in and waits for the dashboard.</summary>
    protected async Task RegisterAndSignInAsync(TestUser user, IPage? page = null)
    {
        page ??= Page;
        await SignUpAsync(user, page);
        await Expect(page).ToHaveURLAsync(new Regex("/sign-in$"));
        await SubmitSignInFormAsync(user.Email, user.Password, page);
        await Expect(page).ToHaveURLAsync(new Regex("/dashboard$"));
    }

    protected static Regex UrlEndingWith(string path) => new(Regex.Escape(path) + "$");
}
