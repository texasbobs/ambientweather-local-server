using Api.Controllers;
using Common.Contracts;
using Core.MetricsHandlers;
using Core.MetricsHandlers.PrometheusMetrics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Primitives;
using NUnit.Framework;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace UnitTests;

[NonParallelizable]
public class IngestionAtomicityTests
{
	[Test]
	public async Task SemanticallyInvalidFieldsAreOmittedAndValidZeroIsPublished()
	{
		var mac = $"SYNTH-{Guid.NewGuid():N}";
		var packet = new AmbientWeatherMetricsPostRequest
		{
			Mac = mac, StationType = "SYNTHETIC", TempF = 81.5f, Humidity = 101,
			WindSpeedMph = -1, DailyRainIn = 0
		};
		try
		{
			await new PrometheusHandler().ProcessAsync(packet, DateTimeOffset.UtcNow);
			Assert.That(Find(AmbientWeatherPrometheusMetrics.Temperature, mac, "outdoor"), Is.EqualTo(81.5));
			Assert.That(Find(AmbientWeatherPrometheusMetrics.Rain, mac, "daily"), Is.EqualTo(0));
			Assert.That(Has(AmbientWeatherPrometheusMetrics.Humidity, mac, "outdoor"), Is.False);
			Assert.That(Has(AmbientWeatherPrometheusMetrics.WindSpeed, mac, "wind"), Is.False);
		}
		finally { Remove(mac); }
	}

	[Test]
	public async Task MissingAndInvalidFieldsLeavePreviouslyPublishedGaugesUntouched()
	{
		var mac = $"SYNTH-{Guid.NewGuid():N}";
		try
		{
			var handler = new PrometheusHandler();
			await handler.ProcessAsync(new AmbientWeatherMetricsPostRequest { Mac = mac, TempF = 68 }, DateTimeOffset.UtcNow);
			await handler.ProcessAsync(new AmbientWeatherMetricsPostRequest { Mac = mac, TempF = null, Humidity = -1 }, DateTimeOffset.UtcNow);
			Assert.That(Find(AmbientWeatherPrometheusMetrics.Temperature, mac, "outdoor"), Is.EqualTo(68));
			Assert.That(Has(AmbientWeatherPrometheusMetrics.Humidity, mac, "outdoor"), Is.False);
		}
		finally { Remove(mac); }
	}

	[Test]
	public async Task AllInvalidAndMissingPacketsApplyNoMetricWrites()
	{
		var invalidMac = $"SYNTH-{Guid.NewGuid():N}";
		var missingMac = $"SYNTH-{Guid.NewGuid():N}";
		try
		{
			var handler = new PrometheusHandler();
			await handler.ProcessAsync(new AmbientWeatherMetricsPostRequest { Mac = invalidMac, Humidity = 101, WindSpeedMph = -1 }, DateTimeOffset.UtcNow);
			await handler.ProcessAsync(new AmbientWeatherMetricsPostRequest { Mac = missingMac }, DateTimeOffset.UtcNow);
			Assert.That(AnyMetric(invalidMac), Is.False);
			Assert.That(AnyMetric(missingMac), Is.False);
		}
		finally { Remove(invalidMac); Remove(missingMac); }
	}

	[Test]
	public void PreparationFailureOccursBeforeAnyApplyCallback()
	{
		var mac = $"SYNTH-{Guid.NewGuid():N}";
		var packet = new AmbientWeatherMetricsPostRequest { Mac = mac, TempF = 42, Humidity = 50, WindSpeedMph = 3 };
		var applied = false;
		try
		{
			Assert.Throws<InvalidOperationException>(() =>
			{
				var plan = PrometheusPacketWriter.Prepare(packet, DateTimeOffset.UtcNow, readProperty: property =>
					property.Name == nameof(IAmbientWeatherMetrics.WindSpeedMph)
						? throw new InvalidOperationException("synthetic preparation failure")
						: property.GetValue(packet));
				PrometheusPacketWriter.Apply(plan, _ => applied = true);
			});
			Assert.That(applied, Is.False);
			Assert.That(AnyMetric(mac), Is.False);
		}
		finally { Remove(mac); }
	}

	[Test]
	public void ApplyFailureCanLeaveEarlierWritesAppliedAndDoesNotClaimRollback()
	{
		var first = new PreparedMetricWrite(AmbientWeatherPrometheusMetrics.Temperature, new[] { "outdoor", "FAILTEST", "SYNTHETIC", "local" }, 1);
		var second = first with { Value = 2 };
		var applied = new List<double>();
		Assert.Throws<InvalidOperationException>(() => PrometheusPacketWriter.Apply(new[] { first, second }, write =>
		{
			if (write.Value == 2) throw new InvalidOperationException("synthetic apply failure");
			applied.Add(write.Value);
		}));
		Assert.That(applied, Is.EqualTo(new[] { 1d }));
	}

