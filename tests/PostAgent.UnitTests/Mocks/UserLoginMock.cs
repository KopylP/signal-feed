using PostAgent.Login;
using PostAgent.TestKit.Login;

namespace PostAgent.UnitTests.Mocks;

public static class UserLoginMock
{
    public const string Code = "12345";
    public const string Account = "reader";
    public static readonly byte[] Session = [1, 2, 3];

    // Telegram's side of a sign-in: "12345" is the code, LoginAttemptFactory.Proof() the good password proof,
    // and each challenge has a new SRP id. With unsupportedPassword the password uses an algorithm the bot cannot do.
    public static Mock<IUserLogin> SetupAccount(
        this Mock<IUserLogin> login, bool hasPassword = false, bool unsupportedPassword = false, LoginStep firstStep = LoginStep.CodeRequired)
    {
        var challenges = 0L;
        login.Setup(l => l.StartAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync(firstStep);
        login.Setup(l => l.SubmitCodeAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string code, CancellationToken _) => code != Code ? LoginStep.CodeInvalid : hasPassword ? LoginStep.PasswordRequired : LoginStep.Done);
        login.Setup(l => l.GetPasswordChallengeAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => unsupportedPassword ? null : LoginAttemptFactory.Challenge(++challenges));
        login.Setup(l => l.SubmitPasswordProofAsync(It.IsAny<PasswordProof>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((PasswordProof proof, CancellationToken _) =>
                proof.M1.SequenceEqual(LoginAttemptFactory.Proof().M1) ? LoginStep.Done : LoginStep.PasswordInvalid);
        login.Setup(l => l.AccountName).Returns(Account);
        login.Setup(l => l.ExportSessionAsync(It.IsAny<CancellationToken>())).ReturnsAsync(Session);
        login.Setup(l => l.DisposeAsync()).Returns(ValueTask.CompletedTask);
        return login;
    }

    public static IUserLoginFactory Factory(this Mock<IUserLogin> login)
    {
        var factory = new Mock<IUserLoginFactory>();
        factory.Setup(f => f.Create()).Returns(login.Object);
        return factory.Object;
    }

    public static void VerifyNothingStarted(this Mock<IUserLogin> login) =>
        login.Verify(l => l.StartAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
}
