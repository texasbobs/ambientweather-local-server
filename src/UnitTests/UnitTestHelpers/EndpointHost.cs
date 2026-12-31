using System.Diagnostics;
using System.Net;
using System.Net.Sockets;

namespace UnitTests.UnitTestHelpers;

/// <summary>One API process with private configuration and an ephemeral loopback port.</summary>
internal sealed class EndpointHost : IAsyncDisposable
{
	private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("als-endpoints-");
	private readonly Process _server;
	private readonly Task<string> _stderr;
	internal HttpClient Client { get; }
	internal int ExitCode => _server.ExitCode;

	internal EndpointHost(string? json = null, Dictionary<string, string>? environment = null,
		params string[] arguments)
	{
		if (json != null)
			File.WriteAllText(Path.Combine(_directory.FullName, "configuration.local.json"), json);
		var start = new ProcessStartInfo
		{
			FileName = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet",
			WorkingDirectory = _directory.FullName,
			UseShellExecute = false,
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			CreateNoWindow = true
		};
		foreach (var key in start.Environment.Keys.Where(key =>
			key.StartsWith("AmbientWeather_", StringComparison.OrdinalIgnoreCase) ||
			key.StartsWith("Api__", StringComparison.OrdinalIgnoreCase) ||
			key.StartsWith("Integrations__", StringComparison.OrdinalIgnoreCase) ||
			key.StartsWith("Observability__", StringComparison.OrdinalIgnoreCase) ||
			key.StartsWith("Documentation__", StringComparison.OrdinalIgnoreCase) ||
			key.StartsWith("Safety__", StringComparison.OrdinalIgnoreCase) ||
			key.StartsWith("Weather__", StringComparison.OrdinalIgnoreCase)).ToArray())
			start.Environment.Remove(key);
		if (environment != null)
			foreach (var (name, value) in environment) start.Environment[name] = value;

		using var listener = new TcpListener(IPAddress.Loopback, 0);
		listener.Start();
		var url = $"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}";
		listener.Stop();
		Client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
			{ BaseAddress = new Uri(url), Timeout = TimeSpan.FromSeconds(3) };
		start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "Api.dll"));
		start.ArgumentList.Add($"--Api:HostUrl={url}");
		foreach (var arg in arguments) start.ArgumentList.Add(arg);
		_server = Process.Start(start) ?? throw new InvalidOperationException("Could not start ALS test host.");
		_server.OutputDataReceived += (_, _) => { };
		_server.BeginOutputReadLine();
		_stderr = _server.StandardError.ReadToEndAsync();
	}

	internal async Task WaitUntilReady()
	{
		for (var attempt = 0; attempt < 100 && !_server.HasExited; attempt++)
		{
			try
			{
				using var response = await Client.GetAsync("/api/ambientweather/metrics");
				if (response.StatusCode == HttpStatusCode.OK) return;
			}
			catch (HttpRequestException) { }
			await Task.Delay(50);
		}
		throw new TimeoutException("ALS test host did not start.");
	}

	internal async Task<string> WaitForExit()
	{
		await _server.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));
		return await _stderr;
	}

	internal async Task<string> Stop()
	{
		if (!_server.HasExited) _server.Kill(entireProcessTree: true);
		return await WaitForExit();
	}

	public async ValueTask DisposeAsync()
	{
		Client.Dispose();
		await Stop();
		_server.Dispose();
		_directory.Delete(recursive: true);
	}
}
