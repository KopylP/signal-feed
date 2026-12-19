using System.CodeDom.Compiler;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace PostAgent.TestKit;

// Code conventions: every class is sealed or static unless it is designed for inheritance (abstract), the tests included.
public static class TestConventions
{
    public static IReadOnlyList<string> ClassesNotSealedStaticOrAbstract(Assembly assembly) =>
        assembly.GetTypes()
            .Where(t => t.IsClass && !t.IsSealed && !t.IsAbstract)
            .Where(t => t.Namespace?.StartsWith("PostAgent", StringComparison.Ordinal) == true && t.FullName?.Contains('<', StringComparison.Ordinal) == false)
            // The compiler's closures and generated entry points are not our code.
            .Where(t => t.GetCustomAttribute<CompilerGeneratedAttribute>() is null && t.GetCustomAttribute<GeneratedCodeAttribute>() is null)
            .Select(t => t.FullName ?? t.Name)
            .ToList();
}
