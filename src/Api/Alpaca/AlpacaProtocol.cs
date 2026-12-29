using Microsoft.AspNetCore.Http.Features;
using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Api.Alpaca;

internal sealed class AlpacaProtocol(Registration registration, Func<string, string, Arguments, Reply> invoke)
{
	private const string ServerName = "Ambient Weather Local Server";
	private static readonly JsonSerializerOptions Json = new() { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull };
	private readonly string _devicePath = $"/api/v1/{registration.DeviceType.ToLowerInvariant()}/";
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
				var setup = $"/setup/v1/{registration.DeviceType.ToLowerInvariant()}/{registration.DeviceNumber}/setup";
				if (request.Method != "GET" || path != "/setup" && path != setup)
					return Results.StatusCode(403);
				return Results.Content($"""
					<!doctype html><title>{ServerName} setup</title>
					<h1>{ServerName}</h1><p>Manufacturer ALS, ObservingConditions driver 1.0</p>
					<a href="{setup}">{WebUtility.HtmlEncode(registration.DeviceName)}</a>
					<p>On the server edit configuration.local.json and restart ALS.
					Set Api.HostUrl for HTTP and Integrations.Alpaca.DiscoveryPort for UDP.
					Under Integrations.Alpaca.ObservingConditions set Name, DeviceNumber, UniqueId,
					StationId and Source (Local or Cloud). Keep the GUID stable.</p>
					""", "text/html");
			}

			if (http.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } limit)
				limit.MaxRequestBodySize = Math.Min(limit.MaxRequestBodySize ?? long.MaxValue, 16384);
			var args = await Arguments.Read(request);
			var client = args.Id("ClientTransactionID");
			_ = args.Id("ClientID");
			Reply result;
			if (path.StartsWith("/management", StringComparison.Ordinal) && request.Method == "GET")
			{
				result = path switch
				{
					"/management/apiversions" => new(new[] { 1 }),
					"/management/v1/description" => new(new { ServerName, Manufacturer = "ALS", ManufacturerVersion = "1.0", Location = "Local network" }),
					"/management/v1/configureddevices" => new(new[] { registration }),
					_ => throw new InvalidDataException()
				};
			}
			else
			{
				if (!path.StartsWith(_devicePath, StringComparison.Ordinal) ||
					path[_devicePath.Length..].Split('/') is not [var number, var member] ||
					Arguments.UInt(number) != registration.DeviceNumber) return BadRequest();
				result = invoke(request.Method, member, args);
			}
			return Results.Json(new
			{
				ClientTransactionID = client,
				ServerTransactionID = Interlocked.Increment(ref _transaction),
				result.ErrorNumber, result.ErrorMessage, result.Value
			}, Json);
		}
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
