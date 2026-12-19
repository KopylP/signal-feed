using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using PostAgent.Login;
using PostAgent.Shared.Notifications;
using PostAgent.Shared.TelegramSession;
using PostAgent.TestKit;
using PostAgent.TestKit.Login;
using PostAgent.UnitTests.Mocks;
using TL;

namespace PostAgent.UnitTests.Login;

public sealed class LoginProcessorTests
{
    private const long Owner = TestChats.Owner;
    private const string Host = "func-signal.azurewebsites.net";
    private const string Phone = "+380671234567";
    private const string MaskedPhone = "+380•••••••67";

    private static readonly LoginAttempt Attempt = LoginAttemptFactory.Running();

    private readonly Mock<ILoginAttemptStore> _attempts = new();
    private readonly Mock<IUserLogin> _login = new Mock<IUserLogin>().SetupAccount();
    private readonly Mock<ISessionLock> _lock = new();
    private readonly Mock<IAsyncDisposable> _held;
    private readonly Mock<ISessionStore> _sessions = new();
    private readonly Mock<ITelegramNotifier> _notifier = new();
    private readonly Mock<ITelegramPanel> _panel = new();
    private readonly FakeTimeProvider _time = new(TestClock.Now);
    private string _host = Host;

    public LoginProcessorTests()
    {
        _attempts.SetupRunning(Attempt);
        _attempts.SetupForms();
        _held = _lock.SetupFree();
    }

    private static LoginSubmission PhoneForm() => new(Phone, null, null);

    private static LoginSubmission CodeForm(string code = UserLoginMock.Code) => new(null, code, null);

    private static LoginSubmission ProofForm(bool good = true) => new(null, null, LoginAttemptFactory.Proof(good));

    private LoginProcessor Processor() => new(
        _attempts.Object, _login.Factory(), _lock.Object, _sessions.Object, _notifier.Object, _panel.Object,
        Options.Create(OptionsFactory.Valid(o => o.WebsiteHostName = _host)), _time, NullLogger<LoginProcessor>.Instance);

    // The processor polls and waits on the fake clock: move it on until the run is over.
    private async Task RunAsync(LoginRequest? request = null)
    {
        var run = Processor().RunAsync(request ?? new LoginRequest(Attempt.Id, Owner), TestContext.Current.CancellationToken);
        for (var i = 0; i < 5000 && !run.IsCompleted; i++)
        {
            _time.Advance(TimeSpan.FromSeconds(1));
            await Task.Delay(1, TestContext.Current.CancellationToken);
        }

        await run;
    }

    private IReadOnlyList<(string Html, InlineKeyboard Keyboard)> Prompts() =>
        _panel.Invocations.Where(i => i.Method.Name == nameof(ITelegramPanel.SendAsync))
            .Select(i => ((string)i.Arguments[1], (InlineKeyboard)i.Arguments[2])).ToList();

    private static string? WebApp(InlineKeyboard keyboard) => Assert.Single(Assert.Single(keyboard.Rows)).WebApp?.AbsoluteUri;

    private void VerifySessionSaved(Times times) => _sessions.Verify(s => s.SaveAsync(UserLoginMock.Session, It.IsAny<CancellationToken>()), times);

    private void VerifyAttemptDeleted() => _attempts.Verify(a => a.DeleteAsync(Attempt.Id, It.IsAny<CancellationToken>()), Times.Once);

