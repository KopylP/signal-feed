using PostAgent.Chat.Memory;
using PostAgent.TestKit;
using PostAgent.TestKit.Chat;
using PostAgent.UnitTests.Mocks;

namespace PostAgent.UnitTests.Chat.Agent.Tools;

public sealed class SaveMemoryToolTests
{
    private readonly ChatToolServices _services = new();

    public SaveMemoryToolTests() => _services.Memory.SetupNotes(TestChats.Owner);

    [Fact]
    public async Task SaveMemory_WhenNoteIsValid_WritesAtOnceAndRecordsLineForReader()
    {
        // Arrange
        var title = Any.String("Робота");
        var (turn, tools) = _services.Turn();

        // Act
        var answer = await new ToolShim(tools).SaveMemory(null, title, ["work"], [Any.String("факт")], TestContext.Current.CancellationToken);

        // Assert
        Assert.StartsWith("Saved as 2026-11-24-work.md", answer);
        Assert.Equal([$"🧠 Запам'ятав: «{title}»"], turn.MemoryNotices);
        Assert.Empty(turn.Plan.Changes);
        Assert.Equal("2026-11-24-work.md", Assert.Single(_services.Memory.Created()).FileName);
    }

    [Fact]
    public async Task SaveMemory_WhenNoteIsRefused_TellsModelWhyAndRecordsNothing()
    {
        // Arrange
        var (turn, tools) = _services.Turn();

        // Act
        var answer = await new ToolShim(tools).SaveMemory(null, "", ["work"], [Any.String("факт")], TestContext.Current.CancellationToken);

        // Assert
        Assert.StartsWith("Not saved", answer);
        Assert.Empty(turn.MemoryNotices);
        _services.Memory.VerifyNothingWritten();
    }
}
