using Common.Contracts;
using Core.MetricsHandlers;
using Serilog;

namespace Core.Weather;

/// <summary>One synchronous core decision before any optional packet output.</summary>
public sealed class WeatherPipeline
{
	private readonly IWeatherIngestor _store;
	private readonly IMetricsHandler[] _outputs;

	internal WeatherPipeline(IWeatherIngestor store, IEnumerable<IMetricsHandler> outputs)
		=> (_store, _outputs) = (store, outputs.ToArray());

	internal static WeatherPipeline Standalone(IEnumerable<IMetricsHandler> outputs)
		=> new(new WeatherStore(new(), TimeProvider.System), outputs);

	public async Task<IngestResult> ProcessAsync(IAmbientWeatherMetrics dto, string? rawDate,
		CancellationToken cancellationToken)
	{
		cancellationToken.ThrowIfCancellationRequested();
		var packet = _store.Prepare(dto, rawDate);
		var result = _store.Ingest(packet);
		if (result.Disposition == Disposition.CapacityExceeded)
			Log.Warning("Weather station capacity reached.");
		foreach (var output in _outputs)
		{
			cancellationToken.ThrowIfCancellationRequested();
			try
			{
				await output.ProcessAsync(dto, packet.Stamp.ReceivedUtc, rawDate);
			}
			catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
			{
				throw;
			}
			catch (Exception)
			{
				Log.Warning("Optional weather output failed.");
			}
		}
		return result;
	}
}