    [Fact]
    public async Task RunAsync_WhenOwnerSendsPhoneThenCode_SavesSessionAnnouncesItAndCleansUp()
    {
        // Arrange
        _attempts.SetupForms(PhoneForm(), CodeForm());

        // Act
        await RunAsync();

        // Assert
        _login.Verify(l => l.StartAsync(Phone, It.IsAny<CancellationToken>()), Times.Once);
        var prompts = Prompts();
        Assert.Equal(2, prompts.Count);
        _panel.Verify(p => p.SendAsync(Owner, It.IsAny<string>(), It.IsAny<InlineKeyboard>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
        Assert.Equal($"https://{Host}/api/telegram/login?a={Attempt.Id}&s=phone", WebApp(prompts[0].Keyboard));
        Assert.Equal($"https://{Host}/api/telegram/login?a={Attempt.Id}&s=code", WebApp(prompts[1].Keyboard));
        Assert.Equal(LoginTexts.CodeSent(MaskedPhone), prompts[1].Html);
        VerifySessionSaved(Times.Once());
        Assert.Equal([LoginTexts.Replaced(UserLoginMock.Account, MaskedPhone)], _notifier.Broadcasts());
        Assert.Empty(_notifier.Replies());
        _login.Verify(l => l.DisposeAsync(), Times.Once);
        _held.Verify(h => h.DisposeAsync(), Times.Once);
        VerifyAttemptDeleted();
    }

    [Fact]
    public async Task RunAsync_WhenCodeArrivesBeforePhone_IgnoresIt()
    {
        // Arrange
        _attempts.SetupForms(CodeForm(), PhoneForm(), CodeForm());

        // Act
        await RunAsync();

        // Assert
        _login.Verify(l => l.SubmitCodeAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
        VerifySessionSaved(Times.Once());
    }

    [Fact]
    public async Task RunAsync_WhenAnnouncementFails_StillTellsChatThatSignedIn()
    {
        // The session is saved: the sign-in succeeded even if not every chat heard of it.
        // Arrange
        _notifier.SetupBroadcastFailure(new InvalidOperationException("telegram down"));
        _attempts.SetupForms(PhoneForm(), CodeForm());

        // Act
        await RunAsync();

        // Assert
        VerifySessionSaved(Times.Once());
        Assert.Equal([(Owner, LoginTexts.Replaced(UserLoginMock.Account, MaskedPhone))], _notifier.Replies());
    }

    [Fact]
    public async Task RunAsync_WhenAccountHasPassword_PublishesChallengeAndSignsInWithProof()
    {
        // Arrange
        _login.SetupAccount(hasPassword: true);
        _attempts.SetupForms(PhoneForm(), CodeForm(), ProofForm());

        // Act
        await RunAsync();

        // Assert
        Assert.Equal(1, Assert.Single(_attempts.Challenges()).SrpId);
        var last = Prompts()[^1];
        Assert.Equal(LoginTexts.PasswordNeeded, last.Html);
        Assert.Equal($"https://{Host}/api/telegram/login?a={Attempt.Id}&s=password", WebApp(last.Keyboard));
        _login.Verify(l => l.SubmitPasswordProofAsync(It.IsAny<PasswordProof>(), It.IsAny<CancellationToken>()), Times.Once);
        VerifySessionSaved(Times.Once());
    }

    [Fact]
    public async Task RunAsync_WhenPasswordIsWrong_PublishesNewChallengeAndAsksAgain()
    {
        // Every proof is good for one challenge.
        // Arrange
        _login.SetupAccount(hasPassword: true);
        _attempts.SetupForms(PhoneForm(), CodeForm(), ProofForm(good: false), ProofForm());

        // Act
        await RunAsync();

        // Assert
        Assert.Equal([1L, 2L], _attempts.Challenges().Select(c => c.SrpId));
        Assert.Contains(LoginTexts.WrongPassword, Prompts().Select(p => p.Html));
        VerifySessionSaved(Times.Once());
    }

    [Fact]
    public async Task RunAsync_WhenProofArrivesBeforeCode_IgnoresIt()
    {
        // Arrange
        _login.SetupAccount(hasPassword: true);
        _attempts.SetupForms(PhoneForm(), ProofForm(), CodeForm(), ProofForm());

        // Act
        await RunAsync();

        // Assert
        _login.Verify(l => l.SubmitPasswordProofAsync(It.IsAny<PasswordProof>(), It.IsAny<CancellationToken>()), Times.Once);
        VerifySessionSaved(Times.Once());
    }

    [Fact]
    public async Task RunAsync_WhenPasswordUsesUnknownAlgorithm_PointsToTgLogin()
    {
        // Arrange
        _login.SetupAccount(hasPassword: true, unsupportedPassword: true);
        _attempts.SetupForms(PhoneForm(), CodeForm());

        // Act
        await RunAsync();

        // Assert
        Assert.Equal([(Owner, LoginTexts.Unsupported)], _notifier.Replies());
        Assert.Empty(_attempts.Challenges());
        VerifySessionSaved(Times.Never());
    }

    [Fact]
    public async Task RunAsync_AfterThreeWrongCodesOrPasswords_GivesUpWithoutSession()
    {
        // Arrange
        _login.SetupAccount(hasPassword: true);
        _attempts.SetupForms(PhoneForm(), CodeForm("11111"), CodeForm(), ProofForm(good: false), ProofForm(good: false), ProofForm());

        // Act
        await RunAsync();

        // Assert
        Assert.Equal([(Owner, LoginTexts.TooManyTries)], _notifier.Replies());
        VerifySessionSaved(Times.Never());
        VerifyAttemptDeleted();
    }

    [Fact]
    public async Task RunAsync_WhenCodeIsWrong_AsksForItAgain()
    {
        // Arrange
        _attempts.SetupForms(PhoneForm(), CodeForm("11111"), CodeForm());

        // Act
        await RunAsync();

        // Assert
        var retry = Prompts()[^1];
        Assert.Equal(LoginTexts.WrongCode, retry.Html);
        Assert.Equal(LoginTexts.CodeButton, Assert.Single(Assert.Single(retry.Keyboard.Rows)).Text);
        VerifySessionSaved(Times.Once());
    }

    [Fact]
    public async Task RunAsync_WhenAttemptExpiresWithoutForm_EndsWithoutSession()
    {
        // Act
        await RunAsync();

        // Assert
        Assert.Equal([(Owner, LoginTexts.Expired)], _notifier.Replies());
        _login.VerifyNothingStarted();
        VerifySessionSaved(Times.Never());
        _held.Verify(h => h.DisposeAsync(), Times.Once);
        VerifyAttemptDeleted();
    }

    [Fact]
    public async Task RunAsync_WhenCollectionKeepsSessionLocked_GivesUpAfterLockWaitAndSaysSo()
    {
        // Arrange
        _lock.SetupBusy();

        // Act
        await RunAsync();

        // Assert
        Assert.Equal([(Owner, LoginTexts.Busy)], _notifier.Replies());
        Assert.Empty(Prompts());
        Assert.True(_time.GetUtcNow() - TestClock.Now >= LoginProcessor.LockWait);
        VerifyAttemptDeleted();
    }

    [Fact]
    public async Task RunAsync_WhenAttemptIsNotCurrentOne_DoesNothing()
    {
        // Act
        await RunAsync(new LoginRequest("attempt-old", Owner));

        // Assert
        _lock.VerifyNoOtherCalls();
        _notifier.VerifyNoOtherCalls();
        _attempts.Verify(a => a.DeleteAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RunAsync_WhenAttemptAlreadyExpired_DoesNothing()
    {
        // Arrange
        _time.Advance(LoginInbox.AttemptLifetime);

        // Act
        await RunAsync();

        // Assert
        _lock.VerifyNoOtherCalls();
        _notifier.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task RunAsync_WhenFunctionAppHasNoHostName_PointsToTgLogin()
    {
        // Arrange
        _host = string.Empty;

        // Act
        await RunAsync();

        // Assert
        Assert.Equal([(Owner, LoginTexts.NoHost)], _notifier.Replies());
        Assert.Empty(Prompts());
    }

    [Fact]
    public async Task RunAsync_WhenTelegramAsksForWhatBotDoesNotDo_PointsToTgLogin()
    {
        // Arrange
        _login.SetupAccount(firstStep: LoginStep.Unsupported);
        _attempts.SetupForms(PhoneForm());

        // Act
        await RunAsync();

        // Assert
        Assert.Equal([(Owner, LoginTexts.Unsupported)], _notifier.Replies());
    }

    [Fact]
    public async Task RunAsync_WhenTelegramReturnsError_ReportsItsNameAndCleansUp()
    {
        // Arrange
        _login.Setup(l => l.StartAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ThrowsAsync(new RpcException(400, "PHONE_NUMBER_INVALID"));
        _attempts.SetupForms(PhoneForm());

        // Act
        await RunAsync();

        // Assert
        Assert.Equal([(Owner, LoginTexts.Failed("PHONE_NUMBER_INVALID"))], _notifier.Replies());
        VerifySessionSaved(Times.Never());
        _held.Verify(h => h.DisposeAsync(), Times.Once);
        VerifyAttemptDeleted();
    }

    [Fact]
    public async Task RunAsync_WhenUnexpectedErrorOccurs_HidesItsText()
    {
        // Arrange
        _login.Setup(l => l.StartAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("details that may be private"));
        _attempts.SetupForms(PhoneForm());

        // Act
        await RunAsync();

        // Assert
        Assert.Equal([(Owner, LoginTexts.Failed(null))], _notifier.Replies());
    }
}
