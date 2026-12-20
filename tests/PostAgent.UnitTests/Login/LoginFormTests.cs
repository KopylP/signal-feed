using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using PostAgent.Login;
using PostAgent.TestKit;
using PostAgent.TestKit.Login;
using PostAgent.UnitTests.Mocks;
using static PostAgent.TestKit.Login.InitDataSigner;

namespace PostAgent.UnitTests.Login;

public sealed class LoginFormTests
{
    private static readonly long Owner = TestChats.Owner;
    private static readonly long OtherUser = TestChats.Other();
    private const string AttemptId = LoginAttemptFactory.Id;

    private readonly Mock<ILoginAttemptStore> _attempts = new();
    private readonly FakeTimeProvider _time = new(TestClock.Now);
    private long[] _bound = [Owner, OtherUser];

    public LoginFormTests() => _attempts.SetupRunning(LoginAttemptFactory.Running());

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private LoginForm Form() => new(
        _attempts.Object,
        ChatResolverFactory.For(_bound),
        Options.Create(OptionsFactory.Valid(o => o.TelegramBotToken = BotToken)),
        _time,
        NullLogger<LoginForm>.Instance);

    private static MemoryStream Body(
        string? initData = null, string attempt = AttemptId, string? code = "12345", string? phone = null,
        string? srpA = null, string? srpM1 = null, string? action = null) =>
        new(JsonSerializer.SerializeToUtf8Bytes(new { attempt, initData = initData ?? Sign(Owner, TestClock.Now), action, phone, code, srpA, srpM1 }));

    [Fact]
    public async Task HandleAsync_WhenOwnerSendsCode_HandsItToTheirAttempt()
    {
        // Act
        var result = await Form().HandleAsync(Body(), Ct);

        // Assert
        Assert.Equal(HttpStatusCode.Accepted, result.Status);
        _attempts.Verify(a => a.TrySubmitAsync(AttemptId, new LoginSubmission(null, "12345", null), TestClock.Now, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task HandleAsync_WhenOwnerSendsPhone_HandsNormalizedPhoneToAttempt()
    {
        // Act
        var result = await Form().HandleAsync(Body(code: null, phone: "+380 67 123 45 67"), Ct);

        // Assert
        Assert.Equal(HttpStatusCode.Accepted, result.Status);
        Assert.Equal(new LoginSubmission("+380671234567", null, null), Assert.Single(_attempts.Submitted()));
    }

    [Fact]
    public async Task HandleAsync_WhenOwnerSendsPasswordProof_HandsProofToAttempt()
    {
        // Arrange
        var proof = LoginAttemptFactory.Proof();
        var body = Body(code: null, srpA: Convert.ToBase64String(proof.A), srpM1: Convert.ToBase64String(proof.M1));

        // Act
        var result = await Form().HandleAsync(body, Ct);

        // Assert
        Assert.Equal(HttpStatusCode.Accepted, result.Status);
        var submitted = Assert.Single(_attempts.Submitted()).Proof;
        Assert.NotNull(submitted);
        Assert.Equal(proof.A, submitted.A);
        Assert.Equal(proof.M1, submitted.M1);
    }

    [Fact]
    public async Task HandleAsync_WhenPasswordIsSentInPlainText_RejectsItAndSubmitsNothing()
    {
        // Arrange
        var body = new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(new { attempt = AttemptId, initData = Sign(Owner, TestClock.Now), password = "secret" }));

        // Act
        var result = await Form().HandleAsync(body, Ct);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, result.Status);
        _attempts.VerifyNothingSubmitted();
    }

    [Fact]
    public async Task HandleAsync_WhenChallengeIsAskedAtPasswordStep_ReturnsItWithoutSubmitting()
    {
        // Arrange
        var challenge = LoginAttemptFactory.Challenge();
        _attempts.SetupRunning(LoginAttemptFactory.Running() with { Challenge = challenge });

        // Act
        var result = await Form().HandleAsync(Body(code: null, action: LoginForm.ChallengeAction), Ct);

        // Assert
        Assert.Equal(HttpStatusCode.OK, result.Status);
        Assert.Same(challenge, result.Challenge);
        _attempts.VerifyNothingSubmitted();
    }

    [Fact]
    public async Task HandleAsync_WhenChallengeIsAskedBeforePasswordStep_ReturnsConflict()
    {
        // Act
        var result = await Form().HandleAsync(Body(code: null, action: LoginForm.ChallengeAction), Ct);

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, result.Status);
    }

