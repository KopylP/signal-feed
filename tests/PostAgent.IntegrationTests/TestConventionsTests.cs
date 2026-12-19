using PostAgent.TestKit;

namespace PostAgent.IntegrationTests;

public sealed class TestConventionsTests
{
    [Fact]
    public void Classes_InThisAssembly_AreSealedStaticOrAbstract()
    {
        // Act
        var open = TestConventions.ClassesNotSealedStaticOrAbstract(typeof(TestConventionsTests).Assembly);

        // Assert
        Assert.True(open.Count == 0, "Seal these classes (or make them static or abstract):\n" + string.Join('\n', open));
    }
}
