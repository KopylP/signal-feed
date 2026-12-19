using System.Text.Json;
using PostAgent.Shared.Chat;
using PostAgent.TestKit;
using PostAgent.TestKit.Chat;

namespace PostAgent.UnitTests.Shared.Chat;

public sealed class ChatStateJsonTests
{
    private static ReportSnapshot Report() => new(
        "20261125070000",
        TestClock.Now,
        "Огляд",
        [new SnapshotEntry("Headlines", "2026-11-25/news_1", "news", TestClock.Now, "Заголовок", "Текст", "Чому", "Уривок", 9, "https://t.me/news/1")],
        ["Перевірити"]);

    // The stored JSON of a conversation about Report(), with its "report" object kept and the rest of the blob replaced by "rest".
    private static string WithStoredReport(string rest)
    {
        using var doc = JsonDocument.Parse(ChatStateJson.Write(new ChatState(Report(), [7], null)));
        return $$"""{"report":{{doc.RootElement.GetProperty("report").GetRawText()}}{{rest}}}""";
    }

    [Fact]
    public void TryRead_WhenWritten_ReadsSameState()
    {
        // Arrange
        var state = new ChatState(Report(), [10, 11], ChatStateFactory.Session("""{"stateBag":{}}""")).WithAlbum("album-1");

        // Act
        var ok = ChatStateJson.TryRead(ChatStateJson.Write(state), out var read);

        // Assert
        Assert.True(ok);
        Assert.NotNull(read);
        Assert.Equal(state.Report.ReportId, read.Report.ReportId);
        Assert.Equal(state.Report.Entries, read.Report.Entries);
        Assert.Equal(state.Report.NeedsVerification, read.Report.NeedsVerification);
        Assert.Equal([10L, 11L], read.ProcessedUpdateIds);
        Assert.Equal("""{"stateBag":{}}""", read.Session?.GetRawText());
        Assert.Equal(["album-1"], read.AlbumIds);
    }

    [Fact]
    public void TryRead_WhenConversationHasNoDigest_ReadsItWithoutStoringFlag()
    {
        // Arrange
        var written = ChatStateJson.Write(ChatStateFactory.BeforeAnyDigest());

        // Act
        var ok = ChatStateJson.TryRead(written, out var read);

        // Assert
        Assert.True(ok);
        Assert.NotNull(read);
        Assert.False(read.Report.HasDigest);
        Assert.DoesNotContain("hasDigest", written, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TryRead_WhenBlobPredatesAlbums_ReadsNoAlbums()
    {
        // Act
        var ok = ChatStateJson.TryRead(WithStoredReport(""","processedUpdateIds":[7]"""), out var read);

        // Assert
        Assert.True(ok);
        Assert.NotNull(read);
        Assert.Empty(read.AlbumIds);
    }

    [Fact]
    public void TryRead_WhenProcessedIdsAreMissing_ReadsEmptyList()
    {
        // Act
        var ok = ChatStateJson.TryRead(WithStoredReport(string.Empty), out var read);

        // Assert
        Assert.True(ok);
        Assert.NotNull(read);
        Assert.Empty(read.ProcessedUpdateIds);
    }

    [Theory]
    [InlineData("42")]
    [InlineData("\"text\"")]
    [InlineData("null")]
    public void TryRead_WhenSessionHasWrongShape_ReadsNoSessionAndKeepsSnapshot(string session)
    {
        // Act
        var ok = ChatStateJson.TryRead(WithStoredReport($$""","processedUpdateIds":[7],"session":{{session}}"""), out var read);

        // Assert
        Assert.True(ok);
        Assert.NotNull(read);
        Assert.Null(read.Session);
        Assert.Equal("20261125070000", read.Report.ReportId);
        Assert.Equal([7L], read.ProcessedUpdateIds);
    }

    [Theory]
    [InlineData("{")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("""{"report":"not an object"}""")]
    [InlineData("""{"report":{}}""")]
    [InlineData("""{"report":{"reportId":"r","createdAt":"2026-11-25T07:00:00+00:00","overview":null,"entries":[]}}""")]
    [InlineData("""{"report":{"createdAt":"2026-11-25T07:00:00+00:00","entries":[],"needsVerification":[]}}""")]
    public void TryRead_WhenSnapshotIsUnreadable_ReturnsFalse(string raw)
    {
        // Act
        var ok = ChatStateJson.TryRead(raw, out _);

        // Assert
        Assert.False(ok);
    }
}
