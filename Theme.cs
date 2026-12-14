using System;
using System.Collections.Generic;
using BrilliantSkies.Core.Logger;
using BrilliantSkies.Core.Timing;
using BrilliantSkies.Ui.Consoles;
using BrilliantSkies.Ui.Consoles.Examples;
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
        // Calm contrast: a dark window, controls one clear step lighter with no border (borders on every box made
        // a busy grid), amber only for what is on, the hover and the selected tab.
        private static readonly Color Panel = new Color(0.07f, 0.085f, 0.115f, 0.98f);
        private static readonly Color Clear = new Color(0.07f, 0.085f, 0.115f, 0.88f);
        private static readonly Color Group = new Color(0.095f, 0.115f, 0.15f, 1f);
        private static readonly Color Ctl = new Color(0.14f, 0.17f, 0.22f, 1f);
        private static readonly Color CtlHover = new Color(0.19f, 0.23f, 0.29f, 1f);
        private static readonly Color Red = new Color(0.25f, 0.09f, 0.10f, 1f);
        private static readonly Color RedLine = new Color(0.6f, 0.2f, 0.2f, 1f);

        // The game's rebuild resets only the normal/hover look; what else we change (font, on/active/focused
        // states) is kept here, to give back when the look is switched off.
        private static readonly Dictionary<StylePlus, GUIStyle> Originals = new Dictionary<StylePlus, GUIStyle>();

        private static void Keep(StylePlus p)
        {
            if (!Originals.ContainsKey(p)) Originals[p] = new GUIStyle(p.Style);
        }

        private static void Restore()
        {
            foreach (var kv in Originals)
            {
                GUIStyle st = kv.Key.Style, o = kv.Value;
                st.font = o.font;
                Copy(st.onNormal, o.onNormal); Copy(st.onHover, o.onHover);
                Copy(st.active, o.active); Copy(st.onActive, o.onActive);
                Copy(st.focused, o.focused); Copy(st.onFocused, o.onFocused);
            }
        }

        private static void Copy(GUIStyleState to, GUIStyleState from)
        {
            to.background = from.background;
            to.textColor = from.textColor;
        }

        private static readonly Dictionary<string, Texture2D> Cache = new Dictionary<string, Texture2D>();
        private static bool broken;

        public static void Install(Harmony h)
        {
            // Mods load on a worker thread: only patch here, touch nothing of Unity's.
            h.Patch(AccessTools.Method(typeof(ConsoleStyles), "RunStyleBuild"), postfix: new HarmonyMethod(typeof(Theme), nameof(Apply)));
            GameEvents.StartEvent.RegWithEvent((Action)OnStart, false);
            // Our on/off switch, as an Options tab (there in both looks).
            FtdOptionsMenuUi.ExtraScreens.Add(w => new UiScreen(w, UiConfig.Get()));
            // Options opens centred, not filling the screen.
            h.Patch(AccessTools.Method(typeof(OptionsMenuUi), "BuildInterface"), postfix: new HarmonyMethod(typeof(Theme), nameof(OptionsSize)));
            // Tabs wrap onto as many rows as they need, so none fall off the right edge.
            h.Patch(AccessTools.Method(typeof(ConsoleWindow), nameof(ConsoleWindow.OnGui)), prefix: new HarmonyMethod(typeof(Theme), nameof(WrapTabs)));
        }

        // Rebuild the game's styles (ours when on, the game's own when off).
        public static void Refresh()
        {
            var built = AccessTools.Field(typeof(ConsoleStyles), "_instance").GetValue(null);
            if (built != null) AccessTools.Field(typeof(ConsoleStyles), "_resourceDirty").SetValue(built, true);
        }

        private static ConsoleWindow sized;

        private static void OptionsSize(ConsoleWindow __result)
        {
            if (!UiConfig.On || __result == null || __result == sized) return; // once per opening, keeps the player's resizing
            sized = __result;
            __result.SetSizeAndPosition(WindowSizing.GetSizeCentral(0.86f, 0.74f));
        }

        private static void WrapTabs(ConsoleWindow __instance)
        {
            if (broken || !UiConfig.On || __instance.AllScreens.Count < 2) return;
            try
            {
                var st = ConsoleStyles.Instance.Styles.Tabs.TabButton.Style;
                float width = __instance.GetRectRequired().width - 30f;
                var widths = new List<float>();
                foreach (var sc in __instance.AllScreens)
                    if (sc.Visible) widths.Add(st.CalcSize(new GUIContent(sc.Name.Display)).x + st.margin.horizontal + 40f); // room for the [Q]/[E] hint
                int per = widths.Count;
                for (; per > 1; per--)
                {
                    bool fits = true;
                    for (int i = 0; i < widths.Count && fits; i += per)
                    {
                        float row = 0f;
                        for (int k = i; k < i + per && k < widths.Count; k++) row += widths[k];
                        fits = row <= width;
                    }
                    if (fits) break;
                }
                __instance.TabsPerLine = Mathf.Max(1, per);
            }
            catch (Exception ex)
            {
                broken = true;
                AdvLogger.LogError("TTH FERCHO UI - tabs: " + ex.GetType().Name + ": " + ex.Message, (LogOptions)0);
            }
        }

        // On the main thread: if the styles were built before we patched, ask for a rebuild so our postfix runs.
        // Never create them here (ConsoleStyles.Instance would load resources).
        private static void OnStart()
        {
            GameEvents.StartEvent.UnregWithEvent((Action)OnStart);
            Refresh();
        }

        private static void Apply(ConsoleStyles __instance)
        {
            if (broken) return;
            try
            {
                var s = (SO_BuiltUi)AccessTools.Field(typeof(ConsoleStyles), "_styles").GetValue(__instance);
                if (UiConfig.On) Restyle(s); else Restore();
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
            Box(s.Windows.Resizer, Group, null, text: Muted);
            Box(s.Windows.Input, Ctl, null, hover: Amber);
            Box(s.Windows.Outcome, Ctl, null);
            Box(s.Choices.DropDownList, Panel, Line);
            Box(s.Tooltip.BoxStyle, Panel, Line);
            Box(s.Tooltip.TextStyle, Panel, Line);

            // Buttons: a lighter box, an amber border on hover.
            foreach (var b in new[] { s.Buttons.Button, s.Buttons.ButtonWhiteBorder, s.Buttons.SquareButton, s.Windows.ProcessButton,
                                      s.Windows.CloseButton, s.Windows.StoreButton, s.Choices.DropDownClosed, s.Choices.DropDownButton })
                Button(b, Ctl);
            Button(s.Buttons.ButtonSelected, CtlHover, accentLeft: Amber);

            // Tabs like the launcher's: muted words, the selected one lighter and white with an amber underline.
            Button(s.Tabs.TabButton, Group, text: Muted, bold: true);
            Button(s.Tabs.TabButtonAlternate, Group, text: Muted, bold: true);
            Box(s.Tabs.TabButtonSelected, CtlHover, null, accentBottom: Amber, bold: true);

            // Toggles: off = muted text, on = amber bar at the left and white text.
            Button(s.Choices.Toggle, Ctl, text: Muted);
            Button(s.Choices.ToggleActive, Ctl, accentLeft: Amber);

            // Sliders: the track like any control, a soft amber fill the text stays readable on, white nub.
            Box(s.Sliders.BarContents, Ctl, null);
            Box(s.Sliders.BarContentsJustText, Ctl, null);
            Box(s.Sliders.TextInput, Group, null, hover: Amber);
            Box(s.Sliders.Fill, new Color(Amber.r, Amber.g, Amber.b, 0.16f), null);
            Box(s.Sliders.CentreMarker, Muted, null); // the value marker: grey, not the game's bright blue
            Box(s.Sliders.Nub, Color.white, null);
            Box(s.Sliders.NubSlide, Ctl, null);

            // Segment backgrounds and headings.
            // Sections as cards with a faint outline, so big menus (To the Horizon) read as groups.
            Box(s.Segments.OptionalSegmentDarkBackground, Group, Line);
            Box(s.Segments.OptionalSegmentDarkBackgroundWithHeader, Group, Line, bold: true);
            Box(s.Segments.OptionalSegmentBrightBackground, Ctl, null);
            Box(s.Segments.OptionalSegmentRedBackground, Red, RedLine);
            Box(s.Segments.Header, Group, null, accentLeft: Amber, bold: true);
            Box(s.Segments.ColumnHeading, Group, null, text: Muted, bold: true);

            // Text entry.
            Box(s.TextEdit.TextEnter, Ctl, null, hover: Amber);
            Box(s.TextEdit.NameBoxPanel, Ctl, null);
            Box(s.TextEdit.NameBoxLeftHandSide, Ctl, null);

            // Plain text: font and colour only.
            foreach (var t in new[] { s.Display.DisplayText, s.Display.TipOfTheDay, s.Windows.Separator, s.Windows.AvailableKeyCodes, s.Tooltip.ActionPrompt })
                Font(t, null);
        }

        // A style with a flat background (only where the game's had one) and the launcher text.
        private static void Box(StylePlus p, Color fill, Color? line, Color? hover = null, Color? text = null,
                                Color? accentLeft = null, Color? accentBottom = null, bool bold = false)
        {
            if (p?.Style == null) return;
            Keep(p);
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

        private static void Button(StylePlus p, Color fill, Color? text = null, Color? accentLeft = null, bool bold = false)
        {
            if (p?.Style == null) return;
            bool had = p.Style.normal.background != null;
            Box(p, fill, null, null, text, accentLeft, null, bold);
            if (had)
            {
                var over = Tex(CtlHover, Amber, accentLeft, null);
                p.Style.hover.background = over;
                p.Style.onHover.background = over;
                p.Style.active.background = Tex(CtlHover, null, accentLeft, null);
            }
            p.Style.hover.textColor = Color.white;
            p.Style.onHover.textColor = Color.white;
        }

        private static void Font(StylePlus p, Color? text, bool bold = false)
        {
            if (p?.Style == null) return;
            Keep(p);
            p.Style.font = Body;
            if (bold) p.Style.fontStyle = FontStyle.Bold;
            Color c = text ?? Color.white;
            p.Style.normal.textColor = c;
            p.Style.onNormal.textColor = c;
            p.Style.hover.textColor = c;
            p.Style.onHover.textColor = c;
            p.Style.active.textColor = Color.white;
            p.Style.onActive.textColor = Color.white;
            p.Style.focused.textColor = Color.white;
            p.Style.onFocused.textColor = Color.white;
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
