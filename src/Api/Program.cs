using Api;
using Api.Rest;
using Common;
using Common.Observe;
using Core.AmbientWeatherNetwork;
using Core.Settings;
using Core.Weather;
using Microsoft.Extensions.Caching.Memory;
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

static async Task RunServerAsync(string[] args)
{
	var commission = args.Contains("--commission-safety", StringComparer.Ordinal);
	if (commission) args = args.Where(a => a != "--commission-safety").ToArray();
	var builder = WebApplication.CreateBuilder(args);

	builder.Configuration
		.AddJsonFile(Path.Join(Environment.CurrentDirectory, "configuration.local.json"), optional: true, reloadOnChange: true)
		.AddEnvironmentVariables(prefix: Constants.EnvironmentVariablePrefix)
		.AddCommandLine(args);

	var config = StartupConfiguration.Load(builder.Configuration, Console.Error);

	builder.WebHost.CaptureStartupErrors(false).UseUrls(config.Api.HostUrl);

	builder.Host.UseSerilog((ctx, logConfig) =>
	{
		logConfig
		.ReadFrom.Configuration(ctx.Configuration, new Serilog.Settings.Configuration.ConfigurationReaderOptions { SectionName = "Observability:Serilog" })
		.Enrich.WithSpan()
		.Filter.ByIncludingOnly(Logging.IsSafeEvent);
	});

	var cloudRegistered = config.AmbientWeatherSettings.EnrichFromAmbientWeatherNetwork
		&& config.AmbientWeatherSettings.IsValid();
	if (cloudRegistered)
	{
		builder.Services.AddSingleton<IApiClient, Core.AmbientWeatherNetwork.ApiClient>();
		builder.Services.AddHostedService(provider => new AWNBackgroundCollector(
			provider.GetRequiredService<ISettingsService>(), provider.GetRequiredService<IApiClient>(),
			provider.GetRequiredService<WeatherPipeline>(), Task.Delay));
	}
	else if (config.AmbientWeatherSettings.EnrichFromAmbientWeatherNetwork)
	{
		Console.Error.WriteLine("ALS warning. AmbientWeather polling is inactive. Supply ApplicationKey, UserApiKey and positive PollingFrequencySeconds.");
	}

	///////////////////////////////////////////////////////////
	/// SERVICES
	///////////////////////////////////////////////////////////
	builder.Services.AddControllers(options =>
		options.Conventions.Add(new IngestionRoute(config.Api.IngestionPath)))
		.ConfigureApiBehaviorOptions(options =>
	{
		// Keep field-specific validation errors without echoing attempted values.
		var validationResponse = options.InvalidModelStateResponseFactory;
		options.InvalidModelStateResponseFactory = context =>
		{
			if (context.ActionDescriptor is Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor action &&
				action.ControllerTypeInfo.AsType() == typeof(Api.Controllers.AmbientWeatherMetricsController))
			{
				var query = context.HttpContext.Request.Query;
				context.HttpContext.RequestServices.GetRequiredService<WeatherPipeline>().ReportLoss(Common.Contracts.Source.Local,
					(query["mac"].Count + query["request.mac"].Count) == 1 ? query["mac"].FirstOrDefault() ?? query["request.mac"].FirstOrDefault() : null);
			}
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

	// CACHE
	builder.Services.AddSingleton<IMemoryCache, MemoryCache>();

	// RELEASE CHECKS
	builder.Services.AddHostedService<ReleaseCheckService>();

	// Authoritative state is independent of optional outputs.
	WeatherOptions weather;
	try
	{
		weather = builder.Services.AddWeather(builder.Configuration, config.AmbientWeatherSettings.PollingFrequencySeconds,
			config.Observability.Metrics.Enabled);
	}
	catch (Exception error) when (error is ArgumentException or InvalidOperationException)
	{
		throw new ConfigurationProblem("Check Weather station bindings, StationLimit (1-64), MetricIdentityLimit (1-256) and positive age limits.");
	}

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

	FlurlConfiguration.Configure(config.Observability);
	Tracing.EnableApiTracing(builder.Services, config.Observability.Traces);

	///////////////////////////////////////////////////////////
	/// APP
	///////////////////////////////////////////////////////////

	var alpaca = Api.Alpaca.AlpacaServer.Register(builder.Services, config, weather, builder.Configuration, cloudRegistered);
	if (commission)
	{
		alpaca.Commission(builder.Configuration["PreviousGuardSeconds"]);
		return;
	}
	var influx = Api.Influx.InfluxWriter.Register(builder.Services, config, weather);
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

	var metricsReady = false;
	if (config.Observability.Metrics.Enabled)
	{
		try
		{
			Common.Observe.Metrics.CreateAppInfo();
			Common.Observe.Metrics.EnableCollector(config.Observability.Metrics);
			app.MapMetrics();
			app.UseHttpMetrics();
			metricsReady = true;
			Log.Information("Metrics Enabled");
		}
		catch (Exception)
		{
			Console.Error.WriteLine("ALS warning. Prometheus initialization failed. Check Observability:Metrics. Local ingestion remains enabled.");
		}
	}

	app.UseAuthorization();
	app.MapControllers();
	alpaca.Map(app);

	if (config.Integrations.RestApi.Enabled)
	{
		if (WeatherApi.ConflictsWithUpload(config.Api.IngestionPath))
			Console.Error.WriteLine("ALS warning. REST API inactive. Choose an Api:IngestionPath outside the REST routes.");
		else
			app.MapWeatherApi(() => WeatherApi.Status(config, cloudRegistered, metricsReady, alpaca.State, alpaca.MonitorState, alpaca.ReadSafety(), influx?.State ?? "invalidConfiguration"));
	}

	await app.RunAsync();
}
public partial class Program { }
