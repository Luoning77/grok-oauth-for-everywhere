using System.Net;
using System.Text;
using CommunityMods.LuoningGrokOauth.Auth;
using Xunit;

namespace Luoning.GrokOAuth.Tests;

public class DiagnosticsTests
{
    [Theory]
    [InlineData("invalid_grant")]
    [InlineData("id_token_aud_mismatch")]
    [InlineData("http_401")]
    [InlineData("error.with-parts_1")]
    public void IdentifierKeepsShortSafeCodes(string value)
    {
        Assert.Equal(value, GrokDiagnostics.Identifier(value));
    }

    [Fact]
    public void IdentifierDropsUnsafeCodes()
    {
        Assert.Null(GrokDiagnostics.Identifier(null));
        Assert.Null(GrokDiagnostics.Identifier(""));
        Assert.Null(GrokDiagnostics.Identifier("has space"));
        Assert.Null(GrokDiagnostics.Identifier("bad/code"));
        Assert.Null(GrokDiagnostics.Identifier("中文"));
        Assert.Null(GrokDiagnostics.Identifier(new string('a', 129)));
        Assert.Equal(new string('a', 128), GrokDiagnostics.Identifier(new string('a', 128)));
        Assert.Null(GrokDiagnostics.Identifier("eyJhbGciOiJFUzI1NiJ9"));
    }

    [Fact]
    public void MessageCollapsesControlsAndCapsLength()
    {
        Assert.Null(GrokDiagnostics.Message(null));
        Assert.Null(GrokDiagnostics.Message(" \r\n\t "));
        Assert.Equal("quota exceeded", GrokDiagnostics.Message("  quota\r\n\texceeded  "));
        Assert.Equal(new string('a', 256), GrokDiagnostics.Message(new string('a', 400)));
    }

    [Theory]
    [InlineData("see Bearer abc")]
    [InlineData("prefix sk-live")]
    [InlineData("token eyJaaa.bbb.ccc")]
    [InlineData("key is SK-abc")]
    public void MessageDropsSecrets(string value)
    {
        Assert.Null(GrokDiagnostics.Message(value));
    }

    [Theory]
    [InlineData("task-failed while saving")]
    [InlineData("disk-full on the volume")]
    [InlineData("ask-user before retry")]
    [InlineData("mask-required for this field")]
    public void MessageKeepsWordsThatOnlyContainTheTokenPrefix(string value)
    {
        Assert.Equal(value, GrokDiagnostics.Message(value));
    }

    [Fact]
    public void ServerErrorBodyIsFilteredBeforeDisplay()
    {
        var body = """{"error":{"code":"model_not_found","message":"nope Bearer secret\nline"}}"""u8.ToArray();
        var failure = GrokErrors.Sanitize(HttpStatusCode.BadRequest, body, "req id");
        Assert.Equal("model_not_found", failure.Code);
        Assert.Null(failure.Detail);
        Assert.Null(failure.RequestId);

        var safe = """{"error":"invalid_grant","message":"the grant was rejected"}"""u8.ToArray();
        var oauth = GrokErrors.Sanitize(HttpStatusCode.BadRequest, safe, "req_1");
        Assert.Equal("invalid_grant", oauth.Code);
        Assert.Equal("the grant was rejected", oauth.Detail);
        Assert.Equal("req_1", oauth.RequestId);

        var leaked = Encoding.UTF8.GetBytes("{\"code\":\"eyJhbGciOiJFUzI1NiJ9.payload.sig\"}");
        var dropped = GrokErrors.Sanitize(HttpStatusCode.Forbidden, leaked, null);
        Assert.Equal("http_403", dropped.Code);
        Assert.Null(dropped.Detail);
    }
}
