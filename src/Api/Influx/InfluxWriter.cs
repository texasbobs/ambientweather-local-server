using Common;
using Core.Weather;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Channels;

namespace Api.Influx;

internal sealed class InfluxWriter : BackgroundService
{
	internal const int Capacity = 256, BatchSize = 32, ByteLimit = 128 * 1024;
	private readonly Channel<CommittedChangeSet> _queue;
	private readonly WeatherPolicy _policy;
	private readonly TimeProvider _clock;
	private readonly Uri _url;
	private readonly string _path;
	private readonly Func<HttpMessageHandler> _transport;
	private volatile string _state = "registered";
	internal string State => _state;
	internal int Depth => _queue.Reader.Count;
	internal long Dropped, Skipped, Attempts, Accepted, Retries, Failed, Uncertain, LastSuccess;
	private DateTimeOffset _nextWarning;

	internal static InfluxWriter? Register(IServiceCollection services, AppConfiguration config, WeatherOptions options,
		Func<HttpMessageHandler>? transportOverride = null)
	{
		var settings = config.Integrations.InfluxDB;
		if (!settings.Enabled) return null;
		try
		{
			var writer = new InfluxWriter(settings, new(options, config.AmbientWeatherSettings.PollingFrequencySeconds),
				TimeProvider.System, transportOverride ?? (() => CreateTransport()));
			if (config.Observability.Metrics.Enabled)
			{
				try { writer.RegisterMetrics(); }
				catch (Exception) { Warn("ALS warning. InfluxDB counters unavailable."); }
			}
			services.AddSingleton<Action<CommittedChangeSet>>(writer.Offer);
			services.AddHostedService(_ => writer);
			return writer;
		}
		catch (Exception)
		{
			Warn("ALS warning. InfluxDB is inactive. Check settings and station bindings.");
			return null;
		}
	}

	internal static SocketsHttpHandler CreateTransport()
	{
		var handler = new SocketsHttpHandler
		{
			UseProxy = false, UseCookies = false, AllowAutoRedirect = false,
			MaxConnectionsPerServer = 1, PooledConnectionLifetime = TimeSpan.FromMinutes(5),
			ConnectTimeout = TimeSpan.FromSeconds(5), ActivityHeadersPropagator = null,
			MaxResponseHeadersLength = 16, MaxResponseDrainSize = 0
		};
		return handler;
	}

	internal InfluxWriter(InfluxSettings settings, WeatherPolicy policy, TimeProvider clock, Func<HttpMessageHandler> transport)
	{
		if (policy.Reserved.IsEmpty || !Uri.TryCreate(settings.Endpoint, UriKind.Absolute, out var origin) ||
			!(origin.Scheme == "https" || origin.Scheme == "http" && settings.AllowInsecureHttp) ||
			origin.UserInfo.Length != 0 || origin.AbsolutePath != "/" || origin.Query.Length != 0 ||
			origin.Fragment.Length != 0 || settings.Endpoint.Contains('@') ||
			!origin.IsWellFormedOriginalString() || settings.Endpoint[(origin.Scheme.Length + 3)..].TrimEnd('/').Contains('/') ||
			string.IsNullOrWhiteSpace(settings.Org) || settings.Org.Length > 256 ||
			string.IsNullOrWhiteSpace(settings.Bucket) || settings.Bucket.Length > 256 ||
			string.IsNullOrWhiteSpace(settings.TokenFile) || !Path.IsPathFullyQualified(settings.TokenFile) ||
			OperatingSystem.IsWindows() && settings.TokenFile.StartsWith(@"\\"))
			throw new ArgumentException("Invalid InfluxDB configuration.");
		_url = new(origin, $"/api/v2/write?org={Uri.EscapeDataString(settings.Org)}&bucket={Uri.EscapeDataString(settings.Bucket)}&precision=ms");
		_path = settings.TokenFile;
		_policy = policy;
		_clock = clock;
		_transport = transport;
		_queue = Channel.CreateBounded<CommittedChangeSet>(new BoundedChannelOptions(Capacity)
		{
			SingleReader = true, FullMode = BoundedChannelFullMode.DropOldest, AllowSynchronousContinuations = false
		}, _ => Interlocked.Increment(ref Dropped));
	}

	internal void Offer(CommittedChangeSet commit)
	{
		if (_state != "invalidConfiguration" && !_queue.Writer.TryWrite(commit)) Interlocked.Increment(ref Dropped);
	}

	private AuthenticationHeaderValue Credential()
	{
		var file = new FileInfo(_path);
		if (file.LinkTarget != null || file.Length is < 1 or > 4096) throw new InvalidDataException();
		using var stream = file.OpenRead();
		if (!OperatingSystem.IsWindows() && File.GetUnixFileMode(stream.SafeFileHandle) is not
			(UnixFileMode.UserRead or (UnixFileMode.UserRead | UnixFileMode.UserWrite)))
			throw new InvalidDataException();
		Span<byte> bytes = stackalloc byte[4097];
		var length = stream.ReadAtLeast(bytes, bytes.Length, false);
		if (length > 4096) throw new InvalidDataException();
		var token = Encoding.UTF8.GetString(bytes[..length]).TrimEnd('\r', '\n');
		if (token.Length == 0 || token.Any(c => c < '!' || c > '~')) throw new InvalidDataException();
		return new("Token", token);
	}

