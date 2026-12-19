using PostAgent.Shared.Ai;

namespace PostAgent.TestKit;

public static class PromptsFactory
{
    // The shipped prompts, for classes that take the library itself (OverridesChanges).
    public static readonly PromptLibrary Library = new();

    // The prompts as shipped, without any edit of the owner.
    public static IPromptProvider Default()
    {
        var prompts = new Mock<IPromptProvider>();
        prompts.Setup(p => p.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string file, CancellationToken _) => Library.Render(Path.GetFileNameWithoutExtension(file), null));
        return prompts.Object;
    }
}
