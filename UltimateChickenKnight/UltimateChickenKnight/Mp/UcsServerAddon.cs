using System;
using System.Collections.Generic;
using System.Linq;
using Hkmp.Api.Command;
using Hkmp.Api.Command.Server;
using Hkmp.Api.Server;
using Hkmp.Api.Server.Networking;
using Modding;
using UltimateChickenKnight.Mp.Data;
using Architect.Utils;

namespace UltimateChickenKnight.Mp;

public class UcsServerAddon : ServerAddon
{
    private const string INVALID_USE = "Invalid usage: </ucs> <start|stop>" +
                                       "\nOr: </ucs> <tp|tph> <player>" +
                                       "\nOr: </ucs> extend <count>";
    
    private static IServerApi _serverApi;
    private static IServerAddonNetworkSender<PacketId> _networkSender;

    private static readonly Dictionary<string, UcsServerScene> Scenes = [];

    private static readonly Dictionary<ushort, string> Pfps = [];
    
    public override void Initialize(IServerApi serverApi)
    {
        _serverApi = serverApi;
        _networkSender = serverApi.NetServer.GetNetworkSender<PacketId>(this);
        
        _serverApi.CommandManager.RegisterCommand(new TogglePlayingCommand());

        var netReceiver = serverApi.NetServer.GetNetworkReceiver<PacketId>(this,
            id => id.GetData());serverApi.ServerManager.PlayerDisconnectEvent += player =>
        {
            if (Scenes.TryGetValue(player.CurrentScene, out var scene))
            {
                scene.Won.Remove(player.Id);
                scene.CheckRoundOver();

                scene.Selected.Remove(player.Id);
                if (scene.Selected.Count >= GetPlayers(scene.SceneName).Length)
                {
                    _networkSender.SendSingleData(PacketId.DidSelect, new PickObjectPacket
                    {
                        FinishSelect = true
                    }, GetPlayers(player.CurrentScene));
                }
                
                scene.Placed.Remove(player.Id);
                if (scene.Placed.Count >= GetPlayers(scene.SceneName).Length)
                {
                    _networkSender.SendSingleData(PacketId.DidPlace, new PlacePacket
                    {
                        FinishPlace = true
                    }, GetPlayers(player.CurrentScene));
                }
            }
        };
        
        netReceiver.RegisterPacketHandler<PickObjectPacket>(PacketId.DidSelect, (id, packet) =>
        {
            if (!GetScene(id, out var scene)) return;
            scene.Selected.Add(id);
            if (scene.Selected.Count >= GetPlayers(scene.SceneName).Length)
            {
                packet.FinishSelect = true;
                scene.Selected.Clear();
                scene.Placed.Clear();
                scene.Won.Clear();
            }
            _networkSender.SendSingleData(PacketId.DidSelect, packet, GetPlayers(scene.SceneName));
        });
        
        netReceiver.RegisterPacketHandler<PlacePacket>(PacketId.DidPlace, (id, packet) =>
        {
            if (!GetScene(id, out var scene)) return;
            scene.Placed.Add(id);
            packet.Id = id;
            if (scene.Placed.Count >= GetPlayers(scene.SceneName).Length)
            {
                packet.FinishPlace = true;
                scene.Editing = false;
                scene.Placed.Clear();
                scene.Selected.Clear();
                scene.Won.Clear();
            }
            _networkSender.SendSingleData(PacketId.DidPlace, packet, GetPlayers(scene.SceneName));
        });
        
        netReceiver.RegisterPacketHandler<GameInfoPacket>(PacketId.GameInfo, (id, packet) =>
        {
            if (!GetScene(id, out var scene)) return;
            scene.WinPoints = packet.WinPoints;
            scene.FirstPoints = packet.FirstPoints;
            scene.TargetPoints = packet.TargetPoints;
            _networkSender.SendSingleData(PacketId.GameInfo, packet, GetPlayers(scene.SceneName));
        });
        
        netReceiver.RegisterPacketHandler<CursorInfoPacket>(PacketId.CursorInfo, (id, packet) =>
        {
            if (!GetScene(id, out var scene)) return;
            packet.Id = id;
            _networkSender.SendSingleData(PacketId.CursorInfo, packet, GetPlayers(scene.SceneName, id));
        });
        
        netReceiver.RegisterPacketHandler<RoundInfoPacket>(PacketId.RoundInfo, (id, packet) =>
        {
            if (!GetScene(id, out var scene)) return;
            scene.Won[id] = packet.Won;
            if (packet.Won && !scene.HasFirst)
            {
                scene.HasFirst = true;
                scene.First = id;
            }
            Pfps[id] = packet.UserPfp;
            scene.CheckRoundOver();
        });
    }
    
