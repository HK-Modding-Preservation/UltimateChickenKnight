using Hkmp.Networking.Packet;

namespace UltimateChickenKnight.Mp.Data;

public class ExtendPacket : IPacketData
{
    public int Amount;
    
    public void WriteData(IPacket packet)
    {
        packet.Write(Amount);
    }

    public void ReadData(IPacket packet)
    {
        Amount = packet.ReadInt();
    }

    public bool IsReliable => true;
    public bool DropReliableDataIfNewerExists => false;
}