using Common.Validation;
using NUnit.Framework;
using System.Globalization;

namespace UnitTests;

public class ObservationValidatorTests
{
	[TestCase("0", MeasurementKind.RelativeHumidityPercent, 0d)]
	[TestCase("100", MeasurementKind.RelativeHumidityPercent, 100d)]
	[TestCase("0", MeasurementKind.SoilMoisturePercent, 0d)]
	[TestCase("360", MeasurementKind.WindDirectionDegrees, 360d)]
	[TestCase("0", MeasurementKind.NonNegative, 0d)]
	[TestCase("0.25", MeasurementKind.UnboundedFinite, 0.25d)]
	[TestCase("3.75", MeasurementKind.UnboundedFinite, 3.75d)]
	[TestCase("-120", MeasurementKind.UnboundedFinite, -120d)]
	[TestCase("900", MeasurementKind.NonNegative, 900d)]
	[TestCase("10000", MeasurementKind.NonNegative, 10000d)]
	[TestCase("1.5", MeasurementKind.UnboundedFinite, 1.5d)]
	[TestCase("3", MeasurementKind.StrikeCount, 3d)]
	public void ValidBoundariesFractionsAndExtremeWeatherArePreserved(string raw, MeasurementKind kind, double expected)
	{
		var result = ObservationValidator.Classify(raw, kind);
		Assert.That(result.State, Is.EqualTo(MeasurementState.Valid));
		Assert.That(result.Value, Is.EqualTo(expected));
	}

	[TestCase(null, MeasurementKind.NonNegative)]
	[TestCase("", MeasurementKind.NonNegative)]
	[TestCase(" ", MeasurementKind.Positive)]
	public void MissingRemainsDistinctFromZero(string? raw, MeasurementKind kind)
		=> Assert.That(ObservationValidator.Classify(raw, kind).State, Is.EqualTo(MeasurementState.Missing));

	[TestCase("-0.01", MeasurementKind.NonNegative)]
	[TestCase("0", MeasurementKind.Positive)]
	[TestCase("100.01", MeasurementKind.RelativeHumidityPercent)]
	[TestCase("-1", MeasurementKind.SoilMoisturePercent)]
	[TestCase("-1", MeasurementKind.WindDirectionDegrees)]
	[TestCase("360.01", MeasurementKind.WindDirectionDegrees)]
	[TestCase("-1", MeasurementKind.StrikeCount)]
	[TestCase("1.5", MeasurementKind.StrikeCount)]
	[TestCase("1e9999", MeasurementKind.UnboundedFinite)]
	[TestCase("NaN", MeasurementKind.UnboundedFinite)]
	[TestCase("Infinity", MeasurementKind.UnboundedFinite)]
	[TestCase("-Infinity", MeasurementKind.UnboundedFinite)]
	[TestCase("invalid", MeasurementKind.UnboundedFinite)]
	[TestCase("1,25", MeasurementKind.UnboundedFinite)]
	public void InvalidAndNonfiniteMeasurementsAreRejected(string raw, MeasurementKind kind)
		=> Assert.That(ObservationValidator.Classify(raw, kind).State, Is.EqualTo(MeasurementState.Invalid));

	[Test]
	public void NumericParsingIsCultureIndependent()
	{
		var prior = CultureInfo.CurrentCulture;
		try
		{
			CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
			Assert.That(ObservationValidator.Classify("1.25", MeasurementKind.UnboundedFinite).Value, Is.EqualTo(1.25));
			Assert.That(ObservationValidator.Classify("1,25", MeasurementKind.UnboundedFinite).State, Is.EqualTo(MeasurementState.Invalid));
		}
		finally { CultureInfo.CurrentCulture = prior; }
	}

	[Test]
	public void LocalTextAndCloudTypedValuesShareClassificationWithoutContractMutation()
	{
		var local = ObservationValidator.Classify("27.5", MeasurementKind.NonNegative);
		var cloud = ObservationValidator.Classify((double?)27.5f, MeasurementKind.NonNegative);
		var missingCloud = ObservationValidator.Classify((double?)null, MeasurementKind.NonNegative);
		Assert.That(local, Is.EqualTo(cloud));
		Assert.That(missingCloud.State, Is.EqualTo(MeasurementState.Missing));
	}