    private static void ToEditor(UcsServerScene scene)
    {
        scene.Selected.Clear();
        scene.Placed.Clear();
        Dictionary<ushort, string> winText = [];
        var over = false;
        foreach (var (id, won) in scene.Won)
        {
            var adding = "";
            scene.Wins[id] = scene.Wins.GetValueOrDefault(id, 0);
            if (won)
            {
                scene.Wins[id] += scene.WinPoints;
                adding += $"Finished +{scene.WinPoints}";
                if (scene.First == id)
                {
                    scene.Wins[id] += scene.FirstPoints;
                    adding += $"\nWinner +{scene.FirstPoints}";
                }

                if (scene.Wins[id] >= scene.TargetPoints)
                {
                    scene.Wins[id] = scene.TargetPoints;
                    over = true;
                }
            }

            winText[id] = adding;
        }

        scene.HasFirst = false;
        scene.Won.Clear();
        scene.Editing = true;
        _networkSender.SendSingleData(PacketId.RoundComplete, new RoundCompletePacket
        {
            UserInfo = scene.Wins.Select(i => 
                    (_serverApi.ServerManager.GetPlayer(i.Key)?.Username ?? "", 
                        Pfps.GetValueOrDefault(i.Key, ""),
                        i.Value,
                        winText.GetValueOrDefault(i.Key, "")))
                .ToList(),
            Seed = Random.Next(),
            PlayerCount = GetPlayers(scene.SceneName).Length,
            Over = over
        }, GetPlayers(scene.SceneName));
        
        if (over) Scenes.Remove(scene.SceneName);
    }
    
    protected override string Name => "UltimateChickenKnight";
    protected override string Version => UltimateChickenKnight.Version;
    public override bool NeedsNetwork => true;

    private static readonly Random Random = new();

    public class TogglePlayingCommand : IServerCommand
    {
        public string Trigger => "/ucs";
        public string[] Aliases => [];
        
