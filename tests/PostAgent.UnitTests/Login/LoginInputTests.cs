using PostAgent.Login;

namespace PostAgent.UnitTests.Login;

public sealed class LoginInputTests
{
    private static readonly string A = Convert.ToBase64String(new byte[PasswordProof.ALength]);
    private static readonly string M1 = Convert.ToBase64String(new byte[PasswordProof.M1Length]);

    [Theory]
    [InlineData(null, "12345", null, "12345")]
    [InlineData(null, " 12 345 ", null, "12345")]
    [InlineData("+380 (67) 123-45-67", null, "+380671234567", null)]
    [InlineData("380671234567", null, "+380671234567", null)]
    public void Normalize_WithPhoneOrCode_ReturnsCleanSubmission(string? phone, string? code, string? expectedPhone, string? expectedCode)
    {
        // Act
        var submission = LoginInput.Normalize(phone, code, null, null);

        // Assert
        Assert.Equal(new LoginSubmission(expectedPhone, expectedCode, null), submission);
    }

    [Fact]
    public void Normalize_WithProofOfRightSize_ReturnsProof()
    {
        // Act
        var submission = LoginInput.Normalize(null, null, A, M1);

        // Assert
        Assert.NotNull(submission?.Proof);
        Assert.Equal(PasswordProof.ALength, submission.Proof.A.Length);
        Assert.Equal(PasswordProof.M1Length, submission.Proof.M1.Length);
    }

    [Theory]
    [InlineData(null, "")]
    [InlineData(null, "12a45")]
    [InlineData(null, "123")]
    [InlineData(null, "123456789")]
    [InlineData(null, "１２３４５")]
    [InlineData("+38 abc", null)]
    [InlineData("+123", null)]
    [InlineData("+1234567890123456", null)]
    public void Normalize_WithNeitherPhoneNorCode_ReturnsNull(string? phone, string? code)
    {
        // Act
        var submission = LoginInput.Normalize(phone, code, null, null);

        // Assert
        Assert.Null(submission);
    }

    [Theory]
    [InlineData("AAAA", "x")]
    [InlineData("not base64!", "AAAA")]
    [InlineData(null, "AAAA")]
    public void Normalize_WithMalformedProof_ReturnsNull(string? a, string? m1)
    {
        // Act
        var submission = LoginInput.Normalize(null, null, a, m1);

        // Assert
        Assert.Null(submission);
    }

    [Fact]
    public void Normalize_WithM1OfWrongSize_ReturnsNull()
    {
        // Act
        var submission = LoginInput.Normalize(null, null, A, "AAAA");

        // Assert
        Assert.Null(submission);
    }

    [Fact]
    public void MaskPhone_Always_KeepsOnlyCountryCodeAndLastTwoDigits()
    {
        // Act
        var masked = LoginInput.MaskPhone("+380671234567");

        // Assert
        Assert.Equal("+380•••••••67", masked);
    }
}
