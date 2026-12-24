using Common;
using Common.Observe;
using Core.AmbientWeatherNetwork;
using Core.GitHub;
using Core.MetricsHandlers;
using Core.MetricsHandlers.PrometheusMetrics;
using Core.Settings;
using Microsoft.Extensions.Caching.Memory;
using Philosowaffle.Capability.ReleaseChecks;
using Prometheus;
using Serilog;
using Serilog.Enrichers.Span;
using System.Reflection;

///////////////////////////////////////////////////////////
/// STATICS
///////////////////////////////////////////////////////////
Statics.AppType = Constants.ApiName;
Statics.MetricPrefix = Constants.ApiName;
Statics.TracingService = Constants.ApiName;

///////////////////////////////////////////////////////////
/// HOST
///////////////////////////////////////////////////////////
try
{
	await RunServerAsync(args);
}
catch (Exception)
{
	// Configuration binding and host startup exceptions may include raw settings.
	Console.Error.WriteLine("ALS host failed. Check configuration and service availability.");
	Environment.ExitCode = 1;
}

static async Task RunServerAsync(string[] args)
{
	var builder = WebApplication.CreateBuilder(args);

	builder.Configuration
		.AddJsonFile(Path.Join(Environment.CurrentDirectory, "configuration.local.json"), optional: true, reloadOnChange: true)
		.AddEnvironmentVariables(prefix: Constants.EnvironmentVariablePrefix)
		.AddCommandLine(args);

	var config = new AppConfiguration();
	ConfigurationSetup.LoadConfigValues(builder.Configuration, config);

	builder.WebHost.CaptureStartupErrors(false).UseUrls(config.Api.HostUrl);

	builder.Host.UseSerilog((ctx, logConfig) =>
	{
		logConfig
		.ReadFrom.Configuration(ctx.Configuration, new Serilog.Settings.Configuration.ConfigurationReaderOptions { SectionName = "Observability:Serilog" })
		.Enrich.WithSpan()
		.Filter.ByIncludingOnly(Logging.IsSafeEvent);
	});

	if (config.AmbientWeatherSettings.EnrichFromAmbientWeatherNetwork
		&& config.AmbientWeatherSettings.IsValid())
	{
		builder.Services.AddHostedService<AWNBackgroundCollector>();
	}


	///////////////////////////////////////////////////////////
	/// SERVICES
	///////////////////////////////////////////////////////////
	builder.Services.AddControllers().ConfigureApiBehaviorOptions(options =>
	{
		// Keep field-specific validation errors without echoing attempted values.
		var validationResponse = options.InvalidModelStateResponseFactory;
		options.InvalidModelStateResponseFactory = context =>
		{
			foreach (var entry in context.ModelState.Values.Where(entry => entry.Errors.Count > 0))
			{
				entry.Errors.Clear();
				entry.Errors.Add("Invalid measurement.");
			}
			return validationResponse(context);
		};
		// Keep the validation problem type returned by the .NET 6 receiver.
		options.ClientErrorMapping[StatusCodes.Status400BadRequest].Link =
			"https://tools.ietf.org/html/rfc7231#section-6.5.1";
	});
	builder.Services.AddEndpointsApiExplorer();
	builder.Services.AddSwaggerGen(c =>
	{
		c.SwaggerDoc("v1", new Microsoft.OpenApi.OpenApiInfo() { Title = $"{Constants.ApiName}", Version = "v1" });
		var executingAssembly = Assembly.GetExecutingAssembly();
		var referencedAssemblies = executingAssembly.GetReferencedAssemblies();
		var docPaths = referencedAssemblies
						.Union(new AssemblyName[] { executingAssembly.GetName() })
						.Select(a => Path.Combine(AppContext.BaseDirectory, $"{a.Name}.xml"))
						.Where(f => File.Exists(f)).ToArray();
		foreach (var docPath in docPaths)
			c.IncludeXmlComments(docPath);
	});

	// AWN API
	builder.Services.AddSingleton<IApiClient, Core.AmbientWeatherNetwork.ApiClient>();

	// CACHE
	builder.Services.AddSingleton<IMemoryCache, MemoryCache>();

	// RELEASE CHECKS
	builder.Services.AddGitHubReleaseChecker();

	// HANDLERS
	builder.Services.AddTransient<IMetricsHandler, PrometheusHandler>();

	// IO & CONFIG
	builder.Services.AddSingleton<IIoWrapper, IoWrapper>();

	// SETTINGS
	builder.Services.AddSingleton<ISettingsService, FileBasedSettingsService>();

	Log.Logger = new LoggerConfiguration()
					.ReadFrom.Configuration(builder.Configuration, new Serilog.Settings.Configuration.ConfigurationReaderOptions { SectionName = "Observability:Serilog" })
					.Filter.ByIncludingOnly(Logging.IsSafeEvent)
					.CreateLogger();

	// prometheus-net 8 registers additional Meter and EventCounter adapters by default.
	Prometheus.Metrics.SuppressDefaultMetrics(new SuppressDefaultMetricOptions
	{
		SuppressDebugMetrics = true,
		SuppressMeters = true,
		SuppressEventCounters = true
	});

	Logging.LogSystemInformation();
	Common.Observe.Metrics.CreateAppInfo();

	FlurlConfiguration.Configure(config.Observability);
	Tracing.EnableApiTracing(builder.Services, config.Observability.Traces);

	///////////////////////////////////////////////////////////
	/// APP
	///////////////////////////////////////////////////////////

	var app = builder.Build();
	app.Lifetime.ApplicationStarted.Register(() => Log.Information("ALS started"));
	app.Lifetime.ApplicationStopping.Register(() => Log.Information("ALS stopping"));

	// Setup initial Tracing Source
	Tracing.Source = new(Statics.TracingService);

	// Never let the development exception page render headers, queries or stack traces.
	app.UseExceptionHandler(error => error.Run(context =>
	{
		context.Response.StatusCode = StatusCodes.Status500InternalServerError;
		Log.Error("HTTP request failed");
		return Task.CompletedTask;
	}));

	app.UseCors(options =>
	{
		options
		.SetIsOriginAllowed((_) => true)
		.AllowAnyHeader();
	});

	app.UseSwagger();
	app.UseSwaggerUI();

	app.Use(async (context, next) =>
	{
		using var trace = Tracing.Trace("ALS.Request");
		await next.Invoke();
		trace?.SetTag("http.response.status_code", context.Response.StatusCode);
		Log.Verbose("HTTP request completed with status {StatusCode}", context.Response.StatusCode);
	});

	if (config.Observability.Metrics.Enabled)
	{
		Log.Information("Metrics Enabled");
		Common.Observe.Metrics.EnableCollector(config.Observability.Metrics);

		app.MapMetrics();
		app.UseHttpMetrics();
	}

	app.UseAuthorization();
	app.MapControllers();

	var githubService = app.Services.GetService<IGitHubReleaseCheckService>();
	var latestVersionInformation = await githubService!.GetLatestReleaseInformationAsync("philosowaffle", "ambientweather-local-server", Constants.AppVersion);
	if (latestVersionInformation.IsReleaseNewerThanInstalledVersion)
	{
		Log.Information("*********************************************");
		Log.Information("A new version is available.");
		Log.Information("*********************************************");
	}

	await app.RunAsync();
}
