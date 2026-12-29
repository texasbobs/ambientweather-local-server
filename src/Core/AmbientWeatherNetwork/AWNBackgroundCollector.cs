using Common;
using Common.Observe;
using Core.MetricsHandlers;
using Core.Weather;
using Core.AmbientWeatherNetwork.Dto;
using Core.Settings;
using Microsoft.Extensions.Hosting;
using Serilog;

namespace Core.AmbientWeatherNetwork;
public class AWNBackgroundCollector : BackgroundService
{
	private static readonly ILogger _logger = LogContext.ForClass<AWNBackgroundCollector>();

	private readonly ISettingsService _settingsService;
	private readonly IApiClient _client;
	private readonly WeatherPipeline _pipeline;
	private readonly Func<TimeSpan, CancellationToken, Task> _delay;

	public AWNBackgroundCollector(ISettingsService settingsService, IApiClient client, IEnumerable<IMetricsHandler> metricsHandlers)
		: this(settingsService, client, metricsHandlers, (duration, token) => Task.Delay(duration, token))
	{
	}

	public AWNBackgroundCollector(ISettingsService settingsService, IApiClient client, IEnumerable<IMetricsHandler> metricsHandlers,
		Func<TimeSpan, CancellationToken, Task> delay)
		: this(settingsService, client, WeatherPipeline.Standalone(metricsHandlers), delay)
	{
	}

	internal AWNBackgroundCollector(ISettingsService settingsService, IApiClient client,
		WeatherPipeline pipeline, Func<TimeSpan, CancellationToken, Task> delay)
	{
		_settingsService = settingsService;
		_client = client;
		_pipeline = pipeline;
		_delay = delay;
	}

	internal async Task ProcessDevicesAsync(IEnumerable<UserDevice> devices, CancellationToken cancellationToken)
	{
		foreach (var device in devices)
		{
			cancellationToken.ThrowIfCancellationRequested();
			if (device?.LastData is not { } data)
			{
				_pipeline.ReportLoss(Common.Contracts.Source.Cloud, device?.MacAddress);
				continue;
			}
			try
			{
				if (string.IsNullOrWhiteSpace(data.Mac))
					data = data with { Mac = device.MacAddress };
				await _pipeline.ProcessAsync(data, null, cancellationToken);
			}
			catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
			{
				throw;
			}
			catch (Exception)
			{
				_logger.Error("Cloud device ingestion failed.");
			}
		}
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

						_pipeline.CheckCloudResponse(deviceData.Select(device => device?.LastData is { } data
							? string.IsNullOrWhiteSpace(data.Mac) ? device.MacAddress : data.Mac
							: null));
						await ProcessDevicesAsync(deviceData, cancellationToken);
					}
				} catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
				{
					break;
				}
				catch (Exception)
				{
					_pipeline.ReportLoss(Common.Contracts.Source.Cloud);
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
