using Common.Contracts;
using Core.AmbientWeatherNetwork.Dto;
using Common.Validation;
using Newtonsoft.Json;
using NUnit.Framework;

namespace UnitTests.Common;

public class LightningDistanceTests
{
	[TestCase("{}", null)]
	[TestCase("{\"lightning_distance\":null}", null)]
	[TestCase("{\"lightning_distance\":0}", 0)]
	[TestCase("{\"lightning_distance\":27}", 27)]
	[TestCase("{\"lightning_distance\":5.5}", 5.5)]
	public void CloudDistanceIsPreservedThroughSharedContract(string json, double? expected)
	{
		IAmbientWeatherMetrics observation = JsonConvert.DeserializeObject<Device>(json)!;
		Assert.That(observation.Lightning_Distance, Is.EqualTo((decimal?)expected));
	}

	[Test]
	public void CloudRejectsMalformedDistance()
	{
		Assert.Throws<JsonReaderException>(() =>
			JsonConvert.DeserializeObject<Device>("{\"lightning_distance\":\"invalid\"}"));
	}

	[Test]
	public void HistoricalLightningEventTimestampUsesUnixSeconds()
	{
		var receipt = new DateTimeOffset(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);
		var result = ObservationValidator.ClassifyUnixSeconds(1797998187, receipt);
		Assert.That(result.State, Is.EqualTo(TimestampState.Valid));
		Assert.That(result.Value, Is.EqualTo(DateTimeOffset.FromUnixTimeSeconds(1797998187)));
	}

	[Test]
	public void LocalSecondsAndCloudMillisecondsDtoMappingsRepresentTheSameLightningInstant()
	{
		const ulong localSeconds = 1797998187;
		const ulong cloudMilliseconds = localSeconds * 1000;
		var receipt = new DateTimeOffset(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);
		var local = new AmbientWeatherMetricsPostRequest { Lightning_Time = localSeconds };
		var cloud = JsonConvert.DeserializeObject<Device>($"{{\"lightning_time\":{cloudMilliseconds}}}")!;

		Assert.That(local.Lightning_Time, Is.EqualTo(localSeconds));
		Assert.That(cloud.Lightning_Time, Is.EqualTo(cloudMilliseconds));
		var localEvent = ObservationValidator.ClassifyUnixSeconds(local.Lightning_Time, receipt);
		var cloudEvent = ObservationValidator.ClassifyUnixMilliseconds(cloud.Lightning_Time, receipt);
		Assert.That(localEvent.State, Is.EqualTo(TimestampState.Valid));
		Assert.That(cloudEvent.State, Is.EqualTo(TimestampState.Valid));
		Assert.That(localEvent.Value, Is.EqualTo(cloudEvent.Value));
		Assert.That(localEvent.Value, Is.EqualTo(DateTimeOffset.FromUnixTimeSeconds((long)localSeconds)));
	}
}
