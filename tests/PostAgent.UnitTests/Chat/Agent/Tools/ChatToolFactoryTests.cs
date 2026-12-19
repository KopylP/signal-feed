using Microsoft.Extensions.AI;
using PostAgent.Chat.Agent.Tools;
using PostAgent.TestKit.Chat;

namespace PostAgent.UnitTests.Chat.Agent.Tools;

public sealed class ChatToolFactoryTests
{
    private static IReadOnlyList<AIFunction> Functions() => new ChatToolServices().Turn().Tools;

    [Fact]
    public void Create_WhenToolsAreRegistered_GivesEveryToolClassOfAssembly()
    {
        // Arrange
        var classes = typeof(IChatTool).Assembly.GetTypes().Where(t => t is { IsClass: true, IsAbstract: false } && t.IsAssignableTo(typeof(IChatTool)));

        // Act
        var functions = Functions();

        // Assert
        Assert.Equal(classes.Count(), functions.Count);
    }

    [Fact]
    public void Create_WhenToolsAreRegistered_NamesAreUniqueAndSnakeCase()
    {
        // Act
        var names = Functions().Select(f => f.Name).ToList();

        // Assert
        Assert.Equal(names.Count, names.Distinct().Count());
        Assert.All(names, n => Assert.Matches("^[a-z]+(_[a-z]+)+$", n));
    }

    [Fact]
    public void Create_WhenToolHasParameters_DescribesThemAndHidesCancellationToken()
    {
        // Act
        var edit = Functions().Single(f => f.Name == "propose_prompt_edit");

        // Assert
        var properties = edit.JsonSchema.GetProperty("properties");
        Assert.Equal("The fragment to replace, copied exactly.", properties.GetProperty("old_text").GetProperty("description").GetString());
        Assert.False(properties.TryGetProperty("ct", out _));
        Assert.False(string.IsNullOrWhiteSpace(edit.Description));
    }

    [Fact]
    public void Create_WhenToolsAreRegistered_EveryToolAndParameterHasDescription()
    {
        // Act
        var functions = Functions();

        // Assert
        foreach (var tool in functions)
        {
            Assert.False(string.IsNullOrWhiteSpace(tool.Description), tool.Name);
            if (tool.JsonSchema.TryGetProperty("properties", out var properties))
            {
                foreach (var property in properties.EnumerateObject())
                {
                    Assert.True(property.Value.TryGetProperty("description", out _), $"{tool.Name}.{property.Name}");
                    Assert.NotEqual("ct", property.Name);
                }
            }
        }
    }
}
