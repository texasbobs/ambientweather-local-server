using Common.Contracts;

namespace Core.MetricsHandlers;

public interface IMetricsHandler
{
	Task ProcessAsync(IAmbientWeatherMetrics metrics);

	Task ProcessAsync(IAmbientWeatherMetrics metrics, DateTimeOffset receiptUtc) => ProcessAsync(metrics);

	Task ProcessAsync(IAmbientWeatherMetrics metrics, DateTimeOffset receiptUtc, string? localDateUtcRaw) => ProcessAsync(metrics, receiptUtc);
}
