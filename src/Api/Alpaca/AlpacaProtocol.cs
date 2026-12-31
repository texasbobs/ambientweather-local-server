using Common;
using Microsoft.AspNetCore.Http.Features;
using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Api.Alpaca;

internal sealed class AlpacaProtocol(Device[] devices)
{
	private const string ServerName = "Ambient Weather Local Server";
	private static readonly JsonSerializerOptions Json = new() { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };
	private readonly Registration[] _registrations = devices.Select(d => d.Registration).ToArray();
	private uint _transaction;

	internal async Task<IResult> Handle(HttpContext http)
	{
		http.Response.Headers.CacheControl = "no-store";
		try
		{
			var request = http.Request;
			var path = request.Path.Value!.TrimEnd('/');
			if (path != path.ToLowerInvariant()) return BadRequest();
			if (path.StartsWith("/setup", StringComparison.Ordinal))
			{
				if (request.Method != "GET" || path != "/setup" && !_registrations.Any(r => r.Setup == path))
					return Results.StatusCode(403);
				var links = string.Join(" ", _registrations.Select(r => $"<a href=\"{r.Setup}\">{WebUtility.HtmlEncode(r.DeviceName)}</a>"));
				return Results.Content($"""
					<!doctype html><title>{ServerName} setup</title>
					<h1>{ServerName}</h1><p>Manufacturer ALS, application version {Constants.AppVersion}</p>
					{links}
					<p>On the server edit configuration.local.json and restart ALS.
					Set Api.HostUrl for HTTP and Integrations.Alpaca.DiscoveryPort for UDP.
					Under Integrations.Alpaca.ObservingConditions set Name, DeviceNumber, UniqueId,
					StationId and Source (Local or Cloud). Keep the GUID stable. SafetyMonitor requires separate Safety policy and offline commissioning. No lightning protection.</p>
					""", "text/html");
			}

			if (http.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
				limit.MaxRequestBodySize = Math.Min(limit.MaxRequestBodySize ?? long.MaxValue, 16384);
			var args = await Arguments.Read(request);
			http.RequestAborted.ThrowIfCancellationRequested();
			var client = args.Id("ClientTransactionID");
			_ = args.Id("ClientID");
			Reply result;
			if (path.StartsWith("/management", StringComparison.Ordinal) && request.Method == "GET")
			{
				result = path switch
				{
					"/management/apiversions" => new(new[] { 1 }),
					"/management/v1/description" => new(new { ServerName, Manufacturer = "ALS", ManufacturerVersion = Constants.AppVersion, Location = "Local network" }),
					"/management/v1/configureddevices" => new(_registrations),
					_ => throw new InvalidDataException()
				};
			}
			else
			{
				var device = devices.FirstOrDefault(d => path.StartsWith(d.Registration.Path, StringComparison.Ordinal));
				if (device == null || path[device.Registration.Path.Length..].Split('/') is not [var number, var member] ||
					Arguments.UInt(number) != device.Registration.DeviceNumber) return BadRequest();
				result = device.Invoke(request.Method, member, args);
			}
			return Results.Json(new
			{
				ClientTransactionID = client,
				ServerTransactionID = Interlocked.Increment(ref _transaction),
				result.ErrorNumber, result.ErrorMessage, result.Value
			}, Json);
		}
		catch (Exception) when (http.RequestAborted.IsCancellationRequested) { throw new OperationCanceledException(http.RequestAborted); }
		catch (Exception ex) when (ex is InvalidDataException or BadHttpRequestException or FormatException)
		{
			return BadRequest();
		}
		catch (Exception)
		{
			return Results.Text("Alpaca request failed.", statusCode: 500);
		}
	}

	private static IResult BadRequest() => Results.Text("Invalid Alpaca path, method or parameters.", statusCode: 400);
}

internal sealed record Reply(object? Value = null, int ErrorNumber = 0, string ErrorMessage = "");

internal sealed class Arguments(Dictionary<string, string> values)
{
	internal static async Task<Arguments> Read(HttpRequest request)
	{
		// Alpaca reference v12 sections 2.2.2 and 2.2.3 distinguish query and form keys.
		var comparer = request.Method == "PUT" ? StringComparer.Ordinal : StringComparer.OrdinalIgnoreCase;
		var values = new Dictionary<string, string>(comparer);
		IEnumerable<KeyValuePair<string, Microsoft.Extensions.Primitives.StringValues>> pairs = request.Method switch
		{
			"GET" => request.Query,
			"PUT" when request.ContentLength == 0 => [],
			"PUT" when request.GetTypedHeaders().ContentType?.MediaType.Value?.Equals(
				"application/x-www-form-urlencoded", StringComparison.OrdinalIgnoreCase) == true =>
				await request.ReadFormAsync(request.HttpContext.RequestAborted),
			_ => throw new InvalidDataException()
		};
		foreach (var (name, value) in pairs)
		{
			if (value.Count != 1 || !values.TryAdd(name, value.ToString())) throw new InvalidDataException();
		}
		return new(values);
	}

	internal string Required(string name) => values.TryGetValue(name, out var value) ? value : throw new InvalidDataException();
	internal static uint UInt(string text) => uint.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var id)
		? id : throw new InvalidDataException();
	internal uint Id(string name) => values.TryGetValue(name, out var text) ? UInt(text) : 0;
	internal bool Boolean(string name) => bool.TryParse(Required(name), out var value) ? value : throw new InvalidDataException();
}
