using PostAgent.Login;

namespace PostAgent.Tests.Fakes;

internal sealed class ScriptedUserLoginFactory(ScriptedUserLogin login) : IUserLoginFactory
{
    public int Created { get; private set; }

    public IUserLogin Create()
    {
        Created++;
        return login;
    }
}
