using Serilog.Events;
using System.Runtime.InteropServices;
using Serilog;

namespace Common.Observe;

public class LogContext
{
	public static ILogger ForClass<T>() => Log.Logger.ForContext(Serilog.Core.Constants.SourceContextPropertyName, typeof(T).Name);
	public static ILogger ForStatic(string name) => Log.Logger.ForContext(Serilog.Core.Constants.SourceContextPropertyName, name);
}

public static class Logging
{
	// Framework events can carry raw targets, model values and request scopes at any level.
	// Apply this filter before every configured sink, including Loki.
	public static bool IsSafeEvent(LogEvent entry)
	{
		if (entry.Exception != null) return false;
		return !entry.Properties.TryGetValue("SourceContext", out var source)
			|| source is ScalarValue { Value: "AWNBackgroundCollector" or "IoWrapper" };
	}

	public static void LogSystemInformation()
	{
		Log.Information("*********************************************");
		Log.Information("AmbientWeatherLocalServer Version: {@AppName} {@Version}", Statics.AppType, Constants.AppVersion);
		Log.Information("Operating System: {@Os}", SystemInformation.OS);
		Log.Information("OS Version: {@OsVersion}", SystemInformation.OSVersion);
		Log.Information("DotNet Runtime: {@DotnetRuntime}", RuntimeInformation.FrameworkDescription);
		Log.Information("Docker Deployment: {@IsDocker}", SystemInformation.RunningInDocker);
		Log.Information("*********************************************");
	}
}
