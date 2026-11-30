using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Recipefy.EndToEnd;

public class AuthTests : E2ETest
{
    [Test]
    public async Task SignUp_with_valid_details_goes_to_the_sign_in_page()
    {
        await SignUpAsync(TestUser.New());

        await Expect(Page).ToHaveURLAsync(UrlEndingWith("/sign-in"));
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Welcome back." })).ToBeVisibleAsync();
    }

    [Test]
    public async Task SignUp_explains_a_bad_username_and_mismatched_passwords()
    {
        await GotoAsync("/sign-up");
        await FillSignUpFormAsync("bad name", "someone@example.test", "Passw0rd!x", "different");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Create your account" }).ClickAsync();

        await Expect(Page.Locator(".validation-message").Filter(new() { HasText = "Username can only contain letters and numbers." })).ToBeVisibleAsync();
        await Expect(Page.Locator(".validation-message").Filter(new() { HasText = "Passwords do not match." })).ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync(UrlEndingWith("/sign-up"));
    }

    [Test]
    public async Task SignUp_explains_a_weak_password()
    {
        var user = TestUser.New();
        await GotoAsync("/sign-up");
        await FillSignUpFormAsync(user.Username, user.Email, "abcdef", "abcdef");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Create your account" }).ClickAsync();

        await Expect(Page.Locator("p.text-danger")).ToContainTextAsync("Passwords must have at least one digit");
        await Expect(Page).ToHaveURLAsync(UrlEndingWith("/sign-up"));
    }

    [Test]
    public async Task SignUp_rejects_an_email_that_is_already_registered()
    {
        var existing = TestUser.New();
        await SignUpAsync(existing);
        await Expect(Page).ToHaveURLAsync(UrlEndingWith("/sign-in"));

        var second = TestUser.New() with { Email = existing.Email };
        await SignUpAsync(second);

        await Expect(Page.Locator("p.text-danger")).ToContainTextAsync("is already taken");
        await Expect(Page).ToHaveURLAsync(UrlEndingWith("/sign-up"));
    }

    [Test]
    public async Task SignIn_with_the_right_password_opens_the_dashboard_with_the_users_name()
    {
        var user = TestUser.New();
        await RegisterAndSignInAsync(user);

        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = $"Good morning, {user.Username}" })).ToBeVisibleAsync();
    }

    [Test]
    public async Task SignIn_with_the_wrong_password_shows_an_error_and_stays_on_the_page()
    {
        var user = TestUser.New();
        await SignUpAsync(user);
        await Expect(Page).ToHaveURLAsync(UrlEndingWith("/sign-in"));

        await SubmitSignInFormAsync(user.Email, "Wrong-password1!");

        await Expect(Page.Locator("p.text-danger")).ToHaveTextAsync("Invalid email or password.");
        await Expect(Page).ToHaveURLAsync(UrlEndingWith("/sign-in"));
    }

    [Test]
    public async Task SignIn_for_an_unknown_email_shows_the_same_error()
    {
        await GotoAsync("/sign-in");
        await SubmitSignInFormAsync("nobody@example.test", "Passw0rd!x");

        await Expect(Page.Locator("p.text-danger")).ToHaveTextAsync("Invalid email or password.");
    }

    [Test]
    public async Task SignOut_ends_the_session()
    {
        await RegisterAndSignInAsync(TestUser.New());

        await Page.GetByRole(AriaRole.Button, new() { Name = "Sign out" }).ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(@"/$"));
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Level = 1 })).ToContainTextAsync("Your recipes.");

        // The session is really gone: the dashboard sends us back to sign in.
        await GotoAsync("/dashboard");
        await Expect(Page).ToHaveURLAsync(new Regex(@"/sign-in\?ReturnUrl=%2Fdashboard$"));
    }
}
