using PostAgent.Digest;

namespace PostAgent.TestKit.Digest;

public static class DigestItemFactory
{
    public static DigestItem Interesting(string rowKey) => new(PostFactory.Scored(rowKey), IsInteresting: true);

    public static DigestItem NotInteresting(string rowKey) => new(PostFactory.Scored(rowKey), IsInteresting: false);
}
