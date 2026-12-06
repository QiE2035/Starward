using System;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Starward.Linux.Update;
using Xunit;

namespace Starward.Linux.Tests.Update;

public class UpdateCheckerTests
{
    private const string AurJson = """
        {"resultcount":1,"results":[{"Name":"starward-bin","PackageBase":"starward-bin","Version":"1.2.3-1","URL":"https://aur.archlinux.org/packages/starward-bin","Description":"Genshin launcher"}]}
        """;

    private static AurPackageClient ClientReturning(string json, HttpStatusCode status = HttpStatusCode.OK)
        => new(new HttpClient(new StubHandler(json, status)));

    [Theory]
    [InlineData("1.2.3", "1.2.3", false)]
    [InlineData("1.2.2", "1.2.3", true)]
    [InlineData("1.2.4", "1.2.3", false)]
    public async Task Compares_versions(string current, string available, bool expected)
    {
        var status = await new UpdateChecker(ClientReturning(AurJson)).CheckAsync(current);
        Assert.Equal(expected, status.HasUpdate);
        Assert.Equal("aur", status.Source);
        Assert.Equal(available, UpdateChecker.ParseVersion(status.AvailableVersion!)!.ToString());
    }

    [Theory]
    [InlineData("1.2.3-4", "1.2.3")]
    [InlineData("v1.2.3", "1.2.3")]
    [InlineData("2:1.2.3-1", "1.2.3")]
    [InlineData("1.2.3-beta.1-1", "1.2.3-beta.1")]
    public void Strips_packaging_suffixes(string raw, string expected)
        => Assert.Equal(expected, UpdateChecker.ParseVersion(raw)!.ToString());

    [Fact]
    public void Unparsable_version_becomes_null() => Assert.Null(UpdateChecker.ParseVersion("not-a-version"));

    [Fact]
    public async Task Unknown_package_falls_through_to_next_name()
    {
        var handler = new StubHandler("""{"resultcount":0}""");
        var checker = new UpdateChecker(new AurPackageClient(new HttpClient(handler)), ["starward-nope"]);
        var status = await checker.CheckAsync("1.0.0");
        Assert.Equal("aur", status.Source);
        Assert.Contains("AUR 上还没有", status.Message);
    }

    [Fact]
    public async Task Network_failure_is_reported_not_thrown()
    {
        var checker = new UpdateChecker(ClientReturning("", HttpStatusCode.InternalServerError));
        var status = await checker.CheckAsync("1.0.0");
        Assert.Equal("unknown", status.Source);
        Assert.False(status.HasUpdate);
    }

    [Fact]
    public async Task Client_parses_package_fields()
    {
        var info = await ClientReturning(AurJson).GetAsync("starward-bin");
        Assert.NotNull(info);
        Assert.Equal("starward-bin", info!.Name);
        Assert.Equal("1.2.3-1", info.Version);
        Assert.StartsWith("https://aur.archlinux.org/packages/", info.Url);
    }

    [Fact]
    public async Task Client_returns_null_when_absent()
        => Assert.Null(await ClientReturning("""{"resultcount":0,"results":[]}""").GetAsync("nope"));

    private sealed class StubHandler(string body, HttpStatusCode status = HttpStatusCode.OK) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var response = new HttpResponseMessage(status)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json"),
            };
            return Task.FromResult(response);
        }
    }
}
