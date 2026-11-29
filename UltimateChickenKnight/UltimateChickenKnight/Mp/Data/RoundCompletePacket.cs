using System.Collections.Generic;
using Newtonsoft.Json;
using Hkmp.Networking.Packet;

namespace UltimateChickenKnight.Mp.Data;

public class RoundCompletePacket : IPacketData
{
    public List<(string, string, int, string)> UserInfo;
    public int Seed;
    public int PlayerCount;
    public bool Over;
    
    public void WriteData(IPacket packet)
    {
        packet.Write(Seed);
        packet.Write(PlayerCount);
        packet.Write(JsonConvert.SerializeObject(UserInfo));
        packet.Write(Over);
    }

    public void ReadData(IPacket packet)
    {
        Seed = packet.ReadInt();
        PlayerCount = packet.ReadInt();
        UserInfo = JsonConvert.DeserializeObject<List<(string, string, int, string)>>(packet.ReadString());
        Over = packet.ReadBool();
    }

    public bool IsReliable => true;
    public bool DropReliableDataIfNewerExists => false;
}