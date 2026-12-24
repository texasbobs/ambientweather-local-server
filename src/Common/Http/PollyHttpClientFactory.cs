using Polly.Wrap;

namespace Common.Http;
public class PollyHttpClientFactory
{
	private readonly AsyncPolicyWrap<HttpResponseMessage> _policies;

	public PollyHttpClientFactory(AsyncPolicyWrap<HttpResponseMessage> policies)
	{
		_policies = policies;
	}

	public HttpMessageHandler CreateMessageHandler()
	{
		return new PolicyHandler(_policies)
		{
			InnerHandler = new HttpClientHandler()
		};
	}
}

public class PolicyHandler : DelegatingHandler
{
	private readonly AsyncPolicyWrap<HttpResponseMessage> _policy;

	public PolicyHandler(AsyncPolicyWrap<HttpResponseMessage> policy)
	{
		_policy = policy;
	}

	protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
	{
		return _policy.ExecuteAsync(ct => base.SendAsync(request, ct), cancellationToken);
	}
}
