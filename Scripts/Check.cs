#:package Markwardt.ScriptUtilities@0.2.0
#:property TreatWarningsAsErrors=true

// Verifies the repository at three speeds. File-based app (dotnet run), run from the repo root:
//   dotnet run Scripts/Check.cs            fast: whitespace format of the files changed since the last run, build, the tests not tagged Slow or Display (seconds)
//   dotnet run Scripts/Check.cs fast Name  the same, only tests whose name contains Name
//   dotnet run Scripts/Check.cs slow       only the tests tagged Slow or Display
//   dotnet run Scripts/Check.cs full       everything AGENTS.md requires before reporting a change done
// Tests always run under xvfb-run so that no test can open a window on the real desktop. Where systemd allows it
// they also run in a scope of their own with a hard memory cap (CTRL_CHECK_MEMORY, 6G by default) and no swap, so
// that a runaway test is killed alone instead of exhausting the machine or the process that started this script.

using Markwardt.ScriptUtilities;

string mode = args.Length > 0 ? args[0] : "fast";
string? name = args.Length > 1 ? args[1] : null;
string[] suites = ["Ctrl.Tests", "Tests"];

async Task<bool> Run(string program, params string[] arguments)
    => !(await Script.Run(program, arguments)).IsFailure;

string memory = Environment.GetEnvironmentVariable("CTRL_CHECK_MEMORY") ?? "6G";
bool? scopes = null;

async Task<bool> RunCapped(string program, params string[] arguments)
{
    scopes ??= await Run("systemd-run", ["--user", "--scope", "--quiet", "--collect", "--", "true"]);
    return scopes.Value
        ? await Run("systemd-run", ["--user", "--scope", "--quiet", "--collect", "-p", $"MemoryMax={memory}", "-p", "MemorySwapMax=0", "--", "choom", "-n", "900", "--", program, .. arguments])
        : await Run(program, arguments);
}

async Task<bool> Format()
{
    string stamp = "Ctrl/obj/check.stamp";
    DateTime since = File.Exists(stamp) ? File.GetLastWriteTimeUtc(stamp) : DateTime.MinValue;
    string[] changed = [.. new[] { "Ctrl/src", "Ctrl.Tests/src", "Core/src", "Rescue/src", "Service/src", "Voice/src", "Remote/src", "Tests/src" }.Where(Directory.Exists).SelectMany(folder => Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories)).Where(file => File.GetLastWriteTimeUtc(file) > since)];
    if (changed.Length > 0 && !await Run("dotnet", ["format", "whitespace", "--include", .. changed]))
    {
        return false;
    }

    Directory.CreateDirectory("Ctrl/obj");
    File.WriteAllText(stamp, string.Empty);
    return true;
}

async Task<bool> Test(string suite, string filter, params string[] more)
{
    string combined = name is null ? filter : $"({filter})&FullyQualifiedName~{name}";
    return await RunCapped("xvfb-run", ["-a", "dotnet", "test", $"{suite}/{suite}.csproj", "--no-build", "--disable-build-servers", "--filter", combined, .. more]);
}

async Task<bool> TestAll(string filter)
{
    foreach (string suite in suites)
    {
        if (!await Test(suite, filter))
        {
            return false;
        }
    }

    return true;
}

switch (mode)
{
    case "fast":
        return await Format() && await Run("dotnet", "build") && await TestAll("Category!=Slow&Category!=Display") ? 0 : 1;
    case "slow":
        return await Run("dotnet", "build") && await TestAll("Category=Slow|Category=Display") ? 0 : 1;
    case "full":
        if (!await Run("dotnet", "format") || !await Run("dotnet", "tool", "restore") || !await Run("dotnet", "build"))
        {
            return 1;
        }

        foreach (string suite in suites)
        {
            if (!await Test(suite, "FullyQualifiedName~.", "--settings", $"{suite}/coverage.runsettings", "--collect:XPlat Code Coverage", "--results-directory", $"{suite}/TestResults"))
            {
                return 1;
            }
        }

        bool badges = await Run("dotnet", "tool", "run", "reportgenerator", "-reports:*/TestResults/**/coverage.cobertura.xml", "-targetdir:.github/badges", "-reporttypes:Badges");
        foreach (string suite in suites)
        {
            Directory.Delete($"{suite}/TestResults", true);
        }

        return badges ? 0 : 1;
    default:
        Script.Error($"Unknown mode '{mode}': use fast, slow or full.");
        return 1;
}
