namespace JobAgent.Infrastructure.Ai;

/// <summary>
/// Some OpenAI-compatible gateways (e.g. agentrouter.org) reject bare HttpClient calls
/// unless the request carries the Stainless header fingerprint used by the OpenAI SDK.
/// </summary>
internal static class OpenAiGatewayClientConfigurer
{
    public static void Configure(HttpClient client, string baseUrl)
    {
        if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri)
            || !uri.Host.Contains("agentrouter.org", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        client.DefaultRequestHeaders.UserAgent.ParseAdd("QwenCode/0.2.0 (linux; x64)");
        client.DefaultRequestHeaders.TryAddWithoutValidation("x-stainless-arch", "x64");
        client.DefaultRequestHeaders.TryAddWithoutValidation("x-stainless-lang", "js");
        client.DefaultRequestHeaders.TryAddWithoutValidation("x-stainless-os", "Linux");
        client.DefaultRequestHeaders.TryAddWithoutValidation("x-stainless-package-version", "6.34.0");
        client.DefaultRequestHeaders.TryAddWithoutValidation("x-stainless-retry-count", "0");
        client.DefaultRequestHeaders.TryAddWithoutValidation("x-stainless-runtime", "node");
        client.DefaultRequestHeaders.TryAddWithoutValidation("x-stainless-runtime-version", "node/20.0.0");
    }
}
