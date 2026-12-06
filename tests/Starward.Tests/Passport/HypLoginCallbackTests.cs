using Starward.Linux.Passport;
using Xunit;

namespace Starward.Tests.Passport;

public class HypLoginCallbackTests
{
    [Fact]
    public void The_custom_scheme_result_is_a_callback()
    {
        var parsed = HypLoginCallbackParser.Parse("starward-hyp-login://callback?login_ticket=abc123&token_id=tok&token_type=4");

        Assert.NotNull(parsed);
        Assert.Equal("abc123", parsed.LoginTicket);
        Assert.Equal("tok", parsed.TokenId);
        Assert.Equal("4", parsed.TokenType);
        Assert.True(parsed.HasToken);
    }


    [Fact]
    public void The_https_result_is_a_callback()
    {
        var parsed = HypLoginCallbackParser.Parse("https://hyp-api.mihoyo.com/hyp/hyp-connect:callback?login_ticket=xyz");

        Assert.NotNull(parsed);
        Assert.Equal("xyz", parsed.LoginTicket);
        Assert.False(parsed.HasToken);
    }


    [Fact]
    public void The_login_page_itself_is_not_a_callback()
    {
        // The page's own address mentions the callback in a query parameter; that must not count.
        const string page = "http://127.0.0.1:41205/login?schema=starward-hyp-login&redirect=https%3A%2F%2Fhyp-api.mihoyo.com%2Fhyp%2Fhyp-connect%3Acallback";

        Assert.False(HypLoginCallbackParser.IsCallback(page));
        Assert.Null(HypLoginCallbackParser.Parse(page));
    }


    [Fact]
    public void A_callback_without_a_ticket_is_not_a_result()
    {
        Assert.True(HypLoginCallbackParser.IsCallback("starward-hyp-login://callback?error=denied"));
        Assert.Null(HypLoginCallbackParser.Parse("starward-hyp-login://callback?error=denied"));
        Assert.Null(HypLoginCallbackParser.Parse(null));
    }


    [Fact]
    public void Percent_encoded_values_are_decoded()
    {
        var parsed = HypLoginCallbackParser.Parse("starward-hyp-login://callback?login_ticket=a%2Bb%3Dc&token_id=t%20k");

        Assert.Equal("a+b=c", parsed!.LoginTicket);
        Assert.Equal("t k", parsed.TokenId);
    }


    [Fact]
    public void A_fragment_carrying_the_pairs_still_parses()
    {
        var parsed = HypLoginCallbackParser.Parse("starward-hyp-login://callback#login_ticket=from-fragment");

        Assert.Equal("from-fragment", parsed!.LoginTicket);
    }
}
