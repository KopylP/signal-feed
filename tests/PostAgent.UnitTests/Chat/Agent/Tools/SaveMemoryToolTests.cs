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
        var (turn, tools) = _services.Turn();

        // Act
        var answer = await new ToolShim(tools).SaveMemory(null, "Робота", ["work"], ["Веде маркетплейс"], TestContext.Current.CancellationToken);

        // Assert
        Assert.StartsWith("Saved as 2026-11-24-work.md", answer);
        Assert.Equal(["🧠 Запам'ятав: «Робота»"], turn.MemoryNotices);
        Assert.Empty(turn.Plan.Changes);
        Assert.Equal("2026-11-24-work.md", Assert.Single(_services.Memory.Created()).FileName);
    }

    [Fact]
    public async Task SaveMemory_WhenNoteIsRefused_TellsModelWhyAndRecordsNothing()
    {
        // Arrange
        var (turn, tools) = _services.Turn();

        // Act
        var answer = await new ToolShim(tools).SaveMemory(null, "", ["work"], ["x"], TestContext.Current.CancellationToken);

        // Assert
        Assert.StartsWith("Not saved", answer);
        Assert.Empty(turn.MemoryNotices);
        _services.Memory.VerifyNothingWritten();
    }
}
