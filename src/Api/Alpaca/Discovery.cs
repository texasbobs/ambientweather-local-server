using System.Net;
using System.Net.Sockets;
using System.Net.NetworkInformation;
using System.Text.Json;

namespace Api.Alpaca;

internal sealed class Discovery(ushort port,
	Func<Socket, Memory<byte>, CancellationToken, ValueTask<SocketReceiveMessageFromResult>>? receive = null) : BackgroundService
{
	// Kestrel normalizes wildcard dual-stack HTTP bindings to [::].
	internal static bool SupportsDiscovery(BindingAddress address) =>
		address.Scheme == "http" && (!address.Host.Contains(':') || address.Host == "[::]");

	private static ValueTask<SocketReceiveMessageFromResult> Receive(Socket socket, Memory<byte> buffer, CancellationToken token) =>
		socket.ReceiveMessageFromAsync(buffer, SocketFlags.None, new IPEndPoint(IPAddress.Any, 0), token);

	private readonly TaskCompletionSource<string[]> _addresses = new(TaskCreationOptions.RunContinuationsAsynchronously);
	private volatile string _state = "starting";
	internal string State => _state;
	internal void StartListening(IEnumerable<string> urls) => _addresses.TrySetResult(urls.ToArray());

	protected override async Task ExecuteAsync(CancellationToken stoppingToken)
	{
		var delay = 1;
		while (!stoppingToken.IsCancellationRequested)
		{
			try
			{
				await Listen(stoppingToken);
			}
			catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
			catch (Exception)
			{
				if (_state != "discoveryFailed")
				{
					delay = 1;
					Console.Error.WriteLine("ALS warning. Retrying Alpaca discovery. Check IPv4 binding and UDP DiscoveryPort.");
				}
				_state = "discoveryFailed";
				await Task.Delay(TimeSpan.FromSeconds(delay), stoppingToken);
				delay = Math.Min(30, delay * 2);
			}
		}
	}

	private async Task Listen(CancellationToken stoppingToken)
	{
		var urls = await _addresses.Task.WaitAsync(stoppingToken);
		var endpoint = urls.Select(BindingAddress.Parse).First(SupportsDiscovery);
		// Loopback-only HTTP must never advertise on LAN interfaces.
		var address = endpoint.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase) ? IPAddress.Loopback :
			IPAddress.TryParse(endpoint.Host, out var ip) && ip.AddressFamily == AddressFamily.InterNetwork ? ip : IPAddress.Any;
		// A wildcard UDP bind is needed for broadcast. Limit replies to the HTTP interface.
		var network = address.Equals(IPAddress.Any) || IPAddress.IsLoopback(address) ? null :
			NetworkInterface.GetAllNetworkInterfaces().Select(n => n.GetIPProperties())
				.First(n => n.UnicastAddresses.Any(a => a.Address.Equals(address))).GetIPv4Properties();
		using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
		socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
		socket.Bind(new IPEndPoint(IPAddress.IsLoopback(address) ? address : IPAddress.Any, port));
		socket.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.PacketInformation, true);
		var response = JsonSerializer.SerializeToUtf8Bytes(new { AlpacaPort = endpoint.Port });
		var buffer = new byte[65];
		_state = "active";
		while (!stoppingToken.IsCancellationRequested)
		{
			try
			{
				var packet = await (receive ?? Receive)(socket, buffer, stoppingToken);
				if (network != null && packet.PacketInformation.Interface != network.Index) continue;
				if (packet.ReceivedBytes == 16 && buffer.AsSpan(0, 16).SequenceEqual("alpacadiscovery1"u8))
					await socket.SendToAsync(response, SocketFlags.None, packet.RemoteEndPoint, stoppingToken);
			}
			catch (SocketException ex) when (ex.SocketErrorCode is SocketError.MessageSize or SocketError.ConnectionReset or SocketError.NetworkUnreachable or SocketError.HostUnreachable)
			{
				// Ignore oversized packets and unreachable clients.
			}
		}
	}
}
