using PostAgent.Shared.Settings;
using PostAgent.TestKit;
using PostAgent.TestKit.Settings;
using PostAgent.UnitTests.Mocks;

namespace PostAgent.UnitTests.Shared.Settings;

public sealed class SettingsProposalsTests
{
    private readonly Mock<IOverridesStore> _store = new();

    private static SettingsProposal Proposal(SettingChange change) =>
        new("1", [change], TestClock.Now + SettingsProposal.Lifetime, TestChats.Owner);

    [Fact]
    public async Task ApplyAsync_WhenPlanFollowsTopic_AddsIt()
    {
        // Arrange
        _store.SetupStored(SettingsOverrides.Empty with { Proposals = [Proposal(new SettingChange(SettingChangeKind.AddWatch, "google core update"))] });

        // Act
        var outcome = await SettingsProposalsFactory.Create(_store.Object).ApplyAsync("1", TestChats.Owner, TestClock.Now, TestContext.Current.CancellationToken);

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
        await SettingsProposalsFactory.Create(_store.Object).ApplyAsync("1", TestChats.Owner, TestClock.Now, TestContext.Current.CancellationToken);

        // Assert
        Assert.Equal(["google core update"], _store.Saved()[^1].Watches);
    }
}
