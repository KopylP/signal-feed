using PostAgent.Digest;
using PostAgent.Shared.Chat;
using PostAgent.TestKit;
using PostAgent.TestKit.Digest;

namespace PostAgent.UnitTests.Digest;

public sealed class DigestReportTests
{
    private readonly DigestItem[] _items =
    [
        DigestItemFactory.Interesting("src_1"),
        DigestItemFactory.Interesting("src_2"),
        DigestItemFactory.NotInteresting("src_3"),
        DigestItemFactory.NotInteresting("src_4"),
    ];

    [Fact]
    public void From_Always_AttachesEntriesToPostsByIdInModelOrder()
    {
        // Arrange
        var summary = DigestSummaryFactory.Create(
            headlines: [new("src_2", "Заголовок 2", "Суть 2", "Чому 2"), new("src_1", "Заголовок 1", "Суть 1", "Чому 1")],
            forMarketplace: [new("src_3", "Для маркетплейсу", "Нотатка")]);

        // Act
        var report = DigestReport.From(_items, summary);

        // Assert
        Assert.Equal("Головне", report.Overview);
        Assert.Equal(["src_2", "src_1"], report.Headlines.Select(e => e.Post.RowKey));
        Assert.Equivalent(new { Text = "Суть 2", Why = "Чому 2" }, report.Headlines[0]);
        var note = Assert.Single(report.ForMarketplace);
        Assert.Equivalent(new { Text = "Нотатка" }, note);
        Assert.Equal("src_3", note.Post.RowKey);
    }

    [Fact]
    public void From_WhenIdIsUnknownOrTextIsBlank_DropsEntry()
    {
        // Arrange
        var summary = DigestSummaryFactory.Create(
            headlines: [new("вигаданий", "Зайве", "Суть", "Чому"), new("src_1", "Порожній", "  ", "Чому"), new("src_2", "Є", "Суть", "Чому")]);

        // Act
        var report = DigestReport.From(_items, summary);

        // Assert
        Assert.Equal(["src_2"], report.Headlines.Select(e => e.Post.RowKey));
    }

    [Fact]
    public void From_WhenPostRepeatsAcrossMainSections_KeepsItInFirstSectionOnly()
    {
        // Arrange
        var summary = DigestSummaryFactory.Create(
            headlines: [new("src_1", "З", "Суть", "Чому"), new("src_1", "Повтор", "Суть", "Чому")],
            forMarketplace: [new("src_1", "Знов", "Нотатка")],
            notable: [new("src_2", "Інше", "Нотатка")]);

        // Act
        var report = DigestReport.From(_items, summary);

        // Assert
        Assert.Equal(["src_1"], report.Headlines.Select(e => e.Post.RowKey));
        Assert.Empty(report.ForMarketplace);
        Assert.Equal(["src_2"], report.Notable.Select(e => e.Post.RowKey));
    }

    [Fact]
    public void From_WhenRecommendedRepeatsMainPost_KeepsItAndCapsAtThree()
    {
        // Arrange
        var summary = DigestSummaryFactory.Create(
            headlines: [new("src_1", "З", "Суть", "Чому")],
            recommended: [new("src_1", "Читати"), new("src_2", "Читати"), new("src_3", "Читати"), new("src_4", "Читати")]);

        // Act
        var report = DigestReport.From(_items, summary);

        // Assert
        Assert.Equal(["src_1", "src_2", "src_3"], report.Recommended.Select(e => e.Post.RowKey));
        Assert.Equal(DigestReport.MaxRecommended, report.Recommended.Count);
    }

    [Fact]
    public void From_WhenModelLeftPostsOut_CountsThemAsSkipped()
    {
        // Arrange
        var summary = DigestSummaryFactory.Create(headlines: [new("src_1", "З", "Суть", "Чому")], recommended: [new("src_2", "Читати")]);

        // Act
        var report = DigestReport.From(_items, summary);

        // Assert
        Assert.Equal(new DigestSkipped(Duplicates: 0, Other: 2), report.Skipped);
    }

    [Fact]
    public void WithSkipped_WhenModelWroteSkippedNote_KeepsNoteTrimmedAndAddsCounts()
    {
        // Arrange
        var report = DigestReport.From(_items, DigestSummaryFactory.Create(headlines: [new("src_1", "З", "Суть", "Чому")], skipped: " Решта — дрібні анонси. "));

        // Act
        var withSkipped = report.WithSkipped(new DigestSkipped(Duplicates: 2, Other: 1));

        // Assert
        Assert.Equal("Решта — дрібні анонси.", withSkipped.Skipped.Note);
        Assert.Equal(6, withSkipped.Skipped.Total);
    }

