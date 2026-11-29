using Hkmp.Networking.Packet;

namespace UltimateChickenKnight.Mp.Data;

public class GameInfoPacket : IPacketData
{
    public bool Complete;
    public string Config = string.Empty;
    public int WinPoints;
    public int FirstPoints;
    public int TargetPoints;

    public void WriteData(IPacket packet)
    {
        packet.Write(Config);
        packet.Write(Complete);
        packet.Write(WinPoints);
        packet.Write(FirstPoints);
        packet.Write(TargetPoints);
    }

    public void ReadData(IPacket packet)
    {
        Config = packet.ReadString();
        Complete = packet.ReadBool();
        WinPoints = packet.ReadInt();
        FirstPoints = packet.ReadInt();
        TargetPoints = packet.ReadInt();
    }

    public bool IsReliable => true;
    public bool DropReliableDataIfNewerExists => false;
}