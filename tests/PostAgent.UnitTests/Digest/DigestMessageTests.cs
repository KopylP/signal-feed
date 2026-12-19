using PostAgent.Digest;
using PostAgent.TestKit;
using PostAgent.TestKit.Digest;

namespace PostAgent.UnitTests.Digest;

public sealed class DigestMessageTests
{
    private const int TelegramLimit = 4096;

    private static readonly TimeZoneInfo Kyiv = TimeZoneInfo.FindSystemTimeZoneById("Europe/Kyiv");

    [Fact]
    public void Format_Always_ShowsChannelDateAndLinkFromStoredPost()
    {
        // Arrange
        var post = PostFactory.Scored("a", source: "badseo", hoursAgo: 2, url: "https://t.me/badseo/77");
        var report = DigestReportFactory.Create(headlines: [new DigestEntry(post, "Заголовок", "Суть новини", "Чому важливо")]);

        // Act
        var html = Assert.Single(DigestMessage.Format(report));

        // Assert
        Assert.Contains("@badseo", html, StringComparison.Ordinal);
        Assert.Contains("24.11", html, StringComparison.Ordinal);
        Assert.Contains("href=\"https://t.me/badseo/77\"", html, StringComparison.Ordinal);
        Assert.Contains("Суть новини", html, StringComparison.Ordinal);
        Assert.Contains("Чому важливо", html, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false, "23.11")]
    [InlineData(true, "24.11")]
    public void Format_WithReaderTimeZone_ShowsPostDateInThatZone(bool inKyiv, string expectedDate)
    {
        // Arrange: published at 23:30 UTC on the 23rd, which is already the 24th in Kyiv.
        var post = PostFactory.Scored("a", hoursAgo: 8.5);
        var report = DigestReportFactory.Create(headlines: [new DigestEntry(post, "Заголовок", "Суть", "Чому")]);

        // Act
        var html = Assert.Single(DigestMessage.Format(report, inKyiv ? Kyiv : null));

        // Assert
        Assert.Contains(expectedDate, html, StringComparison.Ordinal);
    }

