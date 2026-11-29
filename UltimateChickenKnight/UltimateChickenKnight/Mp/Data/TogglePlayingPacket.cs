using Hkmp.Networking.Packet;

namespace UltimateChickenKnight.Mp.Data;

public class TogglePlayingPacket : IPacketData
{
    public bool Playing;
    public string Scene;
    public int Seed;
    public int PlayerCount;
    
    public void WriteData(IPacket packet)
    {
        packet.Write(Playing);
        packet.Write(Scene);
        packet.Write(Seed);
        packet.Write(PlayerCount);
    }

    public void ReadData(IPacket packet)
    {
        Playing = packet.ReadBool();
        Scene = packet.ReadString();
        Seed = packet.ReadInt();
        PlayerCount = packet.ReadInt();
    }

    public bool IsReliable => true;
    public bool DropReliableDataIfNewerExists => false;
}