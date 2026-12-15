using System;
using BrilliantSkies.Core.Logger;
using BrilliantSkies.Modding;
using BrilliantSkies.Ui.Consoles;
using HarmonyLib;

namespace TTHPotateUI
{
    // Own mod folder; depends on "To the Horizon" only so its Harmony is loaded first.
    public class UiPlugin : GamePlugin
    {
        public string name => "TTH Potate UI";
        public Version version => new Version(1, 0, 0);

        public void OnLoad()
        {
            var harmony = new Harmony("com.potate.tthui");
            try
            {
                harmony.Patch(AccessTools.Method(typeof(ConsoleWindow), nameof(ConsoleWindow.OnGui)),
                    prefix: new HarmonyMethod(typeof(EscMenu), nameof(EscMenu.Prefix)));
                AdvLogger.LogInfo("TTH POTATE UI - on: launcher-style Escape menu", (LogOptions)0);
            }
            catch (Exception ex) { AdvLogger.LogError("TTH POTATE UI - Escape menu patch failed: " + ex.Message, (LogOptions)0); }
            try
            {
                Theme.Install(harmony);
                AdvLogger.LogInfo("TTH POTATE UI - on: launcher theme for every menu", (LogOptions)0);
            }
            catch (Exception ex) { AdvLogger.LogError("TTH POTATE UI - theme patch failed: " + ex.Message, (LogOptions)0); }
            try
            {
                // The game's own rain loop is very loud and the FX mod plays its own rain: keep the game's silent.
                harmony.Patch(AccessTools.Method(typeof(BrilliantSkies.Environments.Skies.Effects.SoundFx), "Update"),
                    postfix: new HarmonyMethod(typeof(UiPlugin), nameof(MuteRain)));
            }
            catch (Exception ex) { AdvLogger.LogError("TTH POTATE UI - rain mute failed: " + ex.Message, (LogOptions)0); }
            try
            {
                MapList.Install(harmony);
            }
            catch (Exception ex)
            {
                AdvLogger.LogError("TTH POTATE UI - map list failed: " + ex.Message, (LogOptions)0);
            }
        }

        private static readonly System.Reflection.FieldInfo RainSource =
            AccessTools.Field(typeof(BrilliantSkies.Environments.Skies.Effects.SoundFx), "_rainSfx");
        private static void MuteRain(object __instance)
        {
            if (RainSource?.GetValue(__instance) is UnityEngine.AudioSource a) a.volume = 0f;
        }

        public void OnSave() { }
    }
}
