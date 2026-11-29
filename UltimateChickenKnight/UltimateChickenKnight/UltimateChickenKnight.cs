using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Modding;
using System.Reflection;
using Architect.Objects.Categories;
using Architect.Sharer.States;
using Hkmp.Api.Client;
using Hkmp.Api.Server;
using Satchel.BetterMenus;
using Satchel.BetterMenus.Config;
using UltimateChickenKnight.Mp;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UltimateChickenKnight;

internal class UltimateChickenKnight()
    : Mod("UltimateChickenKnight"), 
        IGlobalSettings<UcsConfig>,
        ICustomMenuMod
{
    public static Category Arena;
    internal static UltimateChickenKnight Instance { get; private set; }
    private UckManager _manager;
    
    public static string Version => Instance.GetVersion();

    public override string GetVersion()
    {
        return Assembly.GetExecutingAssembly().GetName().Version.ToString();
    }

    public override List<(string, string)> GetPreloadNames()
    {
        Arena = Categories.RegisterCategory("UCS Arena", -1);
        UcsObjects.Init();
        return [];
    }

    public override void Initialize(Dictionary<string, Dictionary<string, GameObject>> preloadedObjects)
    {
        Log("Initializing");

        Instance = this;

        Log("Initialized");
        
        var managerObj = new GameObject("[UCK] Manager");
        Object.DontDestroyOnLoad(managerObj);
        _manager = managerObj.AddComponent<UckManager>();
            
        ClientAddon.RegisterAddon(new UcsClientAddon());
        ServerAddon.RegisterAddon(new UcsServerAddon());

        UcsEditManager.Init();
        UcsEditorUI.Init();
        UcsRoundManager.Init();

        StartCoroutine(Account.PrepareUserInfo());
    }

    public void StartCoroutine(IEnumerator routine)
    {
        _manager.StartCoroutine(routine);
    }

    public class UckManager : MonoBehaviour
    {
        private void Update() => UcsEditManager.Update();
    }

    public UcsConfig Settings { get; set; } = new();

    public void OnLoadGlobal(UcsConfig s)
    {
        Settings = s;
    }

    public UcsConfig OnSaveGlobal()
    {
        return Settings;
    }
    
    private Menu _menuRef;

    public MenuScreen GetMenuScreen(MenuScreen modListMenu, ModToggleDelegates? toggleDelegates)
    {
        return (_menuRef ??= new Menu(
            name: "Ultimate Chicken Knight", 
            elements: [
                new HorizontalOption(
                    "Death Type",
                    "Whether a player should lose the round on damage, hazard damage or death", 
                    ["Damage", "Hazard", "Death"], 
                    i => Settings.deathType = (UcsConfig.DeathType)i, 
                    () => (int)Settings.deathType
                    ),
                new InputField(
                    "TargetPoints",
                    s => Settings.targetPoints = int.TryParse(s, out var n) ? n : 1000,
                    () => Settings.targetPoints.ToString(CultureInfo.InvariantCulture),
                    _config: InputFieldConfig.DefaultWholeNumber
                    ),
                new InputField(
                    "WinPoints",
                    s => Settings.winPoints = int.TryParse(s, out var n) ? n : 10,
                    () => Settings.winPoints.ToString(CultureInfo.InvariantCulture),
                    _config: InputFieldConfig.DefaultWholeNumber
                    ),
                new InputField(
                    "FirstPoints",
                    s => Settings.firstPoints = int.TryParse(s, out var n) ? n : 5,
                    () => Settings.firstPoints.ToString(CultureInfo.InvariantCulture),
                    _config: InputFieldConfig.DefaultWholeNumber
                    )
            ]
        )).GetMenuScreen(modListMenu);
    }

    public bool ToggleButtonInsideMenu => false;
}