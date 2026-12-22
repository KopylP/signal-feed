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

    private static IEnumerable<string> CoreFiles() =>
        Directory.EnumerateFiles(CoreRoot, "*.cs", SearchOption.AllDirectories)
            .Where(file => Path.GetRelativePath(CoreRoot, file).Split(Path.DirectorySeparatorChar)[0] is not ("bin" or "obj"));

    private static IEnumerable<string> LinesMatching(string file, Regex pattern) =>
        File.ReadLines(file)
            .Select((line, index) => (line, number: index + 1))
            .Where(entry => !entry.line.TrimStart().StartsWith("//", StringComparison.Ordinal) && pattern.IsMatch(entry.line))
            .Select(entry => $"{Path.GetRelativePath(CoreRoot, file)}:{entry.number}: {entry.line.Trim()}");

    [Fact]
    public void Shared_ReferencesNoFeature()
    {
        // Arrange
        var features = Directory.GetDirectories(CoreRoot).Select(Path.GetFileName).Where(name => name is not ("Shared" or "bin" or "obj")).ToList();
        var reference = new Regex($@"\bPostAgent\.({string.Join('|', features)})\b");

        // Act
        var violations = Directory.EnumerateFiles(Path.Combine(CoreRoot, "Shared"), "*.cs", SearchOption.AllDirectories)
            .SelectMany(file => LinesMatching(file, reference))
            .ToList();

        // Assert
        Assert.NotEmpty(features);
        Assert.True(violations.Count == 0, "Shared/ must not depend on a feature:\n" + string.Join('\n', violations));
    }

    // Feature logic and the models it works with never name a storage or model SDK: only an adapter does, so replacing one touches only its folder.
    [Fact]
    public void AzureAndOpenAISdks_AreUsedOnlyInInfrastructure()
    {
        // Arrange
        var sdk = new Regex(@"^\s*(global\s+)?using\s+(static\s+)?(\w+\s*=\s*)?(Azure|OpenAI)\b|(?<![\w.])(Azure|OpenAI)\.[A-Z]");
        var infrastructure = $"{Path.DirectorySeparatorChar}Infrastructure{Path.DirectorySeparatorChar}";
        var files = CoreFiles().Where(file => !file.Contains(infrastructure, StringComparison.Ordinal)).ToList();

        // Act
        var violations = files.SelectMany(file => LinesMatching(file, sdk)).ToList();

        // Assert
        Assert.NotEmpty(files);
        Assert.True(violations.Count == 0, "Move the code that uses the Azure or OpenAI SDK to Infrastructure/:\n" + string.Join('\n', violations));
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
