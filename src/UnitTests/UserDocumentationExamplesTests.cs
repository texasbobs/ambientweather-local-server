using Api;
using Common;
using Core.Safety;
using Core.Weather;
using Microsoft.Extensions.Configuration;
using NUnit.Framework;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace UnitTests;

[TestFixture]
public class UserDocumentationExamplesTests
{
    private static string Root()
    {
        var directory = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "project-docs", "REQUIREMENTS.md"))) return directory.FullName;
            directory = directory.Parent;
        }
        throw new InvalidOperationException("Documentation source checkout required for example contract verification.");
    }

    private static void Validate(string json)
    {
        using var document = JsonDocument.Parse(json);
        var provider = new ConfigurationBuilder().AddJsonStream(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(json))).Build();
        var config = StartupConfiguration.Load(provider, TextWriter.Null);
        var options = new WeatherOptions();
        provider.GetSection("Weather").Bind(options, binder => binder.ErrorOnUnknownConfiguration = true);
        _ = new WeatherPolicy(options, config.AmbientWeatherSettings.PollingFrequencySeconds);
        if (provider.GetSection("Safety").Exists())
        {
            var settings = new SafetySettings();
            provider.GetSection("Safety").Bind(settings, binder => binder.ErrorOnUnknownConfiguration = true);
            _ = Policy.Create(settings, options, false, config.AmbientWeatherSettings.PollingFrequencySeconds);
        }
    }

    [Test]
    public void DownloadableJsonExamplesBindToActualStartupWeatherAndSafetyContracts()
    {
        var files = Directory.GetFiles(Path.Combine(Root(), "user-documentation", "examples"), "*.json");
        Assert.That(files.Length, Is.GreaterThanOrEqualTo(9));
        foreach (var file in files)
        {
            var name = Path.GetFileName(file);
            if (name == "safety-bench.json" && OperatingSystem.IsWindows()) continue;
            if (name == "safety-bench-windows.json" && !OperatingSystem.IsWindows()) continue;
            Assert.DoesNotThrow(() => Validate(File.ReadAllText(file)), name);
        }
    }

    [Test]
    public void SafetyExamplesUseNativeLocalAbsoluteStatePaths()
    {
        var examples = Path.Combine(Root(), "user-documentation", "examples");
        var linux = JsonDocument.Parse(File.ReadAllText(Path.Combine(examples, "safety-bench.json")));
        var windows = JsonDocument.Parse(File.ReadAllText(Path.Combine(examples, "safety-bench-windows.json")));
        var linuxPath = linux.RootElement.GetProperty("Safety").GetProperty("State").GetProperty("Directory").GetString();
        var windowsPath = windows.RootElement.GetProperty("Safety").GetProperty("State").GetProperty("Directory").GetString();

        Assert.That(linuxPath, Is.Not.Null);
        Assert.That(windowsPath, Is.Not.Null);
        Assert.That(linuxPath, Does.StartWith("/").And.Not.StartWith("//"));
        Assert.That(windowsPath, Does.Match("^[A-Za-z]:\\\\").And.Not.StartWith("\\\\"));
        Assert.That(OperatingSystem.IsWindows() ? Path.IsPathFullyQualified(windowsPath!) : Path.IsPathFullyQualified(linuxPath!), Is.True);
    }

    [Test]
    public void ConfigurationGuideJsonBlocksBindToActualContracts()
    {
        foreach (var file in Directory.GetFiles(Path.Combine(Root(), "user-documentation", "configuration"), "*.md"))
        {
            // The full safety example in this guide is the POSIX variant. Windows
            // executes and validates the equivalent downloadable Windows example.
            if (OperatingSystem.IsWindows() && Path.GetFileName(file) == "safety.md") continue;
            foreach (Match block in Regex.Matches(File.ReadAllText(file), @"```json\r?\n(.*?)\r?\n```", RegexOptions.Singleline))
                Assert.DoesNotThrow(() => Validate(block.Groups[1].Value), Path.GetFileName(file));
        }
    }
}
