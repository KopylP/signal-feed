using PostAgent.Shared.Chat;
using PostAgent.Shared.Settings;
using PostAgent.TestKit;
using PostAgent.TestKit.Chat;
using PostAgent.TestKit.Settings;
using PostAgent.UnitTests.Mocks;

namespace PostAgent.UnitTests.Shared.Settings;

public sealed class SettingsProposalsTests
{
    private static readonly long Chat = TestChats.Owner;
    private static readonly long OtherChat = TestChats.Other();

    private readonly Mock<IOverridesStore> _store = new();
    private readonly Mock<IChatStateStore> _chats = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private SettingsProposals Proposals() => SettingsProposalsFactory.Create(_store.Object, chats: _chats.Object);

    // Proposal "id" for chatId (0: a plan stored before proposals recorded their chat, ADR-0014).
    private static SettingsProposal Proposal(string id, long chatId, params SettingChange[] changes) =>
        new(id, changes, TestClock.Now + SettingsProposal.Lifetime, chatId);

    private static SettingsProposal Proposal(params SettingChange[] changes) => Proposal("1", Chat, changes);

    private static SettingChange Set(string key, string value) => new(SettingChangeKind.Set, key, value);

    private static readonly SettingChange ClearContext = new(SettingChangeKind.ClearContext, "context");

    private void SetupWaiting(params SettingsProposal[] proposals) =>
        _store.SetupStored(SettingsOverrides.Empty with { Proposals = proposals });

    [Fact]
    public async Task ApplyAsync_WhenPlanIsValid_WritesAllChangesInOneSaveAndRemovesProposal()
    {
        // Arrange
        SetupWaiting(Proposal(Set("DigestSize", "8"), new SettingChange(SettingChangeKind.AddSource, "fresh")));

        // Act
        var outcome = await Proposals().ApplyAsync("1", Chat, TestClock.Now, Ct);

        // Assert
        Assert.Equal(ProposalStatus.Applied, outcome.Status);
        var saved = Assert.Single(_store.Saved());
        Assert.Equal("8", saved.Values["DigestSize"]);
        Assert.Contains(new SourceEntry("fresh", Verified: false), saved.Sources!);
        Assert.Empty(saved.Proposals!);
    }