    [Fact]
    public void Format_WhenTextAndUrlHoldMarkup_EscapesThem()
    {
        // Arrange
        var post = PostFactory.Scored("a", url: "https://t.me/s/1?a=\"q\"&b=2");
        var report = DigestReportFactory.Create(
            overview: "О <b>&</b>",
            headlines: [new DigestEntry(post, "A <i>B</i>", "x < y", "a > b")],
            needsVerification: ["<script>"]);

        // Act
        var html = Assert.Single(DigestMessage.Format(report));

        // Assert
        Assert.Contains("О &lt;b&gt;&amp;&lt;/b&gt;", html, StringComparison.Ordinal);
        Assert.Contains("A &lt;i&gt;B&lt;/i&gt;", html, StringComparison.Ordinal);
        Assert.Contains("x &lt; y", html, StringComparison.Ordinal);
        Assert.Contains("href=\"https://t.me/s/1?a=&quot;q&quot;&amp;b=2\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<script>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<b>&</b>", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Format_WhenSectionsAreEmpty_ShowsOnlySectionsWithContent()
    {
        // Arrange
        var report = DigestReportFactory.Create(
            headlines: [new DigestEntry(PostFactory.Scored("a"), "З", "Текст", "Чому")],
            recommended: [new DigestEntry(PostFactory.Scored("b"), null, "Бо варто", null)]);

        // Act
        var html = Assert.Single(DigestMessage.Format(report));

        // Assert
        Assert.Contains("🔥 <b>Головне за день</b>", html, StringComparison.Ordinal);
        Assert.Contains("📖 <b>Рекомендую прочитати</b>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("💼", html, StringComparison.Ordinal);
        Assert.DoesNotContain("👀", html, StringComparison.Ordinal);
        Assert.DoesNotContain("⚠️", html, StringComparison.Ordinal);
        Assert.DoesNotContain("📌", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Format_WhenMarketplaceNotableAndVerificationHaveContent_ShowsTheirSections()
    {
        // Arrange
        var report = DigestReportFactory.Create(
            forMarketplace: [new DigestEntry(PostFactory.Scored("a"), "Для нас", "Нотатка А", null)],
            notable: [new DigestEntry(PostFactory.Scored("b"), "Цікаво", "Нотатка Б", null)],
            needsVerification: ["Чи це підтверджено Google?"]);

        // Act
        var html = Assert.Single(DigestMessage.Format(report));

        // Assert
        Assert.Contains("💼 <b>Корисно для Collaborator</b>", html, StringComparison.Ordinal);
        Assert.Contains("👀 <b>Варто звернути увагу</b>", html, StringComparison.Ordinal);
        Assert.Contains("⚠️ <b>Потребує перевірки</b>", html, StringComparison.Ordinal);
        Assert.Contains("Чи це підтверджено Google?", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Format_WhenPostsWereSkipped_ShowsHowManyAndWhy()
    {
        // Arrange
        var report = DigestReportFactory.Create(skipped: new DigestSkipped(Duplicates: 4, Other: 8));

        // Act
        var html = Assert.Single(DigestMessage.Format(report));

        // Assert
        Assert.Contains("📌 <b>Можна пропустити</b>", html, StringComparison.Ordinal);
        Assert.Contains("12", html, StringComparison.Ordinal);
        Assert.Contains("4", html, StringComparison.Ordinal);
        Assert.Contains("8", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Format_WhenSkippedHasModelNote_ShowsEscapedNoteAboveCount()
    {
        // Arrange
        var report = DigestReportFactory.Create(skipped: new DigestSkipped(Duplicates: 1, Other: 2, Note: "Анонси вебінарів & реклама"));

        // Act
        var html = Assert.Single(DigestMessage.Format(report));

        // Assert
        var section = html[html.IndexOf("📌 <b>Можна пропустити</b>", StringComparison.Ordinal)..];
        Assert.Contains("Анонси вебінарів &amp; реклама\nЩе 3 пости", section, StringComparison.Ordinal);
    }

    [Fact]
    public void Format_WhenOnlySkippedNoteExists_ShowsNoteWithoutZeroCount()
    {
        // Arrange
        var report = DigestReportFactory.Create(skipped: DigestSkipped.None with { Note = "Нічого суттєвого не відкинуто" });

        // Act
        var html = Assert.Single(DigestMessage.Format(report));

        // Assert
        Assert.Contains("📌 <b>Можна пропустити</b>", html, StringComparison.Ordinal);
        Assert.Contains("Нічого суттєвого не відкинуто", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Ще 0", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Format_WhenDayHasNoEntries_StillSendsOverview()
    {
        // Arrange
        var report = DigestReportFactory.Create(overview: "Сьогодні нічого важливого");

        // Act
        var html = Assert.Single(DigestMessage.Format(report));

        // Assert
        Assert.Contains("📰 <b>Дайджест</b>", html, StringComparison.Ordinal);
        Assert.Contains("Сьогодні нічого важливого", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Format_WhenDigestIsLong_SplitsIntoMessagesThatFitWithoutLosingEntries()
    {
        // Arrange
        var entries = Enumerable.Range(0, 12)
            .Select(i => new DigestEntry(PostFactory.Scored($"p{i}", source: $"src{i}"), new string('т', 300), new string('с', 2000), new string('ч', 1000)))
            .ToList();
        var report = DigestReportFactory.Create(overview: new string('о', 2000), headlines: entries, notable: entries.Take(3).ToList());

        // Act
        var messages = DigestMessage.Format(report);

        // Assert
        Assert.True(messages.Count > 1);
        Assert.All(messages, m => Assert.True(m.Length <= TelegramLimit, $"Message is {m.Length} chars"));
        Assert.All(Enumerable.Range(0, 12), i => Assert.Contains(messages, m => m.Contains($"@src{i}", StringComparison.Ordinal)));
    }

    [Fact]
    public void Format_WhenSectionContinuesInNextMessage_RepeatsItsHeader()
    {
        // Arrange
        var entries = Enumerable.Range(0, 8)
            .Select(i => new DigestEntry(PostFactory.Scored($"p{i}"), "З", new string('с', 600), new string('ч', 300)))
            .ToList();
        var report = DigestReportFactory.Create(headlines: entries);

        // Act
        var messages = DigestMessage.Format(report);

        // Assert
        Assert.True(messages.Count > 1);
        Assert.All(messages.Skip(1), m => Assert.Contains("Головне за день", m, StringComparison.Ordinal));
    }

    [Fact]
    public void Format_WhenTextGrowsOnEscaping_StillFitsIntoMessage()
    {
        // Arrange
        var entries = Enumerable.Range(0, 8)
            .Select(i => new DigestEntry(PostFactory.Scored($"p{i}"), new string('&', 100), new string('&', 700), new string('<', 350)))
            .ToList();
        var report = DigestReportFactory.Create(overview: new string('&', 500), headlines: entries);

        // Act
        var messages = DigestMessage.Format(report);

        // Assert
        Assert.All(messages, m => Assert.True(m.Length <= TelegramLimit, $"Message is {m.Length} chars"));
        Assert.Contains(messages, m => m.Contains("href=", StringComparison.Ordinal));
    }
}
