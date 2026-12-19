using PostAgent.TestKit;

namespace PostAgent.UnitTests;

public sealed class TestConventionsTests
{
    [Fact]
    public void Classes_InTestAssemblies_AreSealedStaticOrAbstract()
    {
        // Arrange
        var assemblies = new[] { typeof(TestConventionsTests).Assembly, typeof(TestConventions).Assembly };

        // Act
        var open = assemblies.SelectMany(TestConventions.ClassesNotSealedStaticOrAbstract).ToList();

        // Assert
        Assert.True(open.Count == 0, "Seal these classes (or make them static or abstract):\n" + string.Join('\n', open));
    }
}
