using System.Text.Json;
using Common.Observe;
using Microsoft.Extensions.Hosting;
using Serilog;

namespace Api;

/// <summary>
/// Checks GitHub after the HTTP host has started. Failure never affects local ingestion.
/// </summary>
public sealed class ReleaseCheckService : BackgroundService
{
	private static readonly TimeSpan InitialDelay = TimeSpan.FromSeconds(15);
	private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(3);
	private static readonly Uri ReleaseUri = new("https://api.github.com/repos/philosowaffle/ambientweather-local-server/releases/latest");
	private readonly HttpClient _client;
	private readonly Func<TimeSpan, CancellationToken, Task> _delay;

	public ReleaseCheckService() : this(
		new HttpClient { Timeout = RequestTimeout },
		(duration, token) => Task.Delay(duration, token))
	{
		_client.DefaultRequestHeaders.UserAgent.ParseAdd("AmbientWeatherLocalServer");
	}

	public ReleaseCheckService(HttpClient client, Func<TimeSpan, CancellationToken, Task> delay)
	{
		_client = client;
		_delay = delay;
	}

	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		try
		{
			await _delay(InitialDelay, stoppingToken);
			// ResponseHeadersRead ends HttpClient's timeout before the body is read.
			using var deadline = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
			deadline.CancelAfter(RequestTimeout);
			using var response = await _client.GetAsync(ReleaseUri, HttpCompletionOption.ResponseHeadersRead, deadline.Token);
			if (!response.IsSuccessStatusCode)
			{
				Log.Debug("Release check unavailable. HTTP status {StatusCode}", (int)response.StatusCode);
				return;
			}

			await using var stream = await response.Content.ReadAsStreamAsync(deadline.Token);
			using var json = await JsonDocument.ParseAsync(stream, cancellationToken: deadline.Token);
			if (!json.RootElement.TryGetProperty("tag_name", out var tag) || tag.ValueKind != JsonValueKind.String)
				return;
			Log.Debug("Release check completed.");
		}
		catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
		{
			// Normal shutdown.
		}
		catch (Exception)
		{
			Log.Debug("Release check unavailable.");
		}
		finally
		{
			_client.Dispose();
		}
	}
}
