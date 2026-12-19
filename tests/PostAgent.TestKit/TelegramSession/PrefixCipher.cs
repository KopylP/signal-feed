using System.Security.Cryptography;
using System.Text;
using PostAgent.Shared.TelegramSession;

namespace PostAgent.TestKit.TelegramSession;

// Stands in for the Key Vault cipher (ADR-0017): "seals" by prefixing the purpose, so a test sees what went through it and
// under which blob name; opening data sealed for another purpose, or never sealed, fails as the real cipher does.
public sealed class PrefixCipher : ISessionCipher
{
    public bool Encrypts => true;

    public static byte[] Seal(byte[] plaintext, string purpose) => [.. Prefix(purpose), .. plaintext];

    public Task<byte[]> ProtectAsync(byte[] plaintext, string purpose, CancellationToken ct) => Task.FromResult(Protect(plaintext, purpose));

    public byte[] Protect(byte[] plaintext, string purpose) => Seal(plaintext, purpose);

    public Task<byte[]> UnprotectAsync(byte[] data, string purpose, CancellationToken ct)
    {
        var prefix = Prefix(purpose);
        return data.AsSpan().StartsWith(prefix)
            ? Task.FromResult(data[prefix.Length..])
            : Task.FromException<byte[]>(new CryptographicException("The data was not sealed for this purpose."));
    }

    private static byte[] Prefix(string purpose) => Encoding.UTF8.GetBytes($"sealed:{purpose}:");
}
