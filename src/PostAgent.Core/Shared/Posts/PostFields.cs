namespace PostAgent.Shared.Posts;

// The columns a read of many posts brings back. Text (up to MaxPostChars) and Embedding (about 2.7 KB) are most of a row,
// and most readers need neither.
public enum PostFields
{
    All,
    // Everything but the vector: the readers that show or search the text.
    WithoutEmbedding,
    // Neither text nor vector: counts, scores, topics, sources and alert marks.
    Metadata,
}