    [Fact]
    public async Task HandleAsync_WhenAnotherUserAsksForChallenge_ReturnsForbiddenWithoutChallenge()
    {
        // Arrange
        _attempts.SetupRunning(LoginAttemptFactory.Running() with { Challenge = LoginAttemptFactory.Challenge() });

        // Act
        var result = await Form().HandleAsync(Body(Sign(OtherUser, TestClock.Now), code: null, action: LoginForm.ChallengeAction), Ct);

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, result.Status);
        Assert.Null(result.Challenge);
    }

    [Fact]
    public async Task HandleAsync_WhenInitDataIsNotSignedForThisBot_ReturnsUnauthorizedAndSubmitsNothing()
    {
        // Act
        var result = await Form().HandleAsync(Body(Sign(Owner, TestClock.Now, "999:other")), Ct);

        // Assert
        Assert.Equal(HttpStatusCode.Unauthorized, result.Status);
        _attempts.VerifyNothingSubmitted();
    }

    [Fact]
    public async Task HandleAsync_WhenFormIsOpenedByAnotherUser_ReturnsForbiddenAndSubmitsNothing()
    {
        // Act
        var result = await Form().HandleAsync(Body(Sign(OtherUser, TestClock.Now)), Ct);

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, result.Status);
        _attempts.VerifyNothingSubmitted();
    }

    [Fact]
    public async Task HandleAsync_WhenAttemptIdDiffers_ReturnsForbidden()
    {
        // Act
        var result = await Form().HandleAsync(Body(attempt: "attempt-guess"), Ct);

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, result.Status);
        _attempts.VerifyNothingSubmitted();
    }

    [Fact]
    public async Task HandleAsync_WhenChatWasUnboundAfterAttemptStarted_ReturnsForbidden()
    {
        // Arrange
        _bound = [OtherUser];

        // Act
        var result = await Form().HandleAsync(Body(), Ct);

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, result.Status);
        _attempts.VerifyNothingSubmitted();
    }

    [Fact]
    public async Task HandleAsync_WhenAttemptExpired_ReturnsForbidden()
    {
        // Arrange
        _time.Advance(LoginInbox.AttemptLifetime);

        // Act
        var result = await Form().HandleAsync(Body(Sign(Owner, _time.GetUtcNow())), Ct);

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, result.Status);
        _attempts.VerifyNothingSubmitted();
    }

    [Fact]
    public async Task HandleAsync_WhenNoSignInIsRunning_ReturnsForbidden()
    {
        // Arrange
        _attempts.SetupRunning(null);

        // Act
        var result = await Form().HandleAsync(Body(), Ct);

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, result.Status);
    }

    [Fact]
    public async Task HandleAsync_WhenStoreRefusesSubmission_ReturnsConflict()
    {
        // The store refuses an attempt that used up its submissions (BlobLoginAttemptStoreTests).
        // Arrange
        _attempts.Setup(a => a.TrySubmitAsync(It.IsAny<string>(), It.IsAny<LoginSubmission>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        // Act
        var result = await Form().HandleAsync(Body(), Ct);

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, result.Status);
    }

    [Theory]
    [InlineData("12a45", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    [InlineData(null, "not a phone")]
    public async Task HandleAsync_WhenInputIsNeitherPhoneNorCodeNorProof_ReturnsBadRequest(string? code, string? phone)
    {
        // Act
        var result = await Form().HandleAsync(Body(code: code, phone: phone), Ct);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, result.Status);
        _attempts.VerifyNothingSubmitted();
    }

    [Fact]
    public async Task HandleAsync_WhenBodyIsOverSizeLimit_ReturnsBadRequestWithoutParsing()
    {
        // Arrange
        var body = new MemoryStream(Encoding.UTF8.GetBytes(new string(' ', LoginForm.MaxBodyBytes + 1)));

        // Act
        var result = await Form().HandleAsync(body, Ct);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, result.Status);
        _attempts.Verify(a => a.GetAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task HandleAsync_WhenBodyIsNotJson_ReturnsBadRequest()
    {
        // Act
        var result = await Form().HandleAsync(new MemoryStream("code=12345"u8.ToArray()), Ct);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, result.Status);
    }
}
