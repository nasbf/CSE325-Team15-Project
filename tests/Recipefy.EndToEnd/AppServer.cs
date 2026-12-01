namespace Recipefy.EndToEnd;

/// <summary>
/// Starts the real Recipefy app once for the whole test run, with an empty database
/// (the tests create their own data).
/// </summary>
[SetUpFixture]
public class AppServer
{
    private readonly AppInstance _app = new();

    public static string BaseUrl { get; private set; } = "";

    [OneTimeSetUp]
    public async Task StartAsync()
    {
        await _app.StartAsync(seed: false);
        BaseUrl = _app.BaseUrl;
    }

    [OneTimeTearDown]
    public void Stop() => _app.Stop();
}
