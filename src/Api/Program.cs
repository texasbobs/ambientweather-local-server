using Api;
using Serilog;

try
{
	var app = await ApplicationHost.BuildAsync(args);
	if (app != null) await app.RunAsync();
}
catch (ConfigurationProblem problem)
{
	Console.Error.WriteLine($"ALS host failed. {problem.Message}");
	Environment.ExitCode = 1;
}
catch (Exception)
{
	// Configuration binding and host startup exceptions may include raw settings.
	Console.Error.WriteLine("ALS host failed. Check configuration and service availability.");
	Environment.ExitCode = 1;
}

public partial class Program { }
