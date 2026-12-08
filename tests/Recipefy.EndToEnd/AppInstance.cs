using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace Recipefy.EndToEnd;

/// <summary>
/// One running copy of the real Recipefy app, on a free port and with a throwaway SQLite database,
/// so tests never touch a developer's own recipefy.db.
/// </summary>
public class AppInstance
{
    public string BaseUrl { get; private set; } = "";

    private readonly StringBuilder _output = new();
    private Process? _process;
    private string _databasePath = "";

    public async Task StartAsync(bool seed)
    {
        // Point the tests at an already-running deployment instead of starting a local copy.
        var remoteUrl = Environment.GetEnvironmentVariable("E2E_BASE_URL");
        if (!string.IsNullOrWhiteSpace(remoteUrl))
        {
            BaseUrl = remoteUrl.TrimEnd('/');
            await WaitUntilReadyAsync();
            return;
        }

        var projectDir = FindProjectDirectory();
        var appDll = Path.Combine(projectDir, "bin", BuildConfiguration, "net10.0", "CSE325-Team15-Project.dll");
        Assert.That(File.Exists(appDll), $"App build output not found: {appDll}");

        BaseUrl = $"http://127.0.0.1:{GetFreePort()}";
        _databasePath = Path.Combine(Path.GetTempPath(), $"recipefy-e2e-{Guid.NewGuid():N}.db");

        var startInfo = new ProcessStartInfo("dotnet", $"\"{appDll}\" --urls {BaseUrl}")
        {
            WorkingDirectory = projectDir,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        startInfo.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        startInfo.Environment["ConnectionStrings__DefaultConnection"] = $"Data Source={_databasePath}";
        startInfo.Environment["Database__MigrateOnStartup"] = "true";
        startInfo.Environment["Database__Seed"] = seed ? "true" : "false";

        _process = Process.Start(startInfo)!;
        _process.OutputDataReceived += (_, e) => { lock (_output) _output.AppendLine(e.Data); };
        _process.ErrorDataReceived += (_, e) => { lock (_output) _output.AppendLine(e.Data); };
        _process.BeginOutputReadLine();
        _process.BeginErrorReadLine();

        await WaitUntilReadyAsync();
    }

    public void Stop()
    {
        if (_databasePath == "") return; // pointed at a remote deployment: nothing was started locally

        if (_process is { HasExited: false })
        {
            _process.Kill(entireProcessTree: true);
            _process.WaitForExit(5000);
        }

        foreach (var suffix in new[] { "", "-shm", "-wal" })
        {
            try { File.Delete(_databasePath + suffix); } catch (IOException) { }
        }
    }

    private async Task WaitUntilReadyAsync()
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
        var deadline = DateTime.UtcNow.AddSeconds(90);

        while (DateTime.UtcNow < deadline)
        {
            if (_process is { HasExited: true })
            {
                Assert.Fail($"The app exited during startup (code {_process!.ExitCode}).{Environment.NewLine}{Output()}");
            }

            try
            {
                using var response = await http.GetAsync(BaseUrl);
                if (response.StatusCode == HttpStatusCode.OK) return;
            }
            catch (HttpRequestException) { }
            catch (TaskCanceledException) { }

            await Task.Delay(500);
        }

        Assert.Fail($"The app did not start within 90 seconds.{Environment.NewLine}{Output()}");
    }

    private string Output()
    {
        lock (_output) return _output.ToString();
    }

    private static int GetFreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private static string FindProjectDirectory()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "CSE325-Team15-Project.csproj"))) return dir.FullName;
        }

        throw new InvalidOperationException("Could not find CSE325-Team15-Project.csproj above the test output folder.");
    }

#if DEBUG
    private const string BuildConfiguration = "Debug";
#else
    private const string BuildConfiguration = "Release";
#endif
}
