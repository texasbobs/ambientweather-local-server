using System.Reflection;

namespace Common;

public static class Constants
{
	private static readonly string InformationalVersion = typeof(Constants).Assembly
		.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
		?? throw new InvalidOperationException("Application informational version is unavailable.");

	public const string EnvironmentVariablePrefix = "AmbientWeather_";

	public const string ApiName = "ambientweather_api";

	public static readonly string AppVersion = InformationalVersion;
}
