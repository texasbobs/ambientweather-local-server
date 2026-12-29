using Common.Contracts;
using Core.AmbientWeatherNetwork.Dto;
using Core.MetricsHandlers.PrometheusMetrics;
using Core.Weather;
using Newtonsoft.Json;
using NUnit.Framework;
using Local = Common.Contracts.AmbientWeatherMetricsPostRequest;

namespace UnitTests;

public class WeatherCatalogTests
{
	[Test]
	public void CatalogCoversBothContractsAndMatchesLegacyMappings()
	{
		var contract = typeof(IAmbientWeatherMetrics).GetProperties().Where(p => p.CanWrite).ToArray();
		Assert.That(contract, Has.Length.EqualTo(159));
		foreach (var type in new[] { typeof(Local), typeof(Device) })
			Assert.That(type.GetProperties().Where(p => p.CanWrite).Select(p => (p.Name, p.PropertyType)),
				Is.EquivalentTo(contract.Select(p => (p.Name, p.PropertyType))));
		var names = contract.Select(p => p.Name).Except(["Mac", "StationType", "PassKey", "DateUtc"]);
		var mapped = PrometheusPacketWriter.CreateFields();
		Assert.That(mapped.Count, Is.EqualTo(91));
		foreach (var source in new[] { Source.Local, Source.Cloud })
		{
			var keys = Fields.For(source);
			Assert.That(keys.Length, Is.EqualTo(155));
			Assert.That(keys.Select(k => k.Name), Is.EquivalentTo(names));
			Assert.That(keys.Where(k => k.Legacy).Select(k => k.Name), Is.EquivalentTo(mapped.Keys));
			Assert.That(keys.Count(k => !k.Legacy), Is.EqualTo(64));
			foreach (var key in keys.Where(k => k.Legacy))
				Assert.That(key.Rule, Is.EqualTo(mapped[key.Name].Kind), key.Name);
		}
	}

	[Test]
	public void EverySelectorReadsExactlyItsOwnChannelAndIgnoresUnknownNames()
	{
		var clock = new WeatherClock();
		var store = new WeatherStore(new(), clock);
		foreach (var source in new[] { Source.Local, Source.Cloud })
		{
			var keys = Fields.For(source);
			foreach (var key in keys)
			{
				var json = $$"""{"{{key.Name}}":1,"soilhum11":90,"temp0f":50,"leak5":1}""";
				IAmbientWeatherMetrics dto = source == Source.Local
					? JsonConvert.DeserializeObject<Local>(json)!
					: JsonConvert.DeserializeObject<Device>(json)!;
				var packet = store.Prepare(dto, clock.Date());
				Assert.That(packet.Reports.Single().Key, Is.SameAs(key), key.Name);
			}
		}
	}

	[Test]
	public void CloudAliasesRemainUnboundAndFractionalUvFailsDecoding()
	{
		Assert.Throws<JsonReaderException>(() => JsonConvert.DeserializeObject<Device>("""{"uv":3.75}"""));
		var device = JsonConvert.DeserializeObject<Device>("""{"24hourrainin":1,"totalrainin":2,"pm10_in_aqin":3}""")!;
		Assert.That(device.TwentyFourHourRainIn, Is.Null);
		Assert.That(device.TotalRain, Is.Null);
		Assert.That(device.PM10_In, Is.Null);
		Assert.That(typeof(Local).GetProperty("UV")!.PropertyType, Is.EqualTo(typeof(short?)));
		Assert.That(typeof(Device).GetProperty("UV")!.PropertyType, Is.EqualTo(typeof(short?)));
	}
}