    [Fact]
    public void From_WhenSkippedNoteIsBlank_SetsNoteToNull()
    {
        // Act
        var report = DigestReport.From(_items, DigestSummaryFactory.Create(skipped: "  "));

        // Assert
        Assert.Null(report.Skipped.Note);
    }

    [Fact]
    public void From_WhenOverviewIsBlankAndVerificationRepeats_NullsOverviewAndTrimsDistinctCappedItems()
    {
        // Arrange
        var summary = DigestSummaryFactory.Create(overview: "  ", needsVerification: [" Перевірити A ", "Перевірити A", "", "B", "C", "D", "E", "F"]);

        // Act
        var report = DigestReport.From(_items, summary);

        // Assert
        Assert.Null(report.Overview);
        Assert.Equal(["Перевірити A", "B", "C", "D", "E"], report.NeedsVerification);
    }

    [Fact]
    public void From_Always_KeepsStoredPostWithItsLink()
    {
        // Act
        var report = DigestReport.From(_items, DigestSummaryFactory.Create(headlines: [new("src_1", "З", "Суть", "Чому")]));

        // Assert
        Assert.Same(_items[0].Post, report.Headlines[0].Post);
    }

    [Fact]
    public void Plain_Always_ListsPostsWithTopicAndReasonAndNoOverview()
    {
        // Act
        var report = DigestReport.Plain(_items);

        // Assert
        Assert.Null(report.Overview);
        Assert.Equal(4, report.Headlines.Count);
        Assert.Equivalent(new { Title = _items[0].Post.Topic, Text = _items[0].Post.Reason }, report.Headlines[0]);
        Assert.Equal(DigestSkipped.None, report.Skipped);
    }

    [Fact]
    public void WithSkipped_Always_AddsCountsToExistingOnes()
    {
        // Arrange
        var report = DigestReport.Plain(_items);
        var skipped = new DigestSkipped(Duplicates: Any.Int(0, 100), Other: Any.Int(0, 100));

        // Act
        var withSkipped = report.WithSkipped(skipped);

        // Assert
        Assert.Equal(skipped, withSkipped.Skipped);
        Assert.Equal(skipped.Duplicates + skipped.Other, withSkipped.Skipped.Total);
    }

    [Fact]
    public void ToSnapshot_Always_KeepsEverySectionInOrderWithPostDetails()
    {
        // Arrange
        var longPost = PostFactory.Scored("src_9", score: 8, text: new string('я', 1000));
        DigestItem[] items = [DigestItemFactory.Interesting("src_1"), DigestItemFactory.Interesting("src_2"), DigestItemFactory.NotInteresting("src_3"), new(longPost, true)];
        var report = DigestReport.From(items, DigestSummaryFactory.Create(
            headlines: [new("src_1", "Заголовок", "Суть", "Чому")],
            forMarketplace: [new("src_2", "Для маркетплейсу", "Нотатка")],
            notable: [new("src_3", "Увага", "Деталь")],
            recommended: [new("src_9", "Прочитати")],
            needsVerification: ["Чутка"]));

        // Act
        var snapshot = report.ToSnapshot(TestClock.Now);

        // Assert
        Assert.Equivalent(new { ReportId = "20261124080000", CreatedAt = TestClock.Now, Overview = "Головне" }, snapshot);
        Assert.Equal(["Чутка"], snapshot.NeedsVerification);
        Assert.Equal(["Headlines", "ForMarketplace", "Notable", "Recommended"], snapshot.Entries.Select(e => e.Section));
        var first = items[0].Post;
        Assert.Equivalent(
            new { PostId = ChatPostId.Format(first.ToRef()), Title = "Заголовок", Text = "Суть", Why = "Чому", first.Url, first.Source, first.Score },
            snapshot.Entries[0]);
        Assert.Equivalent(new { Score = 8 }, snapshot.Entries[3]);
        Assert.Equal(300, snapshot.Entries[3].Excerpt.Length);
    }

    [Fact]
    public void ToSnapshot_WhenReportIsPlain_PutsEveryPostUnderHeadlines()
    {
        // Act
        var snapshot = DigestReport.Plain(_items).ToSnapshot(TestClock.Now);

        // Assert
        Assert.Null(snapshot.Overview);
        Assert.Equal(4, snapshot.Entries.Count);
        Assert.All(snapshot.Entries, e => Assert.Equal("Headlines", e.Section));
    }
}
