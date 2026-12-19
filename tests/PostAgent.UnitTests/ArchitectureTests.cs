using System.Reflection;
using System.Text.RegularExpressions;
using PostAgent.TestKit;

namespace PostAgent.UnitTests;

// Dependency rules from src/PostAgent.Core/AGENTS.md that the compiler does not enforce (the rule that Core has no Functions host reference, and that the
// [Function] classes are only in the host, is checked here too because a NuGet package can flow in transitively).
public sealed class ArchitectureTests
{
    private static readonly Assembly Core = typeof(ServiceCollectionExtensions).Assembly;
    private static readonly Assembly Host = typeof(PostAgent.Chat.ChatFunction).Assembly;
    private static readonly string CoreRoot = Path.Combine(RepositoryPaths.Root, "src", "PostAgent.Core");

    private static bool IsFunction(Type type) =>
        type.GetMethods().Any(m => m.GetCustomAttributes().Any(a => a.GetType().FullName == "Microsoft.Azure.Functions.Worker.FunctionAttribute"));

    [Fact]
    public void Shared_ReferencesNoFeature()
    {
        // Arrange
        var features = Directory.GetDirectories(CoreRoot).Select(Path.GetFileName).Where(name => name is not ("Shared" or "bin" or "obj")).ToList();
        var reference = new Regex($@"\bPostAgent\.({string.Join('|', features)})\b");

        // Act
        var violations = Directory.EnumerateFiles(Path.Combine(CoreRoot, "Shared"), "*.cs", SearchOption.AllDirectories)
            .SelectMany(file => File.ReadLines(file)
                .Select((line, index) => (file, line, number: index + 1))
                .Where(entry => reference.IsMatch(entry.line)))
            .Select(entry => $"{Path.GetRelativePath(CoreRoot, entry.file)}:{entry.number}: {entry.line.Trim()}")
            .ToList();

        // Assert
        Assert.NotEmpty(features);
        Assert.True(violations.Count == 0, "Shared/ must not depend on a feature:\n" + string.Join('\n', violations));
    }

    [Fact]
    public void Core_ReferencesNoAzureFunctionsAssembly()
    {
        // Act
        var references = Core.GetReferencedAssemblies().Select(a => a.Name)
            .Where(n => n is not null && n.StartsWith("Microsoft.Azure.Functions", StringComparison.Ordinal)).ToList();

        // Assert
        Assert.True(references.Count == 0, "PostAgent.Core must not depend on the Functions host, found: " + string.Join(", ", references));
    }

    [Fact]
    public void FunctionClasses_AreAllInHostAndNoneInCore()
    {
        // Act
        var inCore = Core.GetTypes().Where(IsFunction).Select(t => t.FullName);

        // Assert
        Assert.NotEqual(Core, Host);
        Assert.Empty(inCore);
        Assert.Contains(Host.GetTypes(), IsFunction);
    }

    [Fact]
    public void Classes_InCoreAndHost_AreSealedStaticOrAbstract()
    {
        // Act
        var open = new[] { Core, Host }.SelectMany(TestConventions.ClassesNotSealedStaticOrAbstract).ToList();

        // Assert
        Assert.True(open.Count == 0, "Seal these classes (or make them static or abstract):\n" + string.Join('\n', open));
    }
}