    [Fact]
    public async Task ApplyAsync_WhenProposalIsGone_ReturnsGoneAndChangesNothing()
    {
        // Arrange (a second tap: the first one removed it)
        SetupWaiting();

        // Act
        var outcome = await Proposals().ApplyAsync("1", Chat, TestClock.Now, Ct);

        // Assert
        Assert.Equal(ProposalStatus.Gone, outcome.Status);
        Assert.Empty(_store.Saved());
        _chats.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ApplyAsync_WhenProposalHasExpired_ReturnsExpiredAndSavesNothing()
    {
        // Arrange
        SetupWaiting(Proposal(Set("DigestSize", "8")));

        // Act
        var outcome = await Proposals().ApplyAsync("1", Chat, TestClock.Now + SettingsProposal.Lifetime, Ct);

        // Assert
        Assert.Equal(ProposalStatus.Expired, outcome.Status);
        Assert.Empty(_store.Saved());
    }

    [Fact]
    public async Task ApplyAsync_WhenPlanIsInvalidAsWhole_ReturnsFailedAndSavesNothing()
    {
        // Arrange (each step is fine on its own; together the minimum length is above the maximum)
        SetupWaiting(Proposal(Set("DigestSize", "8"), Set("MinPostChars", "5000"), Set("MaxPostChars", "100")));

        // Act
        var outcome = await Proposals().ApplyAsync("1", Chat, TestClock.Now, Ct);

        // Assert
        Assert.Equal(ProposalStatus.Failed, outcome.Status);
        Assert.Empty(_store.Saved());
    }

    [Fact]
    public async Task ApplyAsync_WhenProposalIsForOtherChat_ReturnsGoneAndKeepsIt()
    {
        // Arrange
        SetupWaiting(Proposal(Set("DigestSize", "8")));

        // Act
        var outcome = await Proposals().ApplyAsync("1", OtherChat, TestClock.Now, Ct);

        // Assert
        Assert.Equal(ProposalStatus.Gone, outcome.Status);
        Assert.Empty(_store.Saved());
    }

    [Fact]
    public async Task ApplyAsync_WhenProposalRecordsNoChat_AppliesFromAnyChat()
    {
        // Arrange
        SetupWaiting(Proposal("1", 0, Set("DigestSize", "8")));

        // Act
        var outcome = await Proposals().ApplyAsync("1", OtherChat, TestClock.Now, Ct);

        // Assert
        Assert.Equal(ProposalStatus.Applied, outcome.Status);
    }

    [Fact]
    public async Task ApplyAsync_WhenPlanFollowsTopic_AddsIt()
    {
        // Arrange
        SetupWaiting(Proposal(new SettingChange(SettingChangeKind.AddWatch, "google core update")));

        // Act
        var outcome = await Proposals().ApplyAsync("1", Chat, TestClock.Now, Ct);

        // Assert
        Assert.Equal(ProposalStatus.Applied, outcome.Status);
        Assert.Equal(["google core update"], _store.Saved()[^1].Watches);
    }

    [Fact]
    public async Task ApplyAsync_WhenPlanResetsAlertsGroup_KeepsFollowedTopics()
    {
        // Arrange
        _store.SetupStored(SettingsOverrides.Empty with
        {
            Watches = ["google core update"],
            Proposals = [Proposal(new SettingChange(SettingChangeKind.ResetGroup, nameof(SettingGroup.Alerts)))],
        });

        // Act
        await Proposals().ApplyAsync("1", Chat, TestClock.Now, Ct);

        // Assert
        Assert.Equal(["google core update"], _store.Saved()[^1].Watches);
    }

    [Fact]
    public async Task ApplyAsync_WhenPlanClearsContext_ForgetsConversationOfThatChatOnly()
    {
        // Arrange (a plan stored before clearing became a direct action still applies)
        SetupWaiting(Proposal(ClearContext));
        _chats.SetupConversation(Chat, ChatStateFactory.Conversation("r1"));

        // Act
        var outcome = await Proposals().ApplyAsync("1", Chat, TestClock.Now, Ct);

        // Assert
        Assert.Equal(ProposalStatus.Applied, outcome.Status);
        var (chatId, state) = Assert.Single(_chats.Saves());
        Assert.Equal((Chat, null, "r1"), (chatId, state.Session, state.Report.ReportId));
    }

    [Fact]
    public async Task ApplyAsync_WhenPlanSetsValueAndClearsContext_DoesBoth()
    {
        // Arrange
        SetupWaiting(Proposal(Set("DigestSize", "8"), ClearContext));
        _chats.SetupConversation(Chat, ChatStateFactory.Conversation());

        // Act
        var outcome = await Proposals().ApplyAsync("1", Chat, TestClock.Now, Ct);

        // Assert
        Assert.Equal(ProposalStatus.Applied, outcome.Status);
        Assert.Equal("8", Assert.Single(_store.Saved()).Values["DigestSize"]);
        Assert.Null(Assert.Single(_chats.Saves()).State.Session);
    }

    [Fact]
    public async Task ApplyAsync_WhenConversationCannotBeCleared_ReturnsFailedWithAdvice()
    {
        // Arrange
        SetupWaiting(Proposal(ClearContext));
        _chats.SetupConversation(Chat, ChatStateFactory.Conversation());
        _chats.SetupSaveConflict(Chat);

        // Act
        var outcome = await Proposals().ApplyAsync("1", Chat, TestClock.Now, Ct);

        // Assert
        Assert.Equal(ProposalStatus.Failed, outcome.Status);
        Assert.Contains("/clear", outcome.Error);
    }

    [Fact]
    public async Task DeclineAsync_WhenProposalWaits_RemovesItAndReturnsTrue()
    {
        // Arrange
        SetupWaiting(Proposal(Set("DigestSize", "8")));

        // Act
        var declined = await Proposals().DeclineAsync("1", Chat, Ct);

        // Assert
        Assert.True(declined);
        Assert.Empty(Assert.Single(_store.Saved()).Proposals!);
    }

    [Fact]
    public async Task DeclineAsync_WhenProposalIsGone_ReturnsFalse()
    {
        // Arrange
        SetupWaiting();

        // Act
        var declined = await Proposals().DeclineAsync("1", Chat, Ct);

        // Assert
        Assert.False(declined);
        Assert.Empty(_store.Saved());
    }

    [Fact]
    public async Task DeclineAsync_WhenProposalIsForOtherChat_ReturnsFalseAndKeepsIt()
    {
        // Arrange
        SetupWaiting(Proposal(Set("DigestSize", "8")));

        // Act
        var declined = await Proposals().DeclineAsync("1", OtherChat, Ct);

        // Assert
        Assert.False(declined);
        Assert.Empty(_store.Saved());
    }

    [Fact]
    public async Task AddAsync_WhenFiveProposalsWait_KeepsLastFive()
    {
        // Arrange
        SetupWaiting([.. Enumerable.Range(1, 5).Select(i => Proposal($"{i}", Chat, Set("DigestSize", "8")))]);

        // Act
        await Proposals().AddAsync(Proposal("6", Chat, Set("DigestSize", "8")), Ct);

        // Assert
        Assert.Equal(["2", "3", "4", "5", "6"], Assert.Single(_store.Saved()).Proposals!.Select(p => p.Id));
    }

    [Fact]
    public async Task AddAsync_WhenIdWaits_ReplacesItsProposal()
    {
        // Arrange
        SetupWaiting(Proposal("1", Chat, Set("DigestSize", "8")), Proposal("2", Chat, Set("DigestSize", "8")));

        // Act
        await Proposals().AddAsync(Proposal("1", Chat, Set("DigestSize", "9")), Ct);

        // Assert
        var waiting = Assert.Single(_store.Saved()).Proposals!;
        Assert.Equal(["2", "1"], waiting.Select(p => p.Id));
        Assert.Equal("9", waiting[^1].Changes[0].Value);
    }

    [Theory]
    [InlineData("8", true)]
    [InlineData("9999", false)]
    public async Task CheckAsync_WhenCalled_ReportsWhetherPlanAppliesAndSavesNothing(string digestSize, bool expected)
    {
        // Arrange
        _store.SetupStored(null);

        // Act
        var result = await Proposals().CheckAsync([Set("DigestSize", digestSize)], Chat, Ct);

        // Assert
        Assert.Equal(expected, result.Ok);
        Assert.Empty(_store.Saved());
    }

    [Fact]
    public async Task CheckAsync_WhenBlobIsUnreadable_ReturnsUnreadableMessage()
    {
        // Arrange
        _store.SetupUnreadable();

        // Act
        var result = await Proposals().CheckAsync([Set("DigestSize", "8")], Chat, Ct);

        // Assert
        Assert.Equal(SettingsEditor.UnreadableMessage, result.Error);
    }
}
