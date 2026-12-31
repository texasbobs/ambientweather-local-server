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

namespace Api;

/// <summary>Builds the ALS web host. Test overrides are internal and never configuration driven.</summary>
internal static class ApplicationHost
{
	internal static async Task<WebApplication?> BuildAsync(string[] args,
		Action<IServiceCollection>? testServiceOverrides = null,
		Func<HttpMessageHandler>? testInfluxTransport = null,
		Func<TimeSpan, CancellationToken, Task>? testCloudDelay = null)
	{
		Statics.AppType = Constants.ApiName;
		Statics.MetricPrefix = Constants.ApiName;
		Statics.TracingService = Constants.ApiName;
		var commission = args.Contains("--commission-safety", StringComparer.Ordinal);
		if (commission) args = args.Where(a => a != "--commission-safety").ToArray();
		var builder = WebApplication.CreateBuilder(new WebApplicationOptions
		{
			Args = args,
			ApplicationName = typeof(ApplicationHost).Assembly.GetName().Name,
			ContentRootPath = Environment.CurrentDirectory
		});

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
				provider.GetRequiredService<WeatherPipeline>(), testCloudDelay ?? Task.Delay));
		}
		else if (config.AmbientWeatherSettings.EnrichFromAmbientWeatherNetwork)
		{
			Console.Error.WriteLine("ALS warning. AmbientWeather polling is inactive. Supply ApplicationKey, UserApiKey and positive PollingFrequencySeconds.");
		}

		builder.Services.AddControllers(options =>
			options.Conventions.Add(new IngestionRoute(config.Api.IngestionPath)))
			.ConfigureApiBehaviorOptions(options =>
			{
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
				options.ClientErrorMapping[StatusCodes.Status400BadRequest].Link =
					"https://tools.ietf.org/html/rfc7231#section-6.5.1";
			});
		builder.Services.AddEndpointsApiExplorer();
		builder.Services.AddSwaggerGen(c =>
		{
			c.SwaggerDoc("v1", new Microsoft.OpenApi.OpenApiInfo { Title = Constants.ApiName, Version = "v1" });
			var executingAssembly = Assembly.GetExecutingAssembly();
			var docPaths = executingAssembly.GetReferencedAssemblies().Union([executingAssembly.GetName()])
				.Select(a => Path.Combine(AppContext.BaseDirectory, $"{a.Name}.xml"))
				.Where(File.Exists).ToArray();
			foreach (var docPath in docPaths) c.IncludeXmlComments(docPath);
		});

		builder.Services.AddSingleton<IMemoryCache, MemoryCache>();
		builder.Services.AddSingleton<ReleaseCheckService>();
		builder.Services.AddHostedService(provider => provider.GetRequiredService<ReleaseCheckService>());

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

		builder.Services.AddSingleton<IIoWrapper, IoWrapper>();
		builder.Services.AddSingleton<ISettingsService, FileBasedSettingsService>();
		Log.Logger = new LoggerConfiguration()
			.ReadFrom.Configuration(builder.Configuration, new Serilog.Settings.Configuration.ConfigurationReaderOptions { SectionName = "Observability:Serilog" })
			.Filter.ByIncludingOnly(Logging.IsSafeEvent).CreateLogger();
		Prometheus.Metrics.SuppressDefaultMetrics(new SuppressDefaultMetricOptions
		{
			SuppressDebugMetrics = true, SuppressMeters = true, SuppressEventCounters = true
		});
		Logging.LogSystemInformation();
		FlurlConfiguration.Configure(config.Observability);
		Tracing.EnableApiTracing(builder.Services, config.Observability.Traces);

		var alpaca = Api.Alpaca.AlpacaServer.Register(builder.Services, config, weather, builder.Configuration, cloudRegistered);
		if (commission)
		{
			alpaca.Commission(builder.Configuration["PreviousGuardSeconds"]);
			return null;
		}
		var influx = Api.Influx.InfluxWriter.Register(builder.Services, config, weather, testInfluxTransport);
		// This hook is internal and called only by the in-process test assembly. Production startup
		// has no configuration key or command-line path that can activate service replacements.
		testServiceOverrides?.Invoke(builder.Services);
		var app = builder.Build();
		app.Lifetime.ApplicationStarted.Register(() => Log.Information("ALS started"));
		app.Lifetime.ApplicationStopping.Register(() => Log.Information("ALS stopping"));
		Tracing.Source = new(Statics.TracingService);
		app.UseExceptionHandler(error => error.Run(context =>
		{
			context.Response.StatusCode = StatusCodes.Status500InternalServerError;
			Log.Error("HTTP request failed");
			return Task.CompletedTask;
		}));
		if (config.Documentation.OpenApiEnabled) app.UseSwagger();
		if (config.Documentation.SwaggerUIEnabled) app.UseSwaggerUI();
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
				app.MapWeatherApi(() => WeatherApi.Status(config, cloudRegistered, metricsReady, alpaca.State,
					alpaca.MonitorState, alpaca.ReadSafety(), influx?.State ?? "invalidConfiguration"));
		}
		return app;
	}
}
