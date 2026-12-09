using System.Reflection;

namespace PostAgent.Shared.Posts.Infrastructure;

// The $select list of a table query for each PostFields; null selects every column.
public static class PostColumns
{
    private static readonly IReadOnlyList<string> Stored = typeof(PostEntity)
        .GetProperties(BindingFlags.Public | BindingFlags.Instance)
        .Where(p => p.CanWrite && p.Name != nameof(PostEntity.ETag))
        .Select(p => p.Name)
        .ToList();

    public static IReadOnlyList<string>? For(PostFields fields) => fields switch
    {
        PostFields.All => null,
        PostFields.WithoutEmbedding => Stored.Where(c => c != nameof(PostEntity.Embedding)).ToList(),
        PostFields.Metadata => Stored.Where(c => c is not nameof(PostEntity.Embedding) and not nameof(PostEntity.Text)).ToList(),
        _ => throw new ArgumentOutOfRangeException(nameof(fields), fields, null),
    };
}
