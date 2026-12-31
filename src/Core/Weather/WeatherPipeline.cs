using Common.Contracts;
using Core.MetricsHandlers;
using Serilog;

namespace Core.Weather;

/// <summary>One synchronous core decision before any optional packet output.</summary>
public sealed class WeatherPipeline
{
	private readonly IWeatherIngestor _store;
	private readonly IMetricsHandler[] _outputs;

	private readonly Action<CommittedChangeSet>? _offer;

	internal WeatherPipeline(IWeatherIngestor store, IEnumerable<IMetricsHandler> outputs,
		Action<CommittedChangeSet>? offer = null)
		=> (_store, _outputs, _offer) = (store, outputs.ToArray(), offer);

	internal static WeatherPipeline Standalone(IEnumerable<IMetricsHandler> outputs)
		=> new(new WeatherStore(new(), TimeProvider.System), outputs);

	internal void CheckCloudResponse(IEnumerable<string?> addresses)
	{
		if (_store is WeatherStore { WatchesCloud: true } store &&
			!addresses.Any(store.MatchesCloud))
			store.ReportLoss(Source.Cloud);
	}

	internal void ReportLoss(Source source, string? mac = null)
	{
		if (_store is WeatherStore store) store.ReportLoss(source, mac);
	}

	public async Task<IngestResult> ProcessAsync(IAmbientWeatherMetrics dto, string? rawDate,
		CancellationToken cancellationToken)
	{
		cancellationToken.ThrowIfCancellationRequested();
		WeatherObservation packet;
		IngestResult result;
		try
		{
			packet = _store.Prepare(dto, rawDate);
			// This is the cancellation boundary: after the final check, publication
			// and all required handoff/output work must complete independently of
			// whether the HTTP client remains connected.
			cancellationToken.ThrowIfCancellationRequested();
			result = _store.Ingest(packet);
			if (result.Disposition == Disposition.Unassigned && packet.Identity == null) ReportLoss(dto.Source);
		}
		catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
		{
			throw;
		}
		catch
		{
			ReportLoss(dto.Source, dto.Mac);
			throw;
		}
		if (result.Commit is { } commit)
		{
			// Never report optional output failure as a safety feed loss.
			try { _offer?.Invoke(commit); }
			catch (Exception) { }
		}
		if (result.Disposition == Disposition.CapacityExceeded)
			Log.Warning("Weather station capacity reached.");
		foreach (var output in _outputs)
		{
			try
			{
				await output.ProcessAsync(dto, packet.Stamp.ReceivedUtc, rawDate);
			}
			catch (Exception)
			{
				Log.Warning("Optional weather output failed.");
			}
		}
		return result;
	}
}
