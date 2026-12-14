using System;
using System.Collections.Generic;
using BrilliantSkies.Core.Logger;
using BrilliantSkies.Core.Timing;
using BrilliantSkies.Ui.Consoles.Styles;
using HarmonyLib;
using UnityEngine;
using static TTHFerchoUI.UiLook;

namespace TTHFerchoUI
{
    // The launcher look for every console menu (Options, AI, character sheet, mod menus...): after the game builds
    // its shared styles (ConsoleStyles.RunStyleBuild, again on every UI font-size or style change) we restyle them.
    // The game keeps its own layout and logic. HUD styles are left alone. Transparent styles stay transparent.
    public static class Theme
    {
        private static readonly Color Panel = new Color(0.086f, 0.106f, 0.141f, 0.98f);
        private static readonly Color Clear = new Color(0.086f, 0.106f, 0.141f, 0.86f);
        private static readonly Color Group = new Color(0.10f, 0.125f, 0.165f, 1f);
        private static readonly Color Red = new Color(0.25f, 0.09f, 0.10f, 1f);
        private static readonly Color RedLine = new Color(0.6f, 0.2f, 0.2f, 1f);

        private static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();
        private static bool broken;

        public static void Install(Harmony h)
        {
            // Mods load on a worker thread: only patch here, touch nothing of Unity's.
            h.Patch(AccessTools.Method(typeof(ConsoleStyles), "RunStyleBuild"), postfix: new HarmonyMethod(typeof(Theme), nameof(Apply)));
            GameEvents.StartEvent.RegWithEvent((Action)OnStart, false);
        }

        // On the main thread: if the styles were built before we patched, ask for a rebuild so our postfix runs.
        // Never create them here (ConsoleStyles.Instance would load resources).
        private static void OnStart()
        {
            GameEvents.StartEvent.UnregWithEvent((Action)OnStart);
            var built = AccessTools.Field(typeof(ConsoleStyles), "_instance").GetValue(null);
            if (built != null) AccessTools.Field(typeof(ConsoleStyles), "_resourceDirty").SetValue(built, true);
        }

        private static void Apply(ConsoleStyles __instance)
        {
            if (broken) return;
            try
            {
                var s = (SO_BuiltUi)AccessTools.Field(typeof(ConsoleStyles), "_styles").GetValue(__instance);
                Restyle(s);
            }
            catch (Exception ex)
            {
                broken = true; // the game's own look from now on (until the next rebuild, which we then skip)
                AdvLogger.LogError("TTH FERCHO UI - theme: " + ex.GetType().Name + ": " + ex.Message + "\n" + ex.StackTrace, (LogOptions)0);
            }
        }

        private static void Restyle(SO_BuiltUi s)
        {
            // Windows and panels.
            Box(s.Windows.Header, Panel, Line, bold: true);      // GUI.Window style: the whole window and its title
            Box(s.Windows.ConsoleWindow, Panel, Line);
            Box(s.Windows.ConsoleWindowOpaque, Panel, Line);
            Box(s.Windows.ConsoleWindowTransparent, Clear, Line);
            Box(s.Windows.Resizer, Field, Line, text: Muted);
            Box(s.Windows.Input, Field, Line, hover: Amber);
            Box(s.Windows.Outcome, Field, Line);
            Box(s.Choices.DropDownList, Panel, Line);
            Box(s.Tooltip.BoxStyle, Panel, Line);
            Box(s.Tooltip.TextStyle, Panel, Line);

            // Buttons: dark box, lighter with an amber border on hover.
            foreach (var b in new[] { s.Buttons.Button, s.Buttons.ButtonWhiteBorder, s.Buttons.SquareButton, s.Windows.ProcessButton,
                                      s.Windows.CloseButton, s.Windows.StoreButton, s.Choices.DropDownClosed, s.Choices.DropDownButton })
                Button(b, Field, Line);
            Button(s.Buttons.ButtonSelected, Hover, Amber);

            // Tabs like the launcher's: plain, the selected one lighter with an amber underline.
            Button(s.Tabs.TabButton, Field, Line, text: Muted, bold: true);
            Button(s.Tabs.TabButtonAlternate, Field, Line, text: Muted, bold: true);
            Box(s.Tabs.TabButtonSelected, Hover, Line, accentBottom: Amber, bold: true);

            // Toggles: off = dark box and muted text, on = amber bar at the left and white text.
            Button(s.Choices.Toggle, Field, Line, text: Muted);
            Button(s.Choices.ToggleActive, Field, Line, accentLeft: Amber);

            // Sliders: dark track, amber fill, white nub.
            Box(s.Sliders.BarContents, Field, Line);
            Box(s.Sliders.BarContentsJustText, Field, Line);
            Box(s.Sliders.TextInput, Field, Line, hover: Amber);
            Box(s.Sliders.Fill, new Color(Amber.r, Amber.g, Amber.b, 0.8f), null, text: Ink);
            Box(s.Sliders.Nub, Color.white, null);
            Box(s.Sliders.NubSlide, Field, Line);

            // Segment backgrounds and headings.
            Box(s.Segments.OptionalSegmentDarkBackground, Group, Line);
            Box(s.Segments.OptionalSegmentDarkBackgroundWithHeader, Group, Line, bold: true);
            Box(s.Segments.OptionalSegmentBrightBackground, Hover, Line);
            Box(s.Segments.OptionalSegmentRedBackground, Red, RedLine);
            Box(s.Segments.Header, Field, Line, accentLeft: Amber, bold: true);
            Box(s.Segments.ColumnHeading, Field, Line, text: Muted, bold: true);

            // Text entry.
            Box(s.TextEdit.TextEnter, Field, Line, hover: Amber);
            Box(s.TextEdit.NameBoxPanel, Field, Line);
            Box(s.TextEdit.NameBoxLeftHandSide, Field, Line);

            // Plain text: font and colour only.
            foreach (var t in new[] { s.Display.DisplayText, s.Display.TipOfTheDay, s.Windows.Separator, s.Windows.AvailableKeyCodes, s.Tooltip.ActionPrompt })
                Font(t, null);
        }

