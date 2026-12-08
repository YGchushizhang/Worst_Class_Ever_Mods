using Mirror;

namespace WeatherBroadcast;

/// <summary>房主 → 客户端：广播柱当前改播哪首天气音乐。</summary>
internal struct WeatherMusicSyncMessage : NetworkMessage
{
    public ulong pillarUID;

    public uint version;

    public string fileName;

    public static void Register()
    {
        Writer<WeatherMusicSyncMessage>.write = Write;
        Reader<WeatherMusicSyncMessage>.read = Read;
        NetworkClient.RegisterHandler<WeatherMusicSyncMessage>(OnClientMessage, requireAuthentication: false);
    }

    private static void Write(NetworkWriter writer, WeatherMusicSyncMessage message)
    {
        writer.WriteULong(message.pillarUID);
        writer.WriteUInt(message.version);
        writer.WriteString(message.fileName);
    }

    private static WeatherMusicSyncMessage Read(NetworkReader reader)
    {
        return new WeatherMusicSyncMessage
        {
            pillarUID = reader.ReadULong(),
            version = reader.ReadUInt(),
            fileName = reader.ReadString()
        };
    }

    private static void OnClientMessage(WeatherMusicSyncMessage message)
    {
        WeatherHost.Instance?.OnServerMusicSync(message);
    }
}
