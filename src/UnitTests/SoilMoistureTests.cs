using Common.Contracts;
using Core.MetricsHandlers.PrometheusMetrics;
using NUnit.Framework;

namespace UnitTests;

public class SoilMoistureTests
{
	[TestCase(66, null)]
	[TestCase(null, 99)]
	[TestCase(21, 48)]
	[TestCase(null, null)]
	[TestCase(0, null)]
	[TestCase(null, 0)]
	public async Task OnlySuppliedChannelsAreReported(int? first, int? fourth)
	{
		var packet = new AmbientWeatherMetricsPostRequest
		{
			Mac = $"SYNTH-{Guid.NewGuid():N}",
			StationType = "SYNTHETIC",
			SoilHum1 = (short?)first,
			SoilHum4 = (short?)fourth
		};
		var gauge = AmbientWeatherPrometheusMetrics.SoilHum;
		try
		{
			await new PrometheusHandler().ProcessAsync(packet);
			var samples = gauge.GetAllLabelValues()
				.Where(labels => labels[1] == packet.Mac)
				.ToDictionary(labels => labels[0], labels => gauge.WithLabels(labels).Value);
			var expected = new Dictionary<string, double>();
			if (first.HasValue) expected["soilhum1"] = first.Value;
			if (fourth.HasValue) expected["soilhum4"] = fourth.Value;
			Assert.That(samples, Is.EqualTo(expected));
		}
		finally
		{
			foreach (var labels in gauge.GetAllLabelValues().Where(l => l[1] == packet.Mac).ToArray())
				gauge.RemoveLabelled(labels);
		}
	}
}
