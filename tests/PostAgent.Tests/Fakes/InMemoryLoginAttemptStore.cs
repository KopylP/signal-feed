using PostAgent.Login;

namespace PostAgent.Tests.Fakes;

internal sealed class InMemoryLoginAttemptStore : ILoginAttemptStore
{
    public LoginAttempt? Current { get; set; }

    public List<string> Deleted { get; } = [];

    public Task<LoginAttempt?> GetAsync(CancellationToken ct) => Task.FromResult(Current);

    public Task<bool> TryStartAsync(LoginAttempt attempt, DateTimeOffset now, CancellationToken ct)
    {
        if (Current is { } existing && !existing.IsExpired(now))
        {
            return Task.FromResult(false);
        }

        Current = attempt;
        return Task.FromResult(true);
    }

    public Task<bool> TrySubmitAsync(string attemptId, LoginSubmission submission, DateTimeOffset now, CancellationToken ct)
    {
        if (Current is not { } attempt || attempt.Id != attemptId || attempt.IsExpired(now) || attempt.Submissions >= LoginAttempt.MaxSubmissions)
        {
            return Task.FromResult(false);
        }

        Current = attempt with { Phone = submission.Phone, Code = submission.Code, Proof = submission.Proof, Submissions = attempt.Submissions + 1 };
        return Task.FromResult(true);
    }

    public Task<LoginSubmission?> TakeSubmissionAsync(string attemptId, CancellationToken ct)
    {
        // A queued form arrives at the next poll, as if the owner typed it while the function waited.
        if (Current is { } attempt && attempt.Id == attemptId && Queued.TryDequeue(out var next))
        {
            Current = attempt with { Submissions = attempt.Submissions + 1 };
            return Task.FromResult<LoginSubmission?>(next);
        }

        return Task.FromResult<LoginSubmission?>(null);
    }

    public List<PasswordChallenge> Challenges { get; } = [];

    public Task SetChallengeAsync(string attemptId, PasswordChallenge challenge, CancellationToken ct)
    {
        Challenges.Add(challenge);
        if (Current?.Id == attemptId)
        {
            Current = Current with { Challenge = challenge };
        }

        return Task.CompletedTask;
    }

    public Task DeleteAsync(string attemptId, CancellationToken ct)
    {
        Deleted.Add(attemptId);
        if (Current?.Id == attemptId)
        {
            Current = null;
        }

        return Task.CompletedTask;
    }

    // Forms the processor receives one per poll, in order.
    public Queue<LoginSubmission> Queued { get; } = new();
}