	[Test]
	public async Task ValidationDiagnosticsDoNotIncludeCredentialOrStationSentinels()
	{
		var sentinel = $"SyntheticCredential-{Guid.NewGuid():N}";
		var sink = new CollectingSink();
		var previous = Log.Logger;
		try
		{
			Log.Logger = new LoggerConfiguration().WriteTo.Sink(sink).CreateLogger();
			await new PrometheusHandler().ProcessAsync(new AmbientWeatherMetricsPostRequest
			{
				Mac = sentinel, PassKey = sentinel, StationType = sentinel, Humidity = 101
			}, DateTimeOffset.UtcNow);
			Assert.That(sink.Events, Is.Not.Empty);
			Assert.That(string.Join("\n", sink.Events.Select(e => e.RenderMessage())), Does.Not.Contain(sentinel));
		}
		finally
		{
			Log.Logger = previous;
		}
	}

	[Test]
	public async Task SharedApplyBoundarySerializesLocalAndCloudWriterOperations()
	{
		var gauge = AmbientWeatherPrometheusMetrics.Temperature;
		var write = new PreparedMetricWrite(gauge, new[] { "outdoor", "SYNTH-LOCK", "SYNTHETIC", "local" }, 1);
		var firstEntered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
		var secondAttempted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
		var releaseFirst = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
		var order = new List<string>();
		var local = Task.Run(() => PrometheusPacketWriter.Apply(new[] { write }, _ =>
		{
			lock (order) order.Add("local-enter");
			firstEntered.SetResult(true);
			releaseFirst.Task.GetAwaiter().GetResult();
			lock (order) order.Add("local-exit");
		}));
		await firstEntered.Task.WaitAsync(TimeSpan.FromSeconds(5));
		var cloud = Task.Run(() =>
		{
			secondAttempted.SetResult(true);
			PrometheusPacketWriter.Apply(new[] { write with { Labels = new[] { "outdoor", "SYNTH-LOCK", "SYNTHETIC", "cloud" } } }, _ =>
			{
				lock (order) order.Add("cloud-enter");
			});
		});
		await secondAttempted.Task.WaitAsync(TimeSpan.FromSeconds(5));
		releaseFirst.SetResult(true);
		await Task.WhenAll(local, cloud).WaitAsync(TimeSpan.FromSeconds(5));
		Assert.That(order, Is.EqualTo(new[] { "local-enter", "local-exit", "cloud-enter" }));
	}

	[TestCase("tempf", "TEMPf")]
	[TestCase("request.TempF", "request.tempf")]
	[TestCase("tempf", "request.tempf")]
	[TestCase("ReQuEsT.TeMpF", "TEMPF")]
	[TestCase("mac", "REQUEST.Mac")]
	[TestCase("request.stationtype", "StationType")]
	[TestCase("dateutc", "request.DateUtc")]
	public void DuplicateRecognizedParametersAreFoundCaseInsensitively(string first, string second)
	{
		var values = new List<KeyValuePair<string, StringValues>>
		{
			new(first, new StringValues("1")), new(second, new StringValues("2"))
		};
		Assert.That(AmbientWeatherMetricsController.HasDuplicateRecognizedQueryParameter(values), Is.True);
	}

	[TestCase("tempf")]
	[TestCase("REQUEST.tempf")]
	public void MultipleValuesOnOneRecognizedKeyAreDuplicatesEvenWhenEqual(string key)
	{
		var values = new[] { new KeyValuePair<string, StringValues>(key, new StringValues(new[] { "81", "81" })) };
		Assert.That(AmbientWeatherMetricsController.HasDuplicateRecognizedQueryParameter(values), Is.True);
	}

	[Test]
	public void DistinctPropertiesAndUnsupportedNamesDoNotCollide()
	{
		var keys = new[] { "tempf", "request.humidity", "other.tempf", "request.request.tempf",
			"request.request.humidity", "future", "request.future" };
		var values = keys.Select(key => new KeyValuePair<string, StringValues>(key, "1"));
		Assert.That(AmbientWeatherMetricsController.HasDuplicateRecognizedQueryParameter(values), Is.False);
	}