	protected override async Task ExecuteAsync(CancellationToken stop)
	{
		try
		{
			using var client = new HttpClient(_transport()) { Timeout = Timeout.InfiniteTimeSpan };
			client.DefaultRequestHeaders.Authorization = Credential();
			while (!stop.IsCancellationRequested)
			{
				try
				{
					await Drain(client, stop);
				}
				catch (OperationCanceledException) when (stop.IsCancellationRequested) { break; }
				catch (Exception)
				{
					Failure();
					await Task.Delay(TimeSpan.FromSeconds(30), _clock, stop);
				}
			}
		}
		catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
		catch (Exception)
		{
			_state = "invalidConfiguration";
			Warn("ALS warning. InfluxDB is inactive. Check the restricted token file.");
		}
		finally
		{
			_queue.Writer.TryComplete();
			while (_queue.Reader.TryRead(out _)) Interlocked.Increment(ref Dropped);
		}
	}

	private async Task Drain(HttpClient client, CancellationToken stop)
	{
		var batch = new List<string>(BatchSize);
		var size = 0;
		using var window = new CancellationTokenSource(Timeout.InfiniteTimeSpan, _clock);
		using var read = CancellationTokenSource.CreateLinkedTokenSource(stop, window.Token);
		try
		{
			while (batch.Count < BatchSize && !read.IsCancellationRequested)
			{
				CommittedChangeSet commit;
				try { commit = await _queue.Reader.ReadAsync(read.Token); }
				catch (OperationCanceledException) when (window.IsCancellationRequested) { break; }
				var line = LineProtocol.Encode(commit, _policy);
				if (line == null) { Skipped++; continue; }
				var bytes = Encoding.UTF8.GetByteCount(line);
				if (bytes > ByteLimit) { Interlocked.Increment(ref Dropped); continue; }
				if (size + bytes > ByteLimit)
				{
					await Send(client, batch, stop);
					size = 0;
				}
				if (batch.Count == 0) window.CancelAfter(TimeSpan.FromSeconds(5));
				batch.Add(line);
				size += bytes + 1;
			}
			if (batch.Count > 0) await Send(client, batch, stop);
		}
		finally { Interlocked.Add(ref Dropped, batch.Count); }
	}

	private async Task Send(HttpClient client, List<string> batch, CancellationToken stop)
	{
		var payload = Encoding.UTF8.GetBytes(string.Join('\n', batch));
		for (var attempt = 0; ; attempt++)
		{
			stop.ThrowIfCancellationRequested();
			var delay = TimeSpan.FromSeconds((1 << attempt) + Random.Shared.NextDouble() / 4);
			var transient = true;
			var pause = 30;
			try
			{
				using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(5), _clock);
				using var linked = CancellationTokenSource.CreateLinkedTokenSource(stop, deadline.Token);
				using var request = new HttpRequestMessage(HttpMethod.Post, _url) { Content = new ByteArrayContent(payload) };
				request.Content.Headers.ContentType = new("text/plain") { CharSet = "utf-8" };
				Attempts++;
				if (attempt > 0) Retries++;
				using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, linked.Token);
				var code = (int)response.StatusCode;
				if (code == 204)
				{
					Accepted++;
					LastSuccess = _clock.GetUtcNow().ToUnixTimeSeconds();
					_state = "active";
					batch.Clear();
					return;
				}
				if (code is 408 or 422 or >= 200 and < 300 or >= 500) Uncertain++;
				transient = code is 408 or 429 or >= 500 and <= 599;
				if (code is 401 or 403 or 404 or >= 300 and < 400) pause = 60;
				var hint = response.Headers.RetryAfter;
				var wait = hint?.Delta ?? (hint?.Date - _clock.GetUtcNow());
				if (wait > delay) delay = TimeSpan.FromSeconds(Math.Min(60, wait.Value.TotalSeconds));
			}
			catch (HttpRequestException e) when (e.HttpRequestError == HttpRequestError.SecureConnectionError)
			{
				transient = false;
				pause = 60;
			}
			catch (Exception e) when (e is HttpRequestException or OperationCanceledException)
			{
				Uncertain++;
				stop.ThrowIfCancellationRequested();
			}
			Failure();
			if (!transient || attempt == 2)
			{
				Interlocked.Add(ref Dropped, batch.Count);
				batch.Clear();
				await Task.Delay(TimeSpan.FromSeconds(Math.Max(pause, delay.TotalSeconds)), _clock, stop);
				return;
			}
			await Task.Delay(delay, _clock, stop);
		}
	}

	private void Failure()
	{
		Failed++;
		_state = "degraded";
		var now = _clock.GetUtcNow();
		if (now < _nextWarning) return;
		_nextWarning = now.AddMinutes(1);
		Warn("ALS warning. InfluxDB delivery failed. Weather history may contain gaps.");
	}

	private static void Warn(string message)
	{
		try { Console.Error.WriteLine(message); }
		catch (Exception) { /* A closed diagnostic stream must not terminate the host. */ }
	}

	private void RegisterMetrics()
	{
		var counter = Prometheus.Metrics.CreateCounter("als_influxdb_events_total", "InfluxDB delivery events.", "event");
		var depth = Prometheus.Metrics.CreateGauge("als_influxdb_queue_depth", "Pending weather commits.");
		var success = Prometheus.Metrics.CreateGauge("als_influxdb_last_success_seconds", "Last HTTP 204, Unix seconds.");
		Prometheus.Metrics.DefaultRegistry.AddBeforeCollectCallback(() =>
		{
			counter.WithLabels("attempt").IncTo(Attempts);
			counter.WithLabels("accepted").IncTo(Accepted);
			counter.WithLabels("retry").IncTo(Retries);
			counter.WithLabels("failed").IncTo(Failed);
			counter.WithLabels("uncertain").IncTo(Uncertain);
			counter.WithLabels("dropped").IncTo(Interlocked.Read(ref Dropped));
			counter.WithLabels("skipped").IncTo(Skipped);
			depth.Set(Depth);
			success.Set(LastSuccess);
		});
	}
}
