using System;
using UnityEngine;

namespace UltimateChickenKnight;

[Serializable]
public class UcsConfig
{
    public static UcsConfig PersonalSettings => UltimateChickenKnight.Instance.Settings;
    
    public static UcsConfig CurrentSettings = new();
    
    public DeathType deathType = DeathType.Damage;
    public int targetPoints = 1000;
    public int winPoints = 10;
    public int firstPoints = 5;

    public static implicit operator string(UcsConfig config)
    {
        return JsonUtility.ToJson(config);
    }

    public static implicit operator UcsConfig(string s)
    {
        return JsonUtility.FromJson<UcsConfig>(s);
    }

    public enum DeathType
    {
        Damage,
        Hazard,
        Death
    }
}