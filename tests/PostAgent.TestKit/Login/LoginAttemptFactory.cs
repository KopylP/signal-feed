using PostAgent.Login;

namespace PostAgent.TestKit.Login;

// Sign-ins as /login starts them: one per chat, alive for LoginInbox.AttemptLifetime from TestClock.Now.
public static class LoginAttemptFactory
{
    public const string Id = "attempt-0123456789abcdef0123456789abcdef";

    public static LoginAttempt Running(long? chatId = null, string id = Id) =>
        new(id, chatId ?? TestChats.Owner, TestClock.Now + LoginInbox.AttemptLifetime);

    // A proof of the sizes the page sends; "good" decides which one the scripted Telegram accepts.
    public static PasswordProof Proof(bool good = true) =>
        new(new byte[PasswordProof.ALength], good ? new byte[PasswordProof.M1Length] : Enumerable.Repeat((byte)1, PasswordProof.M1Length).ToArray());

    public static PasswordChallenge Challenge(long srpId = 7) => new(srpId, 3, new byte[256], [1], [2], [3]);
}
