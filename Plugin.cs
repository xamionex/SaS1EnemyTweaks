using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Timers;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.NET.Common;

namespace SaS1EnemyTweaks;

[BepInPlugin(PluginInfo.PluginGuid, PluginInfo.PluginName, PluginInfo.PluginVersion)]
[BepInDependency("amione.SaS1ModOptions", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("LeonUzumakiX.SaSTogether", BepInDependency.DependencyFlags.SoftDependency)]
public class SaS1EnemyTweaks : BasePlugin
{
    internal static SaS1EnemyTweaks Instance;

    internal static ConfigEntry<float> HpMultiplier;
    internal static ConfigEntry<float> DamageMultiplier;
    internal static ConfigEntry<bool> AffectBosses;
    internal static ConfigEntry<bool> EnableCoopHpScaling;
    internal static ConfigEntry<float> EnemyHpPerPlayer;
    internal static ConfigEntry<float> BossHpPerPlayer;
    internal static ConfigEntry<float> EnemyLootMultiplier;
    internal static ConfigEntry<float> EnemyRunSpeedMultiplier;
    internal static ConfigEntry<float> EnemyHoverSpeedMultiplier;
    internal static ConfigEntry<float> EnemyHoverAccelerationMultiplier;
    internal static ConfigEntry<float> EnemyPoiseMultiplier;
    internal static ConfigEntry<float> EnemyPoiseDamageMultiplier;
    internal static ConfigEntry<bool> EnemiesPassThroughEachOther;

    private FileSystemWatcher _configWatcher;
    private Timer _debounceTimer;

    public override void Load()
    {
        Instance = this;

        HpMultiplier = Config.Bind("Scaling", "HpMultiplier", 1f,
            new ConfigDescription("Health multiplier for regular enemies. 1 is vanilla.",
                new AcceptableValueRange<float>(0.1f, 10f)));
        DamageMultiplier = Config.Bind("Scaling", "DamageMultiplier", 1f,
            new ConfigDescription("Damage multiplier for regular enemy attacks. 1 is vanilla.",
                new AcceptableValueRange<float>(0.1f, 10f)));
        AffectBosses = Config.Bind("Scaling", "AffectBosses", false,
            "Apply the HP, damage, run speed, poise and poise damage multipliers to bosses and boss adds as well. BossHpPerPlayer is independent and always applies to bosses and boss adds.");
        EnemyLootMultiplier = Config.Bind("Scaling", "EnemyLootMultiplier", 1f,
            new ConfigDescription("Multiplier for monster material drop chances and the silver amount. 1 is vanilla. Stacks with the SaS1Tweaks DropRateMultiplier.",
                new AcceptableValueRange<float>(0f, 10f)));
        EnemyRunSpeedMultiplier = Config.Bind("Scaling", "EnemyRunSpeedMultiplier", 1f,
            new ConfigDescription("Run speed multiplier for regular enemies. 1 is vanilla.",
                new AcceptableValueRange<float>(0.1f, 10f)));
        EnemyHoverSpeedMultiplier = Config.Bind("Scaling", "EnemyHoverSpeedMultiplier", 1f,
            new ConfigDescription("Hover max speed multiplier for enemies. 1 is vanilla.",
                new AcceptableValueRange<float>(0.1f, 10f)));
        EnemyHoverAccelerationMultiplier = Config.Bind("Scaling", "EnemyHoverAccelerationMultiplier", 1f,
            new ConfigDescription("Hover acceleration multiplier for enemies. 1 is vanilla.",
                new AcceptableValueRange<float>(0.1f, 10f)));
        EnemyPoiseMultiplier = Config.Bind("Scaling", "EnemyPoiseMultiplier", 1f,
            new ConfigDescription("Max poise multiplier for regular enemies. 1 is vanilla.",
                new AcceptableValueRange<float>(0f, 10f)));
        EnemyPoiseDamageMultiplier = Config.Bind("Scaling", "EnemyPoiseDamageMultiplier", 1f,
            new ConfigDescription("Poise damage multiplier for regular enemy attacks. 1 is vanilla.",
                new AcceptableValueRange<float>(0f, 10f)));
        EnableCoopHpScaling = Config.Bind("Enemy HP Scaling", "EnableCoopHpScaling", false,
            "Apply the per-player enemy and boss HP scaling in co-op. When off, enemies keep the vanilla co-op HP multiplier. Default off so co-op does not make enemies harder unless you opt in.");
        EnemyHpPerPlayer = Config.Bind("Enemy HP Scaling", "EnemyHpPerPlayer", 0.75f,
            new ConfigDescription("Used only when Enable Co-op HP Scaling is on. Extra regular enemy max HP per additional player, on top of the vanilla co-op multiplier. 0.75 means +75% per extra player. Default matches SaS2.",
                new AcceptableValueRange<float>(0f, 10f)));
        BossHpPerPlayer = Config.Bind("Enemy HP Scaling", "BossHpPerPlayer", 1f,
            new ConfigDescription("Used only when Enable Co-op HP Scaling is on. Extra boss and boss-add max HP per additional player, on top of the vanilla co-op multiplier. 1 means +100% per extra player. Default matches SaS2.",
                new AcceptableValueRange<float>(0f, 10f)));
        EnemiesPassThroughEachOther = Config.Bind("Collision", "EnemiesPassThroughEachOther", false,
            "Regular enemies pass through each other instead of pushing each other apart. Bosses and boss adds stay solid, and player and NPC collision is unchanged.");

        Config.Remove(new ConfigDefinition("Behavior", "EnemyHostility"));

        HookMatchmakingGuard(Config);
        StartConfigWatcher();

        var modOptionsType = Type.GetType("SaS1ModOptions.SaS1ModOptions, amione.SaS1ModOptions");
        if (modOptionsType != null)
        {
            TryRegisterModOptions();
            Log.LogInfo("Registered configs with SaS1ModOptions.");
        }
        else
        {
            Log.LogInfo("SaS1ModOptions not present, config file only.");
        }

        HarmonyInstance.PatchAll();
        Log.LogInfo(PluginInfo.PluginName + " v" + PluginInfo.PluginVersion + " loaded.");
    }

    private void StartConfigWatcher()
    {
        var configDirectory = Path.GetDirectoryName(Config.ConfigFilePath);
        var configFileName = Path.GetFileName(Config.ConfigFilePath);
        if (string.IsNullOrEmpty(configDirectory) || string.IsNullOrEmpty(configFileName))
            return;

        _configWatcher = new FileSystemWatcher(configDirectory, configFileName)
        {
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size,
            EnableRaisingEvents = true
        };
        _configWatcher.Changed += OnConfigFileChanged;

        _debounceTimer = new Timer(1000.0) { AutoReset = false };
        _debounceTimer.Elapsed += OnConfigReload;
    }

    private void OnConfigFileChanged(object sender, FileSystemEventArgs e)
    {
        if (_debounceTimer == null)
            return;

        _debounceTimer.Stop();
        _debounceTimer.Start();
    }

    private void OnConfigReload(object sender, ElapsedEventArgs e)
    {
        try
        {
            Config.Reload();
            Log.LogInfo("Configuration reloaded.");
        }
        catch (Exception ex)
        {
            Log.LogError("Configuration reload failed: " + ex);
        }
    }

    /// <summary>
    ///     Every Enemy Tweaks entry changes the shared world, so any non-default value tells
    ///     SaSTogether to keep random players out until the game restarts.
    /// </summary>
    private static void HookMatchmakingGuard(ConfigFile configFile)
    {
        var settings = new Dictionary<ConfigEntryBase, string>
        {
            { HpMultiplier, "EnemyTweaks Enemy HP Multiplier" },
            { DamageMultiplier, "EnemyTweaks Enemy Damage Multiplier" },
            { AffectBosses, "EnemyTweaks Affect Bosses" },
            { EnemyLootMultiplier, "EnemyTweaks Enemy Loot Multiplier" },
            { EnemyRunSpeedMultiplier, "EnemyTweaks Enemy Run Speed Multiplier" },
            { EnemyHoverSpeedMultiplier, "EnemyTweaks Enemy Hover Speed Multiplier" },
            { EnemyHoverAccelerationMultiplier, "EnemyTweaks Enemy Hover Acceleration Multiplier" },
            { EnemyPoiseMultiplier, "EnemyTweaks Enemy Poise Multiplier" },
            { EnemyPoiseDamageMultiplier, "EnemyTweaks Enemy Poise Damage Multiplier" },
            { EnableCoopHpScaling, "EnemyTweaks Enable Co-op HP Scaling" },
            { EnemyHpPerPlayer, "EnemyTweaks Enemy HP Per Player" },
            { BossHpPerPlayer, "EnemyTweaks Boss HP Per Player" },
            { EnemiesPassThroughEachOther, "EnemyTweaks Enemies Pass Through Each Other" },
        };

        SaSTogetherBridge.Hook(configFile, PluginInfo.PluginGuid, settings);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void TryRegisterModOptions()
    {
        SaS1ModOptions.SaS1ModOptions.RegisterConfig(HpMultiplier, "Enemy Tweaks", "Scaling", "Enemy HP Multiplier", 1,
            false, null, true);
        SaS1ModOptions.SaS1ModOptions.RegisterConfig(DamageMultiplier, "Enemy Tweaks", "Scaling",
            "Enemy Damage Multiplier", 2, false, null, true);
        SaS1ModOptions.SaS1ModOptions.RegisterConfig(AffectBosses, "Enemy Tweaks", "Scaling", "Affect Bosses", 3);
        SaS1ModOptions.SaS1ModOptions.RegisterConfig(EnemyLootMultiplier, "Enemy Tweaks", "Scaling",
            "Enemy Loot Multiplier", 4, false, null, true);
        SaS1ModOptions.SaS1ModOptions.RegisterConfig(EnemyRunSpeedMultiplier, "Enemy Tweaks", "Scaling",
            "Enemy Run Speed Multiplier", 5, false, null, true);
        SaS1ModOptions.SaS1ModOptions.RegisterConfig(EnemyHoverSpeedMultiplier, "Enemy Tweaks", "Scaling",
            "Enemy Hover Speed Multiplier", 8, false, null, true);
        SaS1ModOptions.SaS1ModOptions.RegisterConfig(EnemyHoverAccelerationMultiplier, "Enemy Tweaks",
            "Scaling", "Enemy Hover Acceleration Multiplier", 9, false, null, true);
        SaS1ModOptions.SaS1ModOptions.RegisterConfig(EnemyPoiseMultiplier, "Enemy Tweaks", "Scaling",
            "Enemy Poise Multiplier", 6, false, null, true);
        SaS1ModOptions.SaS1ModOptions.RegisterConfig(EnemyPoiseDamageMultiplier, "Enemy Tweaks", "Scaling",
            "Enemy Poise Damage Multiplier", 7, false, null, true);
        SaS1ModOptions.SaS1ModOptions.RegisterConfig(EnableCoopHpScaling, "Enemy Tweaks",
            "Enemy HP Scaling", "Enable Co-op HP Scaling", 1);
        // showAsPercent: 0.75 displays as 75% and 1 displays as 100% in Mod Options.
        SaS1ModOptions.SaS1ModOptions.RegisterConfig(EnemyHpPerPlayer, "Enemy Tweaks", "Enemy HP Scaling",
            "Enemy HP Per Player", 2, false, null, showAsPercent: true);
        SaS1ModOptions.SaS1ModOptions.RegisterConfig(BossHpPerPlayer, "Enemy Tweaks", "Enemy HP Scaling",
            "Boss HP Per Player", 3, false, null, showAsPercent: true);
        SaS1ModOptions.SaS1ModOptions.RegisterConfig(EnemiesPassThroughEachOther, "Enemy Tweaks", "Collision",
            "Enemies Pass Through Each Other", 1);
    }

    public override bool Unload()
    {
        if (_configWatcher != null)
        {
            _configWatcher.Dispose();
            _configWatcher = null;
        }

        if (_debounceTimer != null)
        {
            _debounceTimer.Dispose();
            _debounceTimer = null;
        }

        HarmonyInstance.UnpatchSelf();
        return true;
    }
}