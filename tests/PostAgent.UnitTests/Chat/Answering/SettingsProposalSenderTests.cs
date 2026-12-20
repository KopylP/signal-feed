using PostAgent.Shared.Notifications;
using PostAgent.Shared.Settings;
using PostAgent.TestKit;
using PostAgent.TestKit.Settings;
using PostAgent.UnitTests.Mocks;

namespace PostAgent.UnitTests.Chat.Answering;

public sealed class SettingsProposalSenderTests
{
    private static readonly long Chat = TestChats.Owner;

    private readonly Mock<IOverridesStore> _store = new();
    private readonly Mock<ITelegramPanel> _panel = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task SendAsync_WhenPlanRewritesPrompt_SendsChangedLinesBeforeConfirmationWithButtons()
    {
        // Arrange
        _store.SetupStored(null);
        SettingChange[] plan = [new(SettingChangeKind.RewritePrompt, "chat", "Answer in one line.")];

        // Act
        await SettingsProposalSenderFactory.Create(_store.Object, _panel.Object).SendAsync(Chat, 7, plan, Ct);

        // Assert
        var sent = _panel.Sent();
        Assert.True(sent.Count >= 2);
        Assert.All(sent.SkipLast(1), m => Assert.Empty(m.Keyboard.Rows));
        Assert.Contains(sent.SkipLast(1), m => m.Html.Contains("<b>Answer in one line.</b>", StringComparison.Ordinal));
        Assert.Contains("переписати текст повністю", sent[^1].Html);
        Assert.Equal(["pa:7", "pn:7"], sent[^1].Keyboard.ButtonData());
    }

    [Fact]
    public async Task SendAsync_WhenProposalCannotBeSaved_SendsReasonWithoutButtons()
    {
        // Arrange
        _store.SetupUnreadable();
        SettingChange[] plan = [new(SettingChangeKind.Set, "DigestSize", "8")];

        // Act
        await SettingsProposalSenderFactory.Create(_store.Object, _panel.Object).SendAsync(Chat, 7, plan, Ct);

        // Assert
        var sent = Assert.Single(_panel.Sent());
        Assert.Equal((Chat, SettingsProposalMessage.NotSaved(SettingsEditor.UnreadableMessage)), (sent.ChatId, sent.Html));
        Assert.Empty(sent.Keyboard.Rows);
    }
}
