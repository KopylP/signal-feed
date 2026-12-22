using System.Text.RegularExpressions;
using PostAgent.TestKit;

namespace PostAgent.UnitTests;

// Rules of .github/AGENTS.md that GitHub does not enforce.
public sealed class WorkflowTests
{
    // A tag can be moved to other code after we reviewed it, a commit SHA cannot; the deploy and infra jobs hold a sign-in to Azure.
    // The version comment keeps the pin readable, and Dependabot updates it together with the SHA.
    [Fact]
    public void Actions_InEveryWorkflow_ArePinnedToCommitShaWithVersionComment()
    {
        // Arrange
        var uses = new Regex(@"^\s*(-\s+)?uses:\s*(?<action>.+?)\s*$");
        var pinned = new Regex(@"^(\./\S+|[\w.-]+/[\w./-]+@[0-9a-f]{40} # v\d+(\.\d+)*)$");
        var references = Directory.EnumerateFiles(Path.Combine(RepositoryPaths.Root, ".github", "workflows"), "*.yml")
            .SelectMany(file => File.ReadLines(file).Select(line => (File: Path.GetFileName(file), Match: uses.Match(line))))
            .Where(entry => entry.Match.Success)
            .Select(entry => (entry.File, Action: entry.Match.Groups["action"].Value))
            .ToList();

        // Act
        var violations = references.Where(r => !pinned.IsMatch(r.Action)).Select(r => $"{r.File}: {r.Action}").ToList();

        // Assert
        Assert.NotEmpty(references);
        Assert.True(violations.Count == 0, "Pin these actions as owner/name@<40-character commit SHA> # vX.Y.Z:\n" + string.Join('\n', violations));
    }
}
