using System.Diagnostics;
using System.Text.RegularExpressions;
using PostAgent.Login;

namespace PostAgent.UnitTests.Login;

// The Mini App page is C# that writes HTML and JavaScript; its script is checked under Node.js (on every GitHub runner).
public sealed partial class LoginPageTests
{
    private const string Nonce = "bm9uY2UtZm9yLXRlc3Rz";

    private static string Script() => InlineScript().Match(LoginPage.Html(Nonce)).Groups[1].Value;

    [Fact]
    public void Html_Always_RunsOnlyScriptsWithNonceOfPolicy()
    {
        // Act
        var html = LoginPage.Html(Nonce);

        // Assert
        Assert.Equal(2, Regex.Matches(html, "<script ").Count);
        Assert.Equal(2, Regex.Matches(html, $"<script nonce=\"{Nonce}\"").Count);
        Assert.Contains($"'nonce-{Nonce}'", LoginPage.ContentSecurityPolicy(Nonce), StringComparison.Ordinal);
    }

    [Fact]
    public void Html_Always_SendsProofInsteadOfPassword()
    {
        // Act
        var script = Script();

        // Assert
        Assert.Contains("srpProof(challenge, password.value)", script, StringComparison.Ordinal);
        Assert.DoesNotMatch(@"password\s*:", script);
    }

    [Fact]
    public async Task Html_Always_HasInlineScriptThatParses()
    {
        // Arrange
        var file = Path.Combine(Path.GetTempPath(), $"login-page-{Guid.NewGuid():N}.js");
        await File.WriteAllTextAsync(file, Script(), TestContext.Current.CancellationToken);
        try
        {
            var start = new ProcessStartInfo("node") { RedirectStandardError = true };
            start.ArgumentList.Add("--check");
            start.ArgumentList.Add(file);

            // Act
            using var node = Process.Start(start) ?? throw new InvalidOperationException("Node.js is needed to test the Mini App script.");
            var error = await node.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
            await node.WaitForExitAsync(TestContext.Current.CancellationToken);

            // Assert
            Assert.True(node.ExitCode == 0, error);
        }
        finally
        {
            File.Delete(file);
        }
    }

    [GeneratedRegex("<script nonce=\"[^\"]+\">(.*?)</script>", RegexOptions.Singleline)]
    private static partial Regex InlineScript();
}
