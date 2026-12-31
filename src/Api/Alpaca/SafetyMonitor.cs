using Common;
using Core.Safety;

namespace Api.Alpaca;

internal sealed class SafetyMonitor(Registration registration, Func<Decision> read)
{
	private readonly Lock _gate = new();
	private bool _connected;

	internal Reply Invoke(string method, string member, Arguments args)
	{
		lock (_gate)
		{
			if (method == "PUT")
			{
				switch (member)
				{
					case "connect" or "disconnect" or "connected":
						_connected = member == "connected" ? args.Boolean("Connected") : member == "connect";
						return new();
					case "action":
						args.Required("Action");
						args.Required("Parameters");
						break;
					case "commandblind" or "commandbool" or "commandstring":
						args.Required("Command");
						args.Boolean("Raw");
						break;
					default: throw new InvalidDataException();
				}
				return new(null, 0x400, "Member is not implemented.");
			}
			if (method != "GET") throw new InvalidDataException();
			return member switch
			{
				"name" => new(registration.DeviceName),
				"description" => new("ALS weather safety policy. No lightning protection."),
				"driverinfo" => new($"ALS SafetyMonitor {Constants.AppVersion}, calculated Magnus dew spread when enabled"),
				"driverversion" => new(Constants.AppVersion),
				"interfaceversion" => new(3),
				"supportedactions" => new(Array.Empty<string>()),
				"connected" => new(_connected),
				"connecting" => new(false),
				"issafe" or "devicestate" => Capture(member),
				_ => throw new InvalidDataException()
			};
		}
	}

	private Reply Capture(string member)
	{
		var state = new List<ObservingConditions.StateValue>();
		if (!_connected) return member == "issafe" ? new(null, 0x407, "Connect to the device first.") : new(state);
		try
		{
			var decision = read();
			if (member == "issafe") return new(decision.IsSafe == true);
			state.Add(new("IsSafe", decision.IsSafe == true));
			if (decision.EvaluatedUtc is { } utc) state.Add(new("TimeStamp", utc));
			return new(state);
		}
		catch { return new(null, 0x501, "Safety decision unavailable."); }
	}
}
