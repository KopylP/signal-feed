using PostAgent.Login;

namespace PostAgent.Tests.Fakes;

// Answers each step from a script: the code and the password proof that Telegram accepts, and what the first step returns.
internal sealed class ScriptedUserLogin : IUserLogin
{
    public static readonly PasswordProof GoodProof = new(new byte[256], new byte[32]);
    public static readonly PasswordProof BadProof = new(new byte[256], Enumerable.Repeat((byte)1, 32).ToArray());

    public LoginStep FirstStep { get; init; } = LoginStep.CodeRequired;
    public string Code { get; init; } = "12345";
    public bool HasPassword { get; init; }
    public bool UnsupportedPassword { get; init; }
    public Exception? StartFailure { get; init; }

    public List<string> Phones { get; } = [];
    public List<string> Codes { get; } = [];
    public List<PasswordProof> Proofs { get; } = [];
    public int ChallengesIssued { get; private set; }
    public bool Disposed { get; private set; }
    public bool Exported { get; private set; }

    public string? AccountName { get; private set; }

    public Task<LoginStep> StartAsync(string phone, CancellationToken ct)
    {
        Phones.Add(phone);
        return StartFailure is null ? Task.FromResult(FirstStep) : Task.FromException<LoginStep>(StartFailure);
    }

    public Task<LoginStep> SubmitCodeAsync(string code, CancellationToken ct)
    {
        Codes.Add(code);
        if (code != Code)
        {
            return Task.FromResult(LoginStep.CodeInvalid);
        }

        return Task.FromResult(HasPassword ? LoginStep.PasswordRequired : Finish());
    }

    public Task<PasswordChallenge?> GetPasswordChallengeAsync(CancellationToken ct)
    {
        ChallengesIssued++;
        return Task.FromResult(UnsupportedPassword
            ? null
            : new PasswordChallenge(ChallengesIssued, 3, new byte[256], [1], [2], [(byte)ChallengesIssued]));
    }

    public Task<LoginStep> SubmitPasswordProofAsync(PasswordProof proof, CancellationToken ct)
    {
        Proofs.Add(proof);
        return Task.FromResult(proof.M1.SequenceEqual(GoodProof.M1) ? Finish() : LoginStep.PasswordInvalid);
    }

    public Task<byte[]> ExportSessionAsync(CancellationToken ct)
    {
        Exported = true;
        return Task.FromResult<byte[]>([1, 2, 3]);
    }

    public ValueTask DisposeAsync()
    {
        Disposed = true;
        return ValueTask.CompletedTask;
    }

    private LoginStep Finish()
    {
        AccountName = "reader";
        return LoginStep.Done;
    }
}