        public void Execute(ICommandSender commandSender, string[] arguments)
        {
            if (commandSender is not IPlayerCommandSender sender
                || !_serverApi.ServerManager.TryGetPlayer(sender.Id, out var player))
            {
                commandSender.SendMessage("Command can only be run by a player");
                return;
            }
            if (arguments.Length < 2)
            {
                commandSender.SendMessage(INVALID_USE);
                return;
            }
            switch (arguments[1])
            {
                case "start":
                    // Start
                    if (Scenes.ContainsKey(player.CurrentScene))
                    {
                        commandSender.SendMessage("Game has already started, run /ucs stop to stop");
                        return;
                    }

                    if (player.CurrentScene.IsNullOrWhiteSpace())
                    {
                        commandSender.SendMessage("Server is missing scene info, try moving a bit");
                        return;
                    }

                    Scenes.Add(player.CurrentScene, new UcsServerScene(player.CurrentScene));
                    
                    _networkSender.SendSingleData(PacketId.GameInfo, new GameInfoPacket
                    {
                        Complete = false
                    }, player.Id);
                    _networkSender.SendSingleData(PacketId.StartStop, new TogglePlayingPacket
                    {
                        Playing = true,
                        Scene = player.CurrentScene,
                        Seed = Random.Next(),
                        PlayerCount = GetPlayers(player.CurrentScene).Length
                    }, GetPlayers(player.CurrentScene));
                    commandSender.SendMessage("Starting Ultimate Chicken Knight!");
                    break;
                case "stop":
                    // Stop
                    if (player.CurrentScene.IsNullOrWhiteSpace())
                    {
                        commandSender.SendMessage("Server is missing scene info, try moving a bit");
                        return;
                    }
                    
                    if (!Scenes.ContainsKey(player.CurrentScene))
                    {
                        commandSender.SendMessage("Game is not running, run /ucs start to start");
                        return;
                    }

                    StopGame(player.CurrentScene);
                    commandSender.SendMessage("Stopping Ultimate Chicken Knight!");
                    break;
                case "tph":
                case "tp":
                    if (arguments.Length != 3)
                    {
                        commandSender.SendMessage(INVALID_USE);
                        return;
                    }

                    var tp = player;
                    var tpto = _serverApi.ServerManager.Players
                        .FirstOrDefault(p => p.Username == arguments[2]);
                    if (tpto == null) return;

                    if (arguments[1] == "tph")
                    {
                        (tp, tpto) = (tpto, tp);
                    }

                    if (tpto.CurrentScene.IsNullOrWhiteSpace())
                    {
                        commandSender.SendMessage("Server is missing scene info, try moving a bit");
                        return;
                    }
                    
                    _networkSender.SendSingleData(PacketId.Teleport, new TeleportPacket
                    {
                        Scene = tpto.CurrentScene
                    }, tp.Id);
                    
                    commandSender.SendMessage($"Teleporting {tp.Username} to {tpto.CurrentScene}");
                    break;
                case "extend":
                    if (arguments.Length != 3 || !int.TryParse(arguments[2], out var num))
                    {
                        commandSender.SendMessage(INVALID_USE);
                        return;
                    }
                    
                    _networkSender.SendSingleData(PacketId.Extend, new ExtendPacket
                    {
                        Amount = num
                    }, GetPlayers(player.CurrentScene));
                    if (Scenes.TryGetValue(player.CurrentScene, out var scene)) 
                        scene.TargetPoints += num;
                    
                    break;
                default:
                    commandSender.SendMessage(INVALID_USE);
                    return;
            }
        }
        
        public bool AuthorizedOnly => true;
    }

    private static void StopGame(string scene)
    {
        Scenes.Remove(scene);
        _networkSender.SendSingleData(PacketId.StartStop, new TogglePlayingPacket
        {
            Playing = false,
            Scene = scene,
            Seed = Random.Next(),
            PlayerCount = GetPlayers(scene).Length
        }, GetPlayers(scene));
    }

    private static bool GetScene(ushort id, out UcsServerScene scene)
    {
        return Scenes.TryGetValue(_serverApi.ServerManager.GetPlayer(id)!.CurrentScene, out scene);
    }

    private static ushort[] GetPlayers(string scene) => _serverApi.ServerManager.Players
        .Where(p => p.CurrentScene == scene).Select(p => p.Id).ToArray();

    private static ushort[] GetPlayers(string scene, ushort id) => _serverApi.ServerManager.Players
        .Where(p => p.CurrentScene == scene).Select(p => p.Id).Where(i => i != id)
        .ToArray();
    
    private class UcsServerScene(string name)
    {
        public readonly string SceneName = name;

        public bool Editing;
        public readonly List<ushort> Selected = [];
        public readonly List<ushort> Placed = [];

        public int WinPoints = 10;
        public int FirstPoints = 5;
        public int TargetPoints = 1000;
        
        public readonly Dictionary<ushort, int> Wins = [];
        public readonly Dictionary<ushort, bool> Won = [];
        public ushort First;
        public bool HasFirst;

        public void CheckRoundOver()
        {
            if (Won.Count >= GetPlayers(SceneName).Length && !Editing) ToEditor(this);
        }
    }
}
