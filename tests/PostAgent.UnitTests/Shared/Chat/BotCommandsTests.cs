using System.Text.RegularExpressions;
using PostAgent.Shared.Chat;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.Shared.Chat;

public sealed partial class BotCommandsTests
{
    [GeneratedRegex("\"(/[a-z]+)\"")]
    private static partial Regex CommandLiteral();

    private static HashSet<string> Listed() => BotCommands.All.Select(c => c.Usage.Split(' ')[0]).ToHashSet();

    [Fact]
    public void All_ForEveryCommand_StartsWithSlashIsUniqueAndDescribed()
    {
        // Act
        var names = BotCommands.All.Select(c => c.Usage.Split(' ')[0]).ToList();

        // Assert
        Assert.All(names, n => Assert.StartsWith("/", n));
        Assert.Equal(names.Count, names.Distinct().Count());
        Assert.All(BotCommands.All, c => Assert.False(string.IsNullOrWhiteSpace(c.Purpose)));
    }

    // The code is the source of the truth: every command literal in the source ("/word" as a whole string, as the handlers compare them)
    // must be in the list the agent gives, so a new handler with a new command cannot be forgotten.
    [Fact]
    public void All_ComparedWithSources_ListsExactlyTheCommandsTheCodeReads()
    {
        // Arrange
        var listed = Listed();

        // Act
        var read = RepositoryPaths.SourceFiles()
            .SelectMany(p => CommandLiteral().Matches(File.ReadAllText(p)).Select(m => m.Groups[1].Value))
            .ToHashSet();

        // Assert
        Assert.Empty(read.Where(c => !listed.Contains(c)).Order());
        Assert.Empty(listed.Where(c => !read.Contains(c)).Order());
    }
}
