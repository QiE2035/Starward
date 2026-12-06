using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace Starward.Linux.Update;

/// <summary>One package as reported by the AUR RPC endpoint.</summary>
public sealed record AurPackageInfo
{
    public string Name { get; init; } = "";

    public string PackageBase { get; init; } = "";

    /// <summary>Full AUR version, including the <c>pkgrel</c> suffix (for example <c>1.2.3-1</c>).</summary>
    public string Version { get; init; } = "";

    public string Url { get; init; } = "";

    public string? Description { get; init; }
}

/// <summary>
/// Reads package metadata from the AUR RPC (v5), the contract the AUR documents for clients.
/// </summary>
public sealed class AurPackageClient
{
    public const string DefaultEndpoint = "https://aur.archlinux.org/rpc/v5/info";

    private readonly HttpClient _http;
    private readonly string _endpoint;

    public AurPackageClient(HttpClient? http = null, string? endpoint = null)
    {
        _http = http ?? CreateHttpClient();
        _endpoint = endpoint ?? DefaultEndpoint;
    }

    /// <summary>
    /// The AUR rejects requests without a User-Agent (it answers with an HTML block page instead of
    /// JSON), so the header is part of the contract, not a nicety.
    /// </summary>
    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Starward-Linux/0.1 (+https://github.com/Scighost/Starward)");
        return client;
    }

    /// <summary>Returns null when the package does not exist (the AUR reports zero results).</summary>
    public async Task<AurPackageInfo?> GetAsync(string packageName, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packageName);

        var uri = $"{_endpoint}?arg[]={Uri.EscapeDataString(packageName)}";
        await using var stream = await _http.GetStreamAsync(uri, cancellationToken).ConfigureAwait(false);
        var response = await JsonSerializer.DeserializeAsync<AurRpcResponse>(stream, cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        var result = response?.Results is { Count: > 0 } results ? results[0] : null;
        if (result is null || string.IsNullOrEmpty(result.Name))
        {
            return null;
        }

        return new AurPackageInfo
        {
            Name = result.Name,
            PackageBase = result.PackageBase ?? result.Name,
            Version = result.Version ?? "",
            Url = result.Url ?? $"https://aur.archlinux.org/packages/{result.Name}",
            Description = result.Description,
        };
    }

    private sealed class AurRpcResponse
    {
        [JsonPropertyName("resultcount")]
        public int ResultCount { get; set; }

        [JsonPropertyName("results")]
        public List<AurPackageResult>? Results { get; set; }
    }

    private sealed class AurPackageResult
    {
        [JsonPropertyName("Name")]
        public string? Name { get; set; }

        [JsonPropertyName("PackageBase")]
        public string? PackageBase { get; set; }

        [JsonPropertyName("Version")]
        public string? Version { get; set; }

        [JsonPropertyName("URL")]
        public string? Url { get; set; }

        [JsonPropertyName("Description")]
        public string? Description { get; set; }
    }
}
