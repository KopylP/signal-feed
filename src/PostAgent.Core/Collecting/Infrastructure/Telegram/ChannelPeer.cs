using TL;

namespace PostAgent.Collecting.Infrastructure.Telegram;

// What Telegram needs to address a channel without resolving its username: its id and the access hash this account got for it.
public sealed record ChannelPeer(long Id, long AccessHash)
{
    public static ChannelPeer Of(Channel channel) => new(channel.id, channel.access_hash);

    public InputChannel ToInputChannel() => new(Id, AccessHash);
}
