using Common.Contracts;
using Core.MetricsHandlers.PrometheusMetrics;
using NUnit.Framework;

namespace UnitTests;

public class SoilMoistureTests
{
	[TestCase(1, 11)]
	[TestCase(2, 22)]
	[TestCase(3, 33)]
	[TestCase(4, 44)]
	[TestCase(5, 55)]
	[TestCase(6, 66)]
	[TestCase(7, 77)]
	[TestCase(8, 88)]
	[TestCase(9, 99)]
	[TestCase(10, 10)]
	public async Task EachSupportedChannelPublishesItsOwnMeasurement(int channel, short value)
	{
		var mac = $"SYNTH-{Guid.NewGuid():N}";
		var packet = PacketForChannel(mac, channel, value);
		try
		{
			await new PrometheusHandler().ProcessAsync(packet, DateTimeOffset.UtcNow);
			var labels = AmbientWeatherPrometheusMetrics.SoilHum.GetAllLabelValues().Where(l => l[1] == mac).ToArray();
			Assert.That(labels, Has.Length.EqualTo(1));
			Assert.That(labels[0][0], Is.EqualTo($"soilhum{channel}"));
			Assert.That(AmbientWeatherPrometheusMetrics.SoilHum.WithLabels(labels[0]).Value, Is.EqualTo(value));
		}
		finally { RemoveSoil(mac); }
	}

	[Test]
	public async Task AllTenChannelsUpdateIndependently()
	{
		var mac = $"SYNTH-{Guid.NewGuid():N}";
		var packet = new AmbientWeatherMetricsPostRequest
		{
			Mac = mac, SoilHum1 = 1, SoilHum2 = 2, SoilHum3 = 3, SoilHum4 = 4, SoilHum5 = 5,
			SoilHum6 = 6, SoilHum7 = 7, SoilHum8 = 8, SoilHum9 = 9, SoilHum10 = 10
		};
		try
		{
			await new PrometheusHandler().ProcessAsync(packet, DateTimeOffset.UtcNow);
			var samples = AmbientWeatherPrometheusMetrics.SoilHum.GetAllLabelValues().Where(l => l[1] == mac)
				.ToDictionary(l => l[0], l => AmbientWeatherPrometheusMetrics.SoilHum.WithLabels(l).Value);
			Assert.That(samples.Count, Is.EqualTo(10));
			for (var channel = 1; channel <= 10; channel++)
				Assert.That(samples[$"soilhum{channel}"], Is.EqualTo(channel));
		}
		finally { RemoveSoil(mac); }
	}

	[Test]
	public async Task InvalidSoilValueIsOmittedWhileExplicitZeroIsPublished()
	{
		var mac = $"SYNTH-{Guid.NewGuid():N}";
		var packet = new AmbientWeatherMetricsPostRequest { Mac = mac, SoilHum1 = 0, SoilHum4 = 101 };
		try
		{
			await new PrometheusHandler().ProcessAsync(packet, DateTimeOffset.UtcNow);
			var labels = AmbientWeatherPrometheusMetrics.SoilHum.GetAllLabelValues().Where(l => l[1] == mac).ToArray();
			Assert.That(labels.Select(l => l[0]), Is.EquivalentTo(new[] { "soilhum1" }));
			Assert.That(AmbientWeatherPrometheusMetrics.SoilHum.WithLabels(labels[0]).Value, Is.Zero);
		}
		finally { RemoveSoil(mac); }
	}

	[Test]
	public async Task MissingOnlySoilMeasurementsCreateNoSeries()
	{
		var mac = $"SYNTH-{Guid.NewGuid():N}";
		try
		{
			await new PrometheusHandler().ProcessAsync(new AmbientWeatherMetricsPostRequest { Mac = mac }, DateTimeOffset.UtcNow);
			Assert.That(AmbientWeatherPrometheusMetrics.SoilHum.GetAllLabelValues().Any(l => l[1] == mac), Is.False);
		}
		finally { RemoveSoil(mac); }
	}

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

	private static AmbientWeatherMetricsPostRequest PacketForChannel(string mac, int channel, short value)
	{
		var packet = new AmbientWeatherMetricsPostRequest { Mac = mac };
		return channel switch
		{
			1 => packet with { SoilHum1 = value }, 2 => packet with { SoilHum2 = value },
			3 => packet with { SoilHum3 = value }, 4 => packet with { SoilHum4 = value },
			5 => packet with { SoilHum5 = value }, 6 => packet with { SoilHum6 = value },
			7 => packet with { SoilHum7 = value }, 8 => packet with { SoilHum8 = value },
			9 => packet with { SoilHum9 = value }, 10 => packet with { SoilHum10 = value },
			_ => throw new ArgumentOutOfRangeException(nameof(channel))
		};
	}

	private static void RemoveSoil(string mac)
	{
		foreach (var labels in AmbientWeatherPrometheusMetrics.SoilHum.GetAllLabelValues().Where(l => l[1] == mac).ToArray())
			AmbientWeatherPrometheusMetrics.SoilHum.RemoveLabelled(labels);
	}
}
