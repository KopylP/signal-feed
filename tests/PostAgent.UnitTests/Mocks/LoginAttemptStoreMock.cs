using PostAgent.Login;
using PostAgent.TestKit;

namespace PostAgent.UnitTests.Mocks;

public static class LoginAttemptStoreMock
{
    // The sign-in that is running; a submission to it is accepted.
    public static void SetupRunning(this Mock<ILoginAttemptStore> attempts, LoginAttempt? attempt)
    {
        attempts.Setup(a => a.GetAsync(It.IsAny<CancellationToken>())).ReturnsAsync(attempt);
        attempts.Setup(a => a.TrySubmitAsync(It.IsAny<string>(), It.IsAny<LoginSubmission>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
    }

    // The forms the owner sends, one per poll, in order; every later poll finds nothing.
    public static void SetupForms(this Mock<ILoginAttemptStore> attempts, params LoginSubmission[] forms)
    {
        var queue = new Queue<LoginSubmission>(forms);
        attempts.Setup(a => a.TakeSubmissionAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => queue.TryDequeue(out var next) ? next : null);
    }

    // What each accepted form handed to the attempt, in order.
    public static IReadOnlyList<LoginSubmission> Submitted(this Mock<ILoginAttemptStore> attempts) =>
        attempts.Invocations
            .Where(i => i.Method.Name == nameof(ILoginAttemptStore.TrySubmitAsync))
            .Select(i => i.Argument<LoginSubmission>(1))
            .ToList();

    // The challenges published for the password step, in order.
    public static IReadOnlyList<PasswordChallenge> Challenges(this Mock<ILoginAttemptStore> attempts) =>
        attempts.Invocations
            .Where(i => i.Method.Name == nameof(ILoginAttemptStore.SetChallengeAsync))
            .Select(i => i.Argument<PasswordChallenge>(1))
            .ToList();

    public static void VerifyNothingSubmitted(this Mock<ILoginAttemptStore> attempts) =>
        attempts.Verify(a => a.TrySubmitAsync(It.IsAny<string>(), It.IsAny<LoginSubmission>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()), Times.Never);
}
