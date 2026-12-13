using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Starward.Linux.Update;
using Xunit;

namespace Starward.Tests.Update;

/// <summary>
/// Defect regression: the update channel used to query the GitHub release feed and then download a Windows
/// installer. Distribution is the AUR package now (requirements R4.10), so the only host the check may talk
/// to is the AUR, and a newer release must be phrased as "update with pacman" rather than "download".
/// </summary>
public class AurUpdateChannelTests
{
    private const string PackageJson = """
        {"resultcount":1,"results":[{"Name":"starward-bin","PackageBase":"starward-bin","Version":"0.12.0-1","URL":"https://aur.archlinux.org/packages/starward-bin","Description":"Starward"}]}
        """;


    /// <summary>Records every request URI and answers with whatever the case wants.</summary>
    private sealed class RecordingHandler : HttpMessageHandler
    {
        private readonly Func<Uri, HttpResponseMessage> _respond;

        public RecordingHandler(string json) : this(_ => Json(json)) { }

        public RecordingHandler(Func<Uri, HttpResponseMessage> respond) => _respond = respond;

        public List<Uri> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request.RequestUri!);
            return Task.FromResult(_respond(request.RequestUri!));
        }

        private static HttpResponseMessage Json(string json) => new(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };
    }


    private static UpdateChecker Checker(RecordingHandler handler, params string[] packages)
        => new(new AurPackageClient(new HttpClient(handler)), packages);


    [Fact]
    public async Task A_newer_aur_package_is_reported_with_a_pacman_hint()
    {
        var status = await Checker(new RecordingHandler(PackageJson), "starward-bin").CheckAsync("0.11.0");

        Assert.True(status.HasUpdate);
        Assert.Equal("aur", status.Source);
        Assert.Equal("0.12.0-1", status.AvailableVersion);
        Assert.Contains("pacman", status.Message, StringComparison.Ordinal);
        Assert.Contains("aur.archlinux.org", status.PackageUrl, StringComparison.Ordinal);
    }


    [Fact]
    public async Task The_check_only_ever_talks_to_the_aur()
    {
        var handler = new RecordingHandler(PackageJson);

        await Checker(handler, "starward-bin").CheckAsync("0.11.0");

        Assert.NotEmpty(handler.Requests);
        Assert.All(handler.Requests, uri => Assert.Equal("aur.archlinux.org", uri.Host));
        // 旧通道的目标域名一个都不能出现
        Assert.DoesNotContain(handler.Requests, uri => uri.Host.Contains("github", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(handler.Requests, uri => uri.AbsoluteUri.Contains("arg[]=starward-bin", StringComparison.Ordinal));
    }


    [Fact]
    public async Task A_package_missing_from_the_aur_falls_through_to_the_next_candidate()
    {
        var handler = new RecordingHandler(uri => uri.AbsoluteUri.Contains("starward-bin")
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("""{"resultcount":0,"results":[]}""") }
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(PackageJson) });

        var status = await Checker(handler, "starward-bin", "starward").CheckAsync("0.11.0");

        Assert.True(status.HasUpdate);
        Assert.Equal(2, handler.Requests.Count);
    }


    [Fact]
    public async Task An_up_to_date_install_is_not_flagged()
    {
        var status = await Checker(new RecordingHandler(PackageJson), "starward-bin").CheckAsync("0.12.0");

        Assert.False(status.HasUpdate);
        Assert.Contains("已是最新", status.Message, StringComparison.Ordinal);
    }
}
