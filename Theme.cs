using System;
using System.Collections.Generic;
using System.Reflection;
using BrilliantSkies.Core.Logger;
using BrilliantSkies.FromTheDepths.Game;
using BrilliantSkies.ScriptableObjects;
using BrilliantSkies.Ui.Consoles.Styles.Built;
using BrilliantSkies.Ui.Elements;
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
        private static readonly Color Btn = new Color(0.18f, 0.22f, 0.28f, 1f);
        private static readonly Color BtnLine = new Color(0.30f, 0.36f, 0.45f, 1f);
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
            // Game pictures (block icons, weapons...) drawn smaller than they are: a mipmapped copy, so they stay sharp.
            foreach (var m in typeof(GUI).GetMethods(BindingFlags.Public | BindingFlags.Static))
            {
                var ps = m.GetParameters();
                if (m.Name != "DrawTexture" || ps.Length < 2 || ps[0].Name != "position" || ps[1].Name != "image") continue;
                try { h.Patch(m, prefix: new HarmonyMethod(typeof(Theme), nameof(SharpIcons))); }
                catch (Exception ex) { AdvLogger.LogError("TTH FERCHO UI - icons: " + ex.Message, (LogOptions)0); }
            }
            // HUD picture tiles of the weapon groups (ALL, 1-9): drawn by UiTex<(int, bool)>.
            foreach (var t in new[] { typeof(BrilliantSkies.Ui.HudSystem.UiTex<(int, bool)>) }) // only those; resource icons keep their colours
                foreach (var m in t.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
                    if (m.Name == "Draw")
                        try { h.Patch(m, prefix: new HarmonyMethod(typeof(Theme), nameof(HudTexOn)), finalizer: new HarmonyMethod(typeof(Theme), nameof(HudTexEnd))); }
                        catch (Exception ex) { AdvLogger.LogError("TTH FERCHO UI - hud tiles: " + ex.Message, (LogOptions)0); }
            // Tabs wrap onto as many rows as they need, so none fall off the right edge.
            h.Patch(AccessTools.Method(typeof(ConsoleWindow), nameof(ConsoleWindow.OnGui)), prefix: new HarmonyMethod(typeof(Theme), nameof(WrapTabs)));
        }

        private static bool inHudTex;
        private static void HudTexOn() => inHudTex = true;
        private static Exception HudTexEnd(Exception __exception) { inHudTex = false; return __exception; }

        private static bool SharpIcons(Rect position, ref Texture image)
        {
            // Weapon-group tiles (ALL, 1-9): the game's white, but each picture fitted to its square, not stretched
            // (ALL was squashed). Drawn here once, with the flag off so this call isn't caught again.
            if (inHudTex && UiConfig.On && !broken && image != null && Event.current != null && Event.current.type == EventType.Repaint)
            {
                inHudTex = false;
                try { GUI.DrawTexture(position, image, ScaleMode.ScaleToFit); }
                finally { inHudTex = true; }
                return false; // skip the game's stretched draw
            }
            if (broken || !UiConfig.On || Event.current == null || Event.current.type != EventType.Repaint) return true;
            if (image is Texture2D t && t.mipmapCount <= 1 && t.width <= 1024 && t.height <= 1024 && position.width < t.width * 0.8f)
                image = Sharp(t);
            return true;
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
                try { InGame(s, UiConfig.On); }
                catch (Exception ex) { AdvLogger.LogError("TTH FERCHO UI - in-game look: " + ex.GetType().Name + ": " + ex.Message + "\n" + ex.StackTrace, (LogOptions)0); }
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
                                      s.Choices.DropDownClosed, s.Choices.DropDownButton })
                Button(b, Btn, line: BtnLine);
            Glyph(s.Windows.CloseButton, new Color(0.62f, 0.16f, 0.16f, 1f), new Color(0.82f, 0.22f, 0.22f, 1f), true);
            Glyph(s.Windows.StoreButton, new Color(0.30f, 0.33f, 0.38f, 1f), new Color(0.42f, 0.46f, 0.52f, 1f), false);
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

        // In-game screens (HUD, build menu) keep their layout, colours' meaning and see-through look: each boxed
        // style gets a simple flat, translucent dark box tinted by its own original colour, with that colour as a
        // left bar and a thin outline. Pictures and icon-only styles (no nine-slice border) are left as they are.
        private class Look { public Texture2D[] Bg; public RectOffset Border; public Font Font; public FontStyle FontStyle; public Color Text; public RectOffset Padding; }
        private static readonly Dictionary<GUIStyle, Look> InGameOriginals = new Dictionary<GUIStyle, Look>();
        private static readonly Dictionary<Texture2D, Color> Averages = new Dictionary<Texture2D, Color>();
        private static float iconAlpha = -1f;

        private static GUIStyleState[] States(GUIStyle s) =>
            new[] { s.normal, s.hover, s.active, s.focused, s.onNormal, s.onHover, s.onActive, s.onFocused };

        private static void InGame(SO_BuiltUi s, bool on)
        {
            var inv = LazyLoader.Inventory.Get();
            var hud = LazyLoader.HUD.Get();
            if (!on)
            {
                foreach (var kv in InGameOriginals)
                {
                    var ss = States(kv.Key);
                    for (int i = 0; i < ss.Length; i++) ss[i].background = kv.Value.Bg[i];
                    kv.Key.border = kv.Value.Border;
                    kv.Key.font = kv.Value.Font;
                    kv.Key.fontStyle = kv.Value.FontStyle;
                    kv.Key.padding = kv.Value.Padding;
                    kv.Key.normal.textColor = kv.Value.Text;
                }
                if (inv != null && iconAlpha >= 0f) inv.IconAlpha = iconAlpha;
                return;
            }
            foreach (var f in typeof(M_Hud).GetFields())
                if (f.GetValue(s.Hud) is StylePlus p) Skin(p.Style, f.Name, true);
            Skin(s.Sliders.HudBar?.Style, "HudBar", true);
            foreach (var f in typeof(M_UiDef).GetFields())
                if (f.GetValue(s.UiDef) is StylePlus p) Skin(p.Style, "UiDef" + f.Name, true);
            foreach (var f in typeof(UiDefStaticHelp).GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public))
                if (f.FieldType == typeof(GUIStyle)) Skin((GUIStyle)f.GetValue(null), "UiDef" + f.Name, true);
            Skin(s.Sliders.HudBarFill?.Style, "HudBarFill");
            // HUD and map panels: soft (darker, more see-through, faint outline). Build-menu tiles: lighter, for the pictures.
            foreach (var so in new object[] { inv, hud, LazyLoader.ForceList.Get(), LazyLoader.FavouritesBar.Get(), LazyLoader.Map.Get() })
                if (so != null)
                    foreach (var f in so.GetType().GetFields())
                        if (f.FieldType == typeof(GUIStyle)) Skin((GUIStyle)f.GetValue(so), f.Name, so != inv);
            // Map fleet list: taller rows for fleets and vehicles, easier to read and click in long lists.
            var fl = LazyLoader.ForceList.Get();
            if (fl != null)
                foreach (var f in fl.GetType().GetFields())
                    if (f.FieldType == typeof(GUIStyle) && (f.Name.Contains("FleetName") || f.Name.Contains("ForceName"))
                        && f.GetValue(fl) is GUIStyle st && InGameOriginals.TryGetValue(st, out var lo))
                        st.padding = new RectOffset(lo.Padding.left + 4, lo.Padding.right + 4, lo.Padding.top + 6, lo.Padding.bottom + 6);
            if (inv != null)
            {
                if (iconAlpha < 0f) iconAlpha = inv.IconAlpha;
                inv.IconAlpha = 0.9f; // the game draws block pictures half see-through; clearer now
            }
        }

        private static void Skin(GUIStyle st, string name, bool soft = false)
        {
            if (st == null || (name != "HudBarFill" && name.IndexOf("fill", StringComparison.OrdinalIgnoreCase) >= 0)) return; // other progress bars keep their fill
            if (!InGameOriginals.TryGetValue(st, out var o))
            {
                var ss0 = States(st);
                o = new Look { Bg = new Texture2D[8], Border = new RectOffset(st.border.left, st.border.right, st.border.top, st.border.bottom), Font = st.font, FontStyle = st.fontStyle, Text = st.normal.textColor, Padding = new RectOffset(st.padding.left, st.padding.right, st.padding.top, st.padding.bottom) };
                for (int i = 0; i < 8; i++) o.Bg[i] = ss0[i].background;
                InGameOriginals[st] = o;
            }
            if (name == "STYLE_ItemCost") // the block's cost on its tile: bold amber, easy to read
            {
                st.font = Body;
                st.fontStyle = FontStyle.Bold;
                st.normal.textColor = AmberHover;
                return;
            }
            if (name == "HudBarFill") // HUD bars (speed, stability...): the game tints this; a plain see-through fill
            {
                var white = Tex(new Color(1f, 1f, 1f, 0.2f), null, new Color(1f, 1f, 1f, 0.8f), null);
                foreach (var state in States(st)) if (state.background != null) state.background = white;
                st.border = new RectOffset(5, 2, 2, 2);
                st.font = Body;
                return;
            }
            var b = o.Border;
            if (o.Bg[0] == null || (name != "HudBar" && !name.StartsWith("UiDef") && b.left + b.right + b.top + b.bottom == 0)) return;
            var ss = States(st);
            for (int i = 0; i < 8; i++)
                if (o.Bg[i] != null) ss[i].background = Flat(o.Bg[i], i == 1 || i == 5 || i == 2 || i == 6, soft, !name.StartsWith("UiDef") ? 0 : name.IndexOf("selected", StringComparison.OrdinalIgnoreCase) >= 0 ? 2 : 1);
            st.border = name.StartsWith("UiDef") ? new RectOffset(2, 2, 2, 2) : new RectOffset(5, 2, 2, 2);
            st.font = Body;
        }

        // icon: 0 = any box, 1 = an icon button that is off, 2 = one that is on (AI control, HUD buttons...)
        private static Texture2D Flat(Texture2D src, bool hover, bool soft, int icon = 0)
        {
            Color a = Average(src);
            Color.RGBToHSV(a, out float h, out float sat, out float v);
            Color acc = sat < 0.15f ? new Color(0.62f, 0.67f, 0.74f) : Color.HSVToRGB(h, Mathf.Max(sat, 0.55f), Mathf.Max(v, 0.9f));
            float tint = sat < 0.15f ? 0.05f : 0.2f; // white/grey originals: barely tinted, so the HUD isn't washed out
            var fill = Color.Lerp(new Color(0.15f, 0.18f, 0.23f), acc, hover ? tint + 0.12f : tint); // lighter than the panels, so pictures stand out
            fill.a = Mathf.Clamp(a.a, 0.45f, 0.85f) + (hover ? 0.1f : 0f);
            if (icon == 2) // on: filled with its colour, like the game's own, so on/off reads at a glance
                return Tex(new Color(acc.r * 0.8f, acc.g * 0.8f, acc.b * 0.8f, hover ? 0.95f : 0.8f), acc, null, null);
            if (icon == 1) // off: a faint dark square, no colour bar
                return Tex(new Color(0.06f, 0.075f, 0.1f, hover ? 0.6f : 0.4f), new Color(acc.r, acc.g, acc.b, hover ? 0.8f : 0.15f), null, null);
            if (soft)
            {
                fill = Color.Lerp(new Color(0.06f, 0.075f, 0.1f), acc, hover ? 0.14f : (sat < 0.15f ? 0.02f : 0.07f));
                fill.a = Mathf.Clamp(a.a, 0.3f, 0.55f) + (hover ? 0.15f : 0f);
                return Tex(fill, new Color(acc.r, acc.g, acc.b, hover ? 0.9f : 0.22f), new Color(acc.r, acc.g, acc.b, 0.85f), null);
            }
            return Tex(fill, new Color(acc.r, acc.g, acc.b, hover ? 1f : 0.45f), acc, null);
        }

        // The average colour of a game texture, read back from the GPU (textures need not be readable).
        private static Color Average(Texture2D t)
        {
            if (Averages.TryGetValue(t, out var c)) return c;
            var rt = RenderTexture.GetTemporary(8, 8, 0, RenderTextureFormat.ARGB32);
            var prev = RenderTexture.active;
            var read = new Texture2D(8, 8, TextureFormat.RGBA32, false);
            try
            {
                Graphics.Blit(t, rt);
                RenderTexture.active = rt;
                read.ReadPixels(new Rect(0, 0, 8, 8), 0, 0);
                read.Apply();
                c = new Color(0, 0, 0, 0);
                foreach (var px in read.GetPixels()) c += px;
                c /= 64f;
            }
            finally
            {
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.Destroy(read);
            }
            return Averages[t] = c;
        }

        // A square window button: a flat colour with a white X (close) or bar (store for later).
        private static void Glyph(StylePlus p, Color fill, Color hover, bool cross)
        {
            if (p?.Style == null) return;
            Keep(p);
            var n = GlyphTex(fill, cross);
            var o = GlyphTex(hover, cross);
            p.Style.normal.background = n; p.Style.onNormal.background = n;
            p.Style.hover.background = o; p.Style.onHover.background = o;
            p.Style.active.background = o; p.Style.onActive.background = o;
            p.Style.border = new RectOffset(0, 0, 0, 0);
            p.BackgroundTint = Color.white;
        }

        private static Texture2D GlyphTex(Color fill, bool cross)
        {
            string key = "glyph" + fill + cross;
            if (Cache.TryGetValue(key, out var t) && t != null) return t;
            const int n = 32;
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float a = 0f;
                    if (x >= 10 && x <= 21 && y >= 10 && y <= 21)
                        a = cross ? Mathf.Clamp01(1.6f - Mathf.Min(Mathf.Abs(x - y), Mathf.Abs(x + y - 31)) * 0.7f) : 0f;
                    if (!cross && x >= 10 && x <= 21 && y >= 9 && y <= 11) a = 1f; // texture y=0 is the bottom row
                    px[y * n + x] = Color.Lerp(fill, Color.white, a);
                }
            t = new Texture2D(n, n, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            t.SetPixels(px);
            t.Apply(false, true);
            Cache[key] = t;
            return t;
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

        private static void Button(StylePlus p, Color fill, Color? text = null, Color? accentLeft = null, bool bold = false, Color? line = null)
        {
            if (p?.Style == null) return;
            bool had = p.Style.normal.background != null;
            Box(p, fill, line, null, text, accentLeft, null, bold);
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
