using PostAgent.Shared.Settings;
using PostAgent.TestKit.Settings;
using PostAgent.UnitTests.Mocks;

namespace PostAgent.UnitTests.Shared.Settings;

public sealed class SettingsEditorTests
{
    private readonly Mock<IOverridesStore> _store = new();

    [Fact]
    public async Task ResetAllAsync_WhenTopicsAreFollowed_ReturnsThemToAppSetting()
    {
        // Arrange
        _store.SetupStored(SettingsOverrides.Empty with { Watches = ["google core update"] });

        // Act
        await SettingsEditorFactory.Create(_store.Object).ResetAllAsync(TestContext.Current.CancellationToken);

        // Assert
        Assert.Null(Assert.Single(_store.Saved()).Watches);
    }
}
