using PostAgent.Shared.Notifications;
using PostAgent.Shared.Settings;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.Shared.Settings;

public sealed class SettingsProposalMessageTests
{
    private static readonly AgentOptions App = OptionsFactory.Valid();

    private static SettingsProposal Proposal(params SettingChange[] changes) =>
        new("1", changes, TestClock.Now + SettingsProposal.Lifetime, TestChats.Owner);

    private static SettingChange Edit(string after, string before) => new(SettingChangeKind.EditPrompt, "chat", after, before);

    [Fact]
    public void Proposed_WhenPlanChangesSettings_ShowsOldAndNewValuesEscaped()
    {
        // Arrange
        var proposal = Proposal(
            new SettingChange(SettingChangeKind.Set, "DigestSize", "8"),
            new SettingChange(SettingChangeKind.Set, "AlertTimeZone", "<b>x</b>"),
            new SettingChange(SettingChangeKind.RemoveSource, "chat"));

        // Act
        var html = SettingsProposalMessage.Proposed(proposal, App);

        // Assert
        Assert.Contains($"{App.DigestSize} → <b>8</b>", html);
        Assert.Contains("&lt;b&gt;x&lt;/b&gt;", html);
        Assert.DoesNotContain("<b>x</b>", html);
        Assert.Contains("Видалити джерело <b>@chat</b>", html);
    }

    [Fact]
    public void Proposed_WhenPlanFollowsTopic_NamesTopicEscaped()
    {
        // Act
        var html = SettingsProposalMessage.Proposed(Proposal(new SettingChange(SettingChangeKind.AddWatch, "<b>x</b>")), App);

        // Assert
        Assert.Contains("Стежити за темою", html);
        Assert.DoesNotContain("<b>x</b>", html);
    }

    [Fact]
    public void Proposed_WhenPlanClearsContext_NamesActionAndSaysDigestStays()
    {
        // Act
        var html = SettingsProposalMessage.Proposed(Proposal(new SettingChange(SettingChangeKind.ClearContext, "context")), App);

        // Assert
        Assert.Contains("Очистити контекст розмови", html);
        Assert.Contains("дайджест лишається", html);
    }

    [Fact]
    public void Proposed_WhenPlanEditsPrompt_ShowsExactBeforeAndAfterEscaped()
    {
        // Act
        var html = SettingsProposalMessage.Proposed(Proposal(Edit("Answer in <b>one</b> line.", "Keep answers short")), App);

        // Assert
        Assert.Contains("Промпт «чат»", html);
        Assert.Contains("🔴 <s>Keep answers short</s>", html);
        Assert.Contains("🟢 <b>Answer in &lt;b&gt;one&lt;/b&gt; line.</b>", html);
    }

    [Fact]
    public void Proposed_WhenEditRewordsLine_MarksAddedWordsAndExplainsMarks()
    {
        // Act
        var html = SettingsProposalMessage.Proposed(Proposal(Edit("Keep answers very short", "Keep answers short")), App);

        // Assert
        Assert.Contains("✏️ Keep answers <b>very </b>short", html);
        Assert.Contains(TextDiffHtml.Legend, html);
    }

    [Fact]
    public void Proposed_WhenEditChangesNothing_SaysSo()
    {
        // Act
        var html = SettingsProposalMessage.Proposed(Proposal(Edit("Same.", "Same.")), App);

        // Assert
        Assert.Contains("Промпт «чат»:\nбез змін", html);
    }

    [Theory]
    [InlineData("Likes <numbers>.", "", "(додати в кінець)\n🟢 <b>Likes &lt;numbers&gt;.</b>")]
    [InlineData("", "Old fact.", "🔴 <s>Old fact.</s>\n(видалити)")]
    public void Proposed_WhenEditOnlyAddsOrOnlyRemoves_SaysWhichAndShowsText(string after, string before, string expected)
    {
        // Act
        var html = SettingsProposalMessage.Proposed(Proposal(Edit(after, before)), App);

        // Assert
        Assert.Contains(expected, html);
    }

    [Fact]
    public void Keyboard_WhenCalled_HasGreenApplyAndRedCancelForProposal()
    {
        // Act
        var buttons = SettingsProposalMessage.Keyboard(Proposal(new SettingChange(SettingChangeKind.ClearContext, "context"))).Rows.Single();

        // Assert
        Assert.Equal([("pa:1", ButtonStyle.Success), ("pn:1", ButtonStyle.Danger)], buttons.Select(b => (b.Data, b.Style)));
    }

    [Fact]
    public void RewriteDiffs_WhenRewriteIsLong_ShowsChangedLinesInMessagesThatFitTelegram()
    {
        // Arrange
        var text = string.Join('\n', Enumerable.Range(0, 120).Select(i => $"Line {i} with <b>&</b> and some more words to make it long enough."));

        // Act
        var messages = SettingsProposalMessage.RewriteDiffs(Proposal(new SettingChange(SettingChangeKind.RewritePrompt, "chat", text)), null);

        // Assert
        Assert.True(messages.Count > 1);
        Assert.All(messages, m => Assert.True(m.Length <= 4096));
        Assert.StartsWith("📝 <b>Промпт «чат»</b>:", messages[0]);
        Assert.Contains(TextDiffHtml.Legend, messages[0]);
        var all = string.Join('\n', messages);
        Assert.Contains("🟢 <b>Line 0 with &lt;b&gt;&amp;&lt;/b&gt; and", all);
        Assert.Contains("🔴 <s>You are the assistant", all);
    }

    [Fact]
    public void RewriteDiffs_WhenRewriteEqualsCurrentText_SaysNothingChanges()
    {
        // Arrange
        var proposal = Proposal(new SettingChange(SettingChangeKind.RewritePrompt, "chat", PromptsFactory.Library.Find("chat")!.Default));

        // Act
        var messages = SettingsProposalMessage.RewriteDiffs(proposal, null);

        // Assert
        Assert.EndsWith("без змін", Assert.Single(messages));
    }

    [Fact]
    public void RewriteDiffs_WhenStoredPlanRewritesRemovedSection_ReturnsNothing()
    {
        // Act
        var messages = SettingsProposalMessage.RewriteDiffs(Proposal(new SettingChange(SettingChangeKind.RewritePrompt, "chat-style", "Own.")), null);

        // Assert
        Assert.Empty(messages);
    }
}
