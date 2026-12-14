using System;
using System.Collections.Generic;
using System.Reflection;
using BrilliantSkies.Core.Logger;
using BrilliantSkies.Core.UiSounds;
using BrilliantSkies.FromTheDepths.Game;
using BrilliantSkies.FromTheDepths.Planets.Map;
using BrilliantSkies.Ui.Tips;
using HarmonyLib;
using UnityEngine;

namespace TTHFerchoUI
{
    // The map's fleet list (top left): a taller panel, and each fleet's vehicle list can be folded away with a
    // +/- button next to its name, so long fleets don't bury the screen. The game's own rows and buttons are kept.
    public static class MapList
    {
        private static readonly HashSet<Fleet> Folded = new HashSet<Fleet>();
        private static MethodInfo calcSize, showForces;
        private static bool broken;

        public static void Install(Harmony h)
        {
            calcSize = AccessTools.Method(typeof(ForceDisplayPanel), "CalcButtonSize");
            showForces = AccessTools.Method(typeof(ForceDisplayPanel), "DisplayForcesInFleetForMap");
            h.Patch(AccessTools.Method(typeof(ForceDisplayPanel), nameof(ForceDisplayPanel.StrategicMapViewWithForces)),
                prefix: new HarmonyMethod(typeof(MapList), nameof(FleetView)));
            foreach (var name in new[] { "GUI_DisplaySelectedFleetPanel", "GUI_DisplayMultipleFleets" })
                h.Patch(AccessTools.Method(typeof(StrategicMapControlActiveGUI), name), prefix: new HarmonyMethod(typeof(MapList), nameof(Taller)));
        }

        // The game gives the list 8 rows or half the screen; 14 rows or 70%.
        private static void Taller(ref Rect rect)
        {
            if (broken || !UiConfig.On) return;
            rect.height = Mathf.Min(rect.height * 14f / 8f, Screen.height * 0.7f);
        }

        private static bool FleetView(ForceDisplayPanel __instance, Rect rect, Fleet F)
        {
            if (broken || !UiConfig.On || calcSize == null || showForces == null) return true;
            try
            {
                calcSize.Invoke(__instance, null);
                var style = LazyLoader.ForceList.Get().STYLE_FleetName;
                bool open = !Folded.Contains(F);
                GUILayout.BeginArea(rect, new GUIContent(""));
                GUILayout.BeginHorizontal();
                if (GUILayout.Button(new GUIContent(open ? "-" : "+", "fold" + F.Id), style, GUILayout.Width(__instance.h)))
                {
                    if (open) Folded.Add(F); else Folded.Remove(F);
                    GUISoundManager.GetSingleton().PlayBeep();
                }
                if (GUI.tooltip == "fold" + F.Id) TipDisplayer.Instance.SetTip(new ToolTip(open ? "Hide this fleet's vehicles" : "Show this fleet's vehicles"));
                if (GUILayout.Button(new GUIContent(F.GetNameWithStatus(), F.Id.ToString()), style))
                {
                    GUISoundManager.GetSingleton().PlayBeep();
                    MapCameraControl.Instance.CentreOnGameWorldPosition(F.CurrentPosition);
                }
                if (GUI.tooltip == F.Id.ToString()) TipDisplayer.Instance.SetTip(F.GetToolTip());
                GUILayout.EndHorizontal();
                if (open) showForces.Invoke(__instance, new object[] { F.forces });
                GUILayout.EndArea();
                return false;
            }
            catch (Exception ex)
            {
                broken = true; // the game's own list from now on
                AdvLogger.LogError("TTH FERCHO UI - map list: " + ex.GetType().Name + ": " + ex.Message + "\n" + ex.StackTrace, (LogOptions)0);
                return false; // skip this one frame (layout half done); the game's own list from the next

            }
        }
    }
}
