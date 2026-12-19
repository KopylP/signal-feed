using PostAgent.Shared.Settings;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.Shared.Settings;

public sealed class SettingsProposalMessageTests
{
    [Fact]
    public void Proposed_WhenPlanFollowsTopic_NamesTopicEscaped()
    {
        // Arrange
        var proposal = new SettingsProposal("1", [new SettingChange(SettingChangeKind.AddWatch, "<b>x</b>")], TestClock.Now + SettingsProposal.Lifetime);

        // Act
        var text = SettingsProposalMessage.Proposed(proposal, OptionsFactory.Default());

        // Assert
        Assert.Contains("Стежити за темою", text);
        Assert.DoesNotContain("<b>x</b>", text);
    }
}
