using Common.Contracts;
using Core.AmbientWeatherNetwork.Dto;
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
}
