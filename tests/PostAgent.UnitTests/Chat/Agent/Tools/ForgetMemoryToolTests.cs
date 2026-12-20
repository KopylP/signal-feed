using PostAgent.TestKit;
using PostAgent.TestKit.Chat;
using PostAgent.UnitTests.Mocks;

namespace PostAgent.UnitTests.Chat.Agent.Tools;

public sealed class ForgetMemoryToolTests
{
    private static readonly long OtherChat = TestChats.Other();

    private readonly ChatToolServices _services = new();

    [Fact]
    public async Task ForgetMemory_WhenNoteExists_RemovesItAndRecordsLineForReader()
    {
        // Arrange
        _services.Memory.SetupNotes(TestChats.Owner, "2026-11-24-work.md");
        var (turn, tools) = _services.Turn();

        // Act
        var answer = await new ToolShim(tools).ForgetMemory("2026-11-24-work.md", TestContext.Current.CancellationToken);

        // Assert
        Assert.StartsWith("Removed 2026-11-24-work.md", answer);
        Assert.Equal(["🧠 Забув: «2026-11-24-work.md»"], turn.MemoryNotices);
    }

    [Fact]
    public async Task ForgetMemory_WhenNoteBelongsToAnotherChat_RemovesNothing()
    {
        // Arrange
        _services.Memory.SetupNotes(TestChats.Owner);
        _services.Memory.SetupNotes(OtherChat, "2026-11-24-work.md");
        var (turn, tools) = _services.Turn();

        // Act
        var answer = await new ToolShim(tools).ForgetMemory("2026-11-24-work.md", TestContext.Current.CancellationToken);

        // Assert
        Assert.StartsWith("There is no such note", answer);
        Assert.Empty(turn.MemoryNotices);
        _services.Memory.VerifyNothingWritten();
    }
}