	[Test]
	public void TimestampMissingInvalidAndHistoricalEventRemainDistinct()
	{
		var receipt = new DateTimeOffset(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);
		Assert.That(ObservationValidator.ClassifyTimestamp(null, receipt).State, Is.EqualTo(TimestampState.Missing));
		Assert.That(ObservationValidator.ClassifyTimestamp("bad-time", receipt).State, Is.EqualTo(TimestampState.Invalid));
		var historical = ObservationValidator.ClassifyUnixSeconds(1797998187, receipt);
		Assert.That(historical.State, Is.EqualTo(TimestampState.Valid));
		Assert.That(historical.Value, Is.EqualTo(DateTimeOffset.FromUnixTimeSeconds(1797998187)));
		Assert.That(ObservationValidator.ClassifyUnixSeconds(null, receipt).State, Is.EqualTo(TimestampState.Missing));
		Assert.That(ObservationValidator.ClassifyUnixSeconds(ulong.MaxValue, receipt).State, Is.EqualTo(TimestampState.Invalid));
	}

	[Test]
	public void TimestampFutureToleranceClassifiesClockSkewAndRejectsBeyondBoundary()
	{
		var receipt = new DateTimeOffset(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);
		Assert.That(ObservationValidator.ClassifyTimestamp(receipt.AddMinutes(4).ToString("O"), receipt).State, Is.EqualTo(TimestampState.ClockSkew));
		Assert.That(ObservationValidator.ClassifyTimestamp(receipt.AddMinutes(5).ToString("O"), receipt).State, Is.EqualTo(TimestampState.ClockSkew));
		Assert.That(ObservationValidator.ClassifyTimestamp(receipt.AddMinutes(5).AddTicks(1).ToString("O"), receipt).State, Is.EqualTo(TimestampState.Invalid));
		Assert.That(ObservationValidator.ClassifyTimestamp(receipt.ToString("O"), receipt).State, Is.EqualTo(TimestampState.Valid));
	}

	[Test]
	public void TimestampParsingIsCultureIndependentAndReturnsUtc()
	{
		var prior = CultureInfo.CurrentCulture;
		try
		{
			CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
			var receipt = new DateTimeOffset(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);
			var result = ObservationValidator.ClassifyTimestamp("2026-12-28T11:59:00-01:00", receipt);
			Assert.That(result.State, Is.EqualTo(TimestampState.Invalid)); // one hour beyond receipt
			result = ObservationValidator.ClassifyTimestamp("2026-12-28T12:00:00Z", receipt);
			Assert.That(result.State, Is.EqualTo(TimestampState.Valid));
			Assert.That(result.Value!.Value.Offset, Is.EqualTo(TimeSpan.Zero));
			result = ObservationValidator.ClassifyTimestamp("2026-12-28 12:00:00", receipt);
			Assert.That(result.State, Is.EqualTo(TimestampState.Valid));
			Assert.That(result.Value!.Value, Is.EqualTo(receipt));
		}
		finally { CultureInfo.CurrentCulture = prior; }
	}

	[Test]
	public void InvalidCloudTimestampIsClassifiedWithoutReceiptSubstitution()
	{
		var receipt = new DateTimeOffset(2026, 12, 28, 12, 0, 0, TimeSpan.Zero);
		var result = ObservationValidator.ClassifyTimestamp("not-a-cloud-date", receipt);
		Assert.That(result.State, Is.EqualTo(TimestampState.Invalid));
		Assert.That(result.Value, Is.Null);
	}

	[Test]
	public void MixedFieldsAreClassifiedIndependentlyWithoutApplyingUpdates()
	{
		var validHazard = ObservationValidator.Classify("85", MeasurementKind.UnboundedFinite);
		var invalidHumidity = ObservationValidator.Classify("140", MeasurementKind.RelativeHumidityPercent);
		var missingWind = ObservationValidator.Classify((string?)null, MeasurementKind.NonNegative);
		Assert.That(validHazard.State, Is.EqualTo(MeasurementState.Valid));
		Assert.That(validHazard.Value, Is.EqualTo(85));
		Assert.That(invalidHumidity.State, Is.EqualTo(MeasurementState.Invalid));
		Assert.That(missingWind.State, Is.EqualTo(MeasurementState.Missing));
	}
}