	[Test]
	public void UnknownDuplicateParametersRemainIgnored()
	{
		var values = new[] { new KeyValuePair<string, StringValues>("future_sensor_field", new StringValues(new[] { "1", "2" })) };
		Assert.That(AmbientWeatherMetricsController.HasDuplicateRecognizedQueryParameter(values), Is.False);
	}

	[Test]
	public void LocalWireTimestampIsExtractedWithoutChangingRecognizedNameMatching()
	{
		var query = new List<KeyValuePair<string, StringValues>>
		{
			new("request.DATEUTC", new StringValues("2026-12-28 12:00:00")),
			new("unknown", new StringValues("ignore"))
		};
		Assert.That(AmbientWeatherMetricsController.GetRawDateUtc(query), Is.EqualTo("2026-12-28 12:00:00"));
		Assert.That(AmbientWeatherMetricsController.GetRawDateUtc(new[]
		{
			new KeyValuePair<string, StringValues>("other", new StringValues("x"))
		}), Is.Null);
	}

	[TestCase("?tempf=1&TEMPF=2")]
	[TestCase("?tempf=81&request.tempf=82&request.humidity=55")]
	public async Task ControllerReturnsEmptySuccessForUnknownParametersAndRejectsDuplicateBeforeHandler(string query)
	{
		var handler = new CountingHandler();
		var controller = new AmbientWeatherMetricsController(new[] { handler });
		controller.ControllerContext = new ControllerContext
		{
			HttpContext = new DefaultHttpContext()
		};
		controller.HttpContext.Request.QueryString = new QueryString("?unknown=1&unknown=2");
		var success = await controller.GetAsync(new AmbientWeatherMetricsPostRequest());
		Assert.That(success, Is.TypeOf<EmptyResult>());
		Assert.That(handler.Calls, Is.EqualTo(1));

		controller.HttpContext.Request.QueryString = new QueryString(query);
		var rejected = await controller.GetAsync(new AmbientWeatherMetricsPostRequest());
		Assert.That(rejected, Is.TypeOf<BadRequestObjectResult>());
		Assert.That(handler.Calls, Is.EqualTo(1));
	}

	private static bool AnyMetric(string mac) => new[]
	{
		AmbientWeatherPrometheusMetrics.Temperature, AmbientWeatherPrometheusMetrics.Humidity,
		AmbientWeatherPrometheusMetrics.Rain, AmbientWeatherPrometheusMetrics.WindSpeed
	}.Any(gauge => gauge.GetAllLabelValues().Any(labels => labels[1] == mac));

	private static bool Has(Prometheus.Gauge gauge, string mac, string type)
		=> gauge.GetAllLabelValues().Any(labels => labels[1] == mac && labels[0] == type);

	private static double? Find(Prometheus.Gauge gauge, string mac, string type)
	{
		var labels = gauge.GetAllLabelValues().FirstOrDefault(labels => labels[1] == mac && labels[0] == type);
		return labels is null ? null : gauge.WithLabels(labels).Value;
	}

	private static void Remove(string mac)
	{
		foreach (var gauge in new[]
		{
			AmbientWeatherPrometheusMetrics.Temperature, AmbientWeatherPrometheusMetrics.Humidity,
			AmbientWeatherPrometheusMetrics.Rain, AmbientWeatherPrometheusMetrics.WindSpeed,
			AmbientWeatherPrometheusMetrics.SolarRadiation, AmbientWeatherPrometheusMetrics.UVIndex,
			AmbientWeatherPrometheusMetrics.WindDirection, AmbientWeatherPrometheusMetrics.FeelsLike,
			AmbientWeatherPrometheusMetrics.DewPoint, AmbientWeatherPrometheusMetrics.BaromRelIn,
			AmbientWeatherPrometheusMetrics.BaromAbsIn, AmbientWeatherPrometheusMetrics.SoilHum,
			AmbientWeatherPrometheusMetrics.LowBattery, AmbientWeatherPrometheusMetrics.DateUtc
		})
			foreach (var labels in gauge.GetAllLabelValues().Where(labels => labels[1] == mac).ToArray())
				gauge.RemoveLabelled(labels);
	}

	private sealed class CountingHandler : IMetricsHandler
	{
		public int Calls { get; private set; }
		public Task ProcessAsync(IAmbientWeatherMetrics metrics) { Calls++; return Task.CompletedTask; }
	}

	private sealed class CollectingSink : ILogEventSink
	{
		public List<LogEvent> Events { get; } = new();
		public void Emit(LogEvent logEvent) => Events.Add(logEvent);
	}
}