        // A style with a flat background (only where the game's had one) and the launcher text.
        private static void Box(StylePlus p, Color fill, Color? line, Color? hover = null, Color? text = null,
                                Color? accentLeft = null, Color? accentBottom = null, bool bold = false)
        {
            if (p?.Style == null) return;
            if (p.Style.normal.background != null)
            {
                var tex = Tex(fill, line, accentLeft, accentBottom);
                p.Style.normal.background = tex;
                p.Style.onNormal.background = tex;
                var over = hover.HasValue ? Tex(fill, hover, accentLeft, accentBottom) : tex;
                p.Style.hover.background = over;
                p.Style.onHover.background = over;
                p.Style.active.background = over;
                p.Style.focused.background = over;
                p.Style.border = new RectOffset(accentLeft.HasValue ? 5 : 2, 2, 2, accentBottom.HasValue ? 4 : 2);
            }
            Font(p, text, bold);
        }

        private static void Button(StylePlus p, Color fill, Color line, Color? text = null, Color? accentLeft = null, bool bold = false)
        {
            if (p?.Style == null) return;
            bool had = p.Style.normal.background != null;
            Box(p, fill, line, Amber, text, accentLeft, null, bold);
            if (had)
            {
                var over = Tex(Hover, Amber, accentLeft, null);
                p.Style.hover.background = over;
                p.Style.onHover.background = over;
                p.Style.active.background = Tex(Hover, Line, accentLeft, null);
            }
            p.Style.hover.textColor = Color.white;
            p.Style.onHover.textColor = Color.white;
        }

        private static void Font(StylePlus p, Color? text, bool bold = false)
        {
            if (p?.Style == null) return;
            p.Style.font = Body;
            if (bold) p.Style.fontStyle = FontStyle.Bold;
            Color c = text ?? Color.white;
            p.Style.normal.textColor = c;
            p.Style.onNormal.textColor = c;
            p.Style.active.textColor = Color.white;
            p.Style.focused.textColor = Color.white;
            p.BackgroundTint = Color.white;
            p.TextTint = Color.white;
        }

        // 16×16 nine-slice: fill, 1 px border, optional 4 px amber bar at the left or 2 px at the bottom.
        private static Texture2D Tex(Color fill, Color? line, Color? left, Color? bottom)
        {
            string key = fill + "|" + line + "|" + left + "|" + bottom;
            if (Cache.TryGetValue(key, out var t) && t != null) return t;
            const int n = 16;
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    Color c = fill;
                    bool edge = x == 0 || y == 0 || x == n - 1 || y == n - 1;
                    if (edge && line.HasValue) c = line.Value;
                    if (left.HasValue && x < 4) c = left.Value;
                    if (bottom.HasValue && y < 2) c = bottom.Value; // texture y=0 is the bottom row
                    px[y * n + x] = c;
                }
            t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            t.SetPixels(px);
            t.Apply(false, true);
            Cache[key] = t;
            return t;
        }
    }
}
