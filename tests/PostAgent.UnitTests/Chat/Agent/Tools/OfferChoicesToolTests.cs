using PostAgent.Chat.Agent.Tools;
using PostAgent.TestKit.Chat;

namespace PostAgent.UnitTests.Chat.Agent.Tools;

public sealed class OfferChoicesToolTests
{
    private readonly ChatToolServices _services = new();

    [Fact]
    public async Task OfferChoices_WhenOptionsAreUsable_KeepsThemForAnswerAndStoresNothing()
    {
        // Arrange
        var (turn, tools) = _services.Turn();

        // Act
        var answer = await new ToolShim(tools).OfferChoices(["@one", "@two"], TestContext.Current.CancellationToken);

        // Assert
        Assert.StartsWith("Shown 2 buttons", answer);
        Assert.Equal(["@one", "@two"], turn.Choices);
        Assert.Empty(turn.Plan.Changes);
        Assert.Empty(_services.Overrides.Invocations);
    }

    [Fact]
    public async Task OfferChoices_WhenCalledAgain_ReplacesEarlierOptions()
    {
        // Arrange
        var (turn, tools) = _services.Turn();
        var shim = new ToolShim(tools);
        await shim.OfferChoices(["@one"], TestContext.Current.CancellationToken);

        // Act
        await shim.OfferChoices(["@two"], TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(["@two"], turn.Choices);
    }

    [Fact]
    public async Task OfferChoices_WhenNoOptionIsUsable_ShowsNoButtons()
    {
        // Arrange
        var (turn, tools) = _services.Turn();

        // Act
        var answer = await new ToolShim(tools).OfferChoices(["  ", "/digest"], TestContext.Current.CancellationToken);

        // Assert
        Assert.StartsWith("No buttons shown", answer);
        Assert.Null(turn.Choices);
    }

    [Fact]
    public void Clean_WhenOptionsAreMessy_TrimsDeduplicatesAndLeavesLongOneOut()
    {
        // Act
        var clean = OfferChoicesTool.Clean([" @one ", "two\n words", "@ONE", null, "", "/start", new string('a', OfferChoicesTool.MaxOptionChars + 1)]);

        // Assert
        Assert.Equal(["@one", "two words"], clean);
    }

    [Fact]
    public void Clean_WhenTooManyOptions_CapsThem()
    {
        // Act
        var clean = OfferChoicesTool.Clean(Enumerable.Range(1, OfferChoicesTool.MaxOptions + 5).Select(i => "o" + i));

        // Assert
        Assert.Equal(OfferChoicesTool.MaxOptions, clean.Count);
    }
}
