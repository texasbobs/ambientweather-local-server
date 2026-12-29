using Common;
using Common.Observe;
using Core.MetricsHandlers;
using Core.Settings;
using Microsoft.Extensions.Hosting;
using Serilog;

namespace Core.AmbientWeatherNetwork;
public class AWNBackgroundCollector : BackgroundService
{
	private static readonly ILogger _logger = LogContext.ForClass<AWNBackgroundCollector>();

	private readonly ISettingsService _settingsService;
	private readonly IApiClient _client;
	private readonly IEnumerable<IMetricsHandler> _metricsHandlers;
	private readonly Func<TimeSpan, CancellationToken, Task> _delay;

	public AWNBackgroundCollector(ISettingsService settingsService, IApiClient client, IEnumerable<IMetricsHandler> metricsHandlers)
		: this(settingsService, client, metricsHandlers, (duration, token) => Task.Delay(duration, token))
	{
	}

	public AWNBackgroundCollector(ISettingsService settingsService, IApiClient client, IEnumerable<IMetricsHandler> metricsHandlers,
		Func<TimeSpan, CancellationToken, Task> delay)
	{
		_settingsService = settingsService;
		_client = client;
		_metricsHandlers = metricsHandlers;
		_delay = delay;
	}

	protected override Task ExecuteAsync(CancellationToken stoppingToken)
	{
		return RunAsync(stoppingToken);
	}

	private async Task RunAsync(CancellationToken cancellationToken )
	{
		try
		{
			var settings = await _settingsService.GetSettingsAsync();

			if (!settings.AmbientWeatherSettings.EnrichFromAmbientWeatherNetwork
				|| !settings.AmbientWeatherSettings.IsValid())
				return;

			var apiKey = settings.AmbientWeatherSettings.UserApiKey!;
			var applicationKey = settings.AmbientWeatherSettings.ApplicationKey!;
			var frequency = settings.AmbientWeatherSettings.PollingFrequencySeconds;

			while (!cancellationToken.IsCancellationRequested)
			{
				try
				{
					using (Tracing.Trace($"{nameof(AWNBackgroundCollector)}.{nameof(RunAsync)}"))
					{
						var deviceData = await _client.GetLatestFromDevicesAsync(apiKey, applicationKey, cancellationToken);

						var tasks = new List<Task>(_metricsHandlers.Count());
						foreach (var device in deviceData)
						{
							if (device is null || device.LastData is null) continue;
							var data = device.LastData;
							var receiptUtc = DateTimeOffset.UtcNow;
							if (string.IsNullOrWhiteSpace(data.Mac))
								data.Mac = device.MacAddress;
							foreach (var handler in _metricsHandlers)
								tasks.Add(handler.ProcessAsync(data, receiptUtc));
						}

						await Task.WhenAll(tasks);
					}
				} catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
				{
					break;
				}
				catch (Exception)
				{
					_logger.Error("AWN Background Collector error.");
				}

				if (cancellationToken.IsCancellationRequested)
					break;
				try
				{
					await _delay(TimeSpan.FromSeconds(frequency), cancellationToken);
				}
				catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
				{
					break;
				}
			}

		} catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			_logger.Information("AWN collector stopped.");
		}
		catch (Exception)
		{
			_logger.Fatal("AWN Api error");
		}
	}
}
