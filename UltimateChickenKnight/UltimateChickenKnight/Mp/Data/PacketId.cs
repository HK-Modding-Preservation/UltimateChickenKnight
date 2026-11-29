using Hkmp.Networking.Packet;

namespace UltimateChickenKnight.Mp.Data;

public enum PacketId
{
    GameInfo,
    StartStop,
    RoundComplete,
    DidSelect,
    DidPlace,
    RoundInfo,
    CursorInfo,
    Teleport,
    Extend
}

public static class PacketIdExtension
{
    public static IPacketData GetData(this PacketId packetId)
    {
        return packetId switch
        {
            PacketId.GameInfo => new GameInfoPacket(),
            PacketId.StartStop => new TogglePlayingPacket(),
            PacketId.RoundComplete => new RoundCompletePacket(),
            PacketId.DidSelect => new PickObjectPacket(),
            PacketId.DidPlace => new PlacePacket(),
            PacketId.RoundInfo => new RoundInfoPacket(),
            PacketId.CursorInfo => new CursorInfoPacket(),
            PacketId.Teleport => new TeleportPacket(),
            PacketId.Extend => new ExtendPacket(),
            _ => null
        };
    }
}