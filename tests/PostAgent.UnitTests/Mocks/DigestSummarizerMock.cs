using PostAgent.Digest;
using PostAgent.TestKit;
using PostAgent.TestKit.Digest;

namespace PostAgent.UnitTests.Mocks;

public static class DigestSummarizerMock
{
    // A report with this overview and one headline per selected post, as the model would write it.
    public static void SetupOverview(this Mock<IDigestSummarizer> summarizer, string overview, string text = "Пояснення") =>
        summarizer.Setup(s => s.SummarizeAsync(It.IsAny<IReadOnlyList<DigestItem>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((IReadOnlyList<DigestItem> items, CancellationToken _) => DigestReportFactory.Create(
                overview, headlines: items.Select(i => new DigestEntry(i.Post, "Заголовок", text, "Чому важливо")).ToList()));

    public static void SetupFailure(this Mock<IDigestSummarizer> summarizer, Exception failure) =>
        summarizer.Setup(s => s.SummarizeAsync(It.IsAny<IReadOnlyList<DigestItem>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(failure);

    // The posts each summary was asked for.
    public static IReadOnlyList<IReadOnlyList<DigestItem>> SummarizedItems(this Mock<IDigestSummarizer> summarizer) =>
        summarizer.Invocations.Select(i => i.Argument<IReadOnlyList<DigestItem>>(0)).ToList();
}
