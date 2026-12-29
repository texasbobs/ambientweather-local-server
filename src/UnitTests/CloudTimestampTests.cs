using Common.Validation;
using Core.AmbientWeatherNetwork.Dto;
using Core.MetricsHandlers.PrometheusMetrics;
using Newtonsoft.Json;
using NUnit.Framework;

namespace UnitTests;

public class CloudTimestampTests
{
	private static readonly DateTimeOffset Receipt = new(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);

	[Test]
	public void CloudDateUtcIntegerMillisecondsIsConsumedAndPreservesPrecision()
	{
		var source = Receipt.AddMilliseconds(-125);
		var device = JsonConvert.DeserializeObject<Device>($"{{\"dateutc\":{source.ToUnixTimeMilliseconds()},\"tempf\":45.5}}")!;
		var result = ((IObservationTimestampSource)device).ClassifyObservationTimestamp(Receipt);

		Assert.That(result.State, Is.EqualTo(TimestampState.Valid));
		Assert.That(result.Value, Is.EqualTo(source));
		Assert.That(device.DateUtc!.Value.Kind, Is.EqualTo(DateTimeKind.Utc));
		Assert.That(device.TempF, Is.EqualTo(45.5f));
	}

	[Test]
	public void InvalidCloudDateUtcDoesNotSubstituteReceiptOrDiscardMeasurements()
	{
		var device = JsonConvert.DeserializeObject<Device>("{\"dateutc\":999999999999999999999999999999,\"tempf\":45.5}")!;
		var result = ((IObservationTimestampSource)device).ClassifyObservationTimestamp(Receipt);

		Assert.That(result.State, Is.EqualTo(TimestampState.Invalid));
		Assert.That(result.Value, Is.Null);
		Assert.That(device.DateUtc, Is.Null);
		Assert.That(device.TempF, Is.EqualTo(45.5f));
	}

	[Test]
	public async Task InvalidCloudDateUtcDoesNotPreventValidMetricWrites()
	{
		var mac = $"SYNTH-{Guid.NewGuid():N}";
		var device = JsonConvert.DeserializeObject<Device>($"{{\"mac\":\"{mac}\",\"stationtype\":\"SYNTHETIC\",\"dateutc\":\"invalid\",\"tempf\":45.5}}")!;
		device.Mac = mac;
		try
		{
			await new PrometheusHandler().ProcessAsync(device, Receipt);
			var temperatureLabels = AmbientWeatherPrometheusMetrics.Temperature.GetAllLabelValues()
				.FirstOrDefault(labels => labels[1] == mac && labels[0] == "outdoor");
			Assert.That(temperatureLabels, Is.Not.Null);
			Assert.That(AmbientWeatherPrometheusMetrics.Temperature.WithLabels(temperatureLabels!).Value, Is.EqualTo(45.5));
			Assert.That(AmbientWeatherPrometheusMetrics.DateUtc.GetAllLabelValues().Any(labels => labels[1] == mac), Is.False);
		}
		finally
		{
			foreach (var labels in AmbientWeatherPrometheusMetrics.Temperature.GetAllLabelValues().Where(labels => labels[1] == mac).ToArray())
				AmbientWeatherPrometheusMetrics.Temperature.RemoveLabelled(labels);
			foreach (var labels in AmbientWeatherPrometheusMetrics.DateUtc.GetAllLabelValues().Where(labels => labels[1] == mac).ToArray())
				AmbientWeatherPrometheusMetrics.DateUtc.RemoveLabelled(labels);
		}
	}

	[Test]
	public void MissingCloudDateUtcRemainsMissing()
	{
		var device = JsonConvert.DeserializeObject<Device>("{\"tempf\":45.5}")!;
		var result = ((IObservationTimestampSource)device).ClassifyObservationTimestamp(Receipt);
		Assert.That(result.State, Is.EqualTo(TimestampState.Missing));
		Assert.That(device.DateUtc, Is.Null);
	}

	[Test]
	public void CloudIsoDateDoesNotImplicitlyReplaceMissingDateUtc()
	{
		var device = JsonConvert.DeserializeObject<Device>("{\"date\":\"2026-12-28T11:59:00Z\",\"tempf\":45.5}")!;
		var result = ((IObservationTimestampSource)device).ClassifyObservationTimestamp(Receipt);
		Assert.That(result.State, Is.EqualTo(TimestampState.Missing));
		Assert.That(result.Value, Is.Null);
		Assert.That(device.TempF, Is.EqualTo(45.5f));
	}

	[Test]
	public void CloudIsoDateParserRetainsDocumentedUtcMilliseconds()
	{
		var result = ObservationValidator.ClassifyCloudIsoDate("2026-12-28T11:59:59.875Z", Receipt);
		Assert.That(result.State, Is.EqualTo(TimestampState.Valid));
		Assert.That(result.Value, Is.EqualTo(Receipt.AddMilliseconds(-125)));
	}
}
