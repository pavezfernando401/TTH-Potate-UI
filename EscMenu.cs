using System;
using System.Collections.Generic;
using System.Reflection;
using BrilliantSkies.Core;
using BrilliantSkies.Core.Logger;
using BrilliantSkies.Ftd.Modes.MainMenu;
using BrilliantSkies.Ftd.Modes.MainMenu.Ui;
using BrilliantSkies.Ui.Consoles;
using BrilliantSkies.Ui.Consoles.Interpretters;
using BrilliantSkies.Ui.Consoles.Interpretters.Simple;
using BrilliantSkies.Ui.Consoles.Interpretters.Subjective;
using BrilliantSkies.Ui.Consoles.Segments;
using BrilliantSkies.Ui.Consoles.Styles;
using BrilliantSkies.Ui.Special.Tips;
using BrilliantSkies.Ui.Tips;
using UnityEngine;
using static TTHFerchoUI.UiLook;

namespace TTHFerchoUI
{
    // The Escape menu (GameMenuUi) and the start screen's main window (MainMenuUi), drawn in the launcher look.
    // The game still builds the windows and their buttons for each mode; we only replace the drawing and call each
    // button's own action, so everything keeps working as before. Widgets we have no own look for (the language
    // flags) are drawn by the game inside our layout. On an error we fall back to the game's own drawing.
    public static class EscMenu
    {
        private enum Kind { Button, Text, Heading, Image, Embed }

        private class Item
        {
            public Kind Kind;
            public string Text;
            public Texture Icon;
            public Action Act;
            public IToolTip Tip;
            public bool Faded, Card;
            public IInterpretter Source;
        }

        private static readonly Dictionary<Type, (FieldInfo act, FieldInfo icon)> Fields = new Dictionary<Type, (FieldInfo, FieldInfo)>();
        private static readonly FieldInfo HeaderText = typeof(ScreenSegmentHeader).GetField("_header", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly FieldInfo TableCells = typeof(ScreenSegmentTable).GetField("_table", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly Dictionary<Texture2D, RenderTexture> Sharp = new Dictionary<Texture2D, RenderTexture>();
        private static readonly List<List<Item>> Rows = new List<List<Item>>();
        private static GUIStyle title, tab, desc, btn, primary, tip, head, imgLabel;
        private static Vector2 scroll;
        private static bool broken;

        public static bool Prefix(ConsoleWindow __instance)
        {
            if (broken || !UiConfig.On) return true;
            bool esc = __instance._governingUi is GameMenuUi;
            bool start = __instance._governingUi is MainMenuUi && __instance.Id == 0;
            if (!esc && !start) return true;
            try
            {
                var screen = __instance.Screen;
                if (screen == null) return true;
                screen.OnGui();
                screen.ProcessIfDirty();
                Collect(screen, out string tipText);
                Draw(__instance, tipText, esc);
                return false;
            }
            catch (Exception ex)
            {
                broken = true; // the game's own menus from now on
                AdvLogger.LogError("TTH FERCHO UI - menu: " + ex.GetType().Name + ": " + ex.Message + "\n" + ex.StackTrace, (LogOptions)0);
                return true;
            }
        }

        // Read the screen into rows of items.
        private static void Collect(ConsoleUiScreen screen, out string tipText)
        {
            Rows.Clear();
            tipText = null;
            foreach (var seg in screen.Segments)
            {
                if (!seg.ShouldIDisplay) continue;
                if (seg is ScreenSegmentHeader)
                {
                    string h = HeaderText?.GetValue(seg) as string;
                    if (!string.IsNullOrEmpty(h)) Rows.Add(new List<Item> { new Item { Kind = Kind.Heading, Text = new string(h.ToCharArray()) } });
                    continue;
                }
                if (seg is ScreenSegmentTable && TableCells?.GetValue(seg) is IInterpretter[,] cells)
                {
                    for (int y = 0; y < cells.GetLength(1); y++)
                    {
                        var row = new List<Item>();
                        for (int x = 0; x < cells.GetLength(0); x++)
                        {
                            var it = cells[x, y];
                            if (it == null || it is Blank || it is Empty || !it.ShouldIDisplay()) continue;
                            row.Add(Read(it));
                        }
                        if (row.Count > 0) Rows.Add(row);
                    }
                    continue;
                }
                bool card = (seg as ScreenSegmentAbstract)?.BackgroundStyleWhereApplicable != null;
                bool across = seg is ScreenSegmentStandardHorizontal;
                List<Item> line = null;
                foreach (var it in seg.Interpretters)
                {
                    if (it is Blank || it is Empty || !it.ShouldIDisplay()) continue;
                    if (it is TipOfTheDayDisplay) { tipText = TipsOfTheDayCollection.CurrentTip; continue; }
                    var item = Read(it);
                    if (item.Kind == Kind.Text) { if (string.IsNullOrEmpty(item.Text)) continue; item.Card = card; }
                    if (line == null || !across || item.Kind == Kind.Text || line[0].Kind != item.Kind) { line = new List<Item>(); Rows.Add(line); }
                    line.Add(item);
                    if (!across) line = null;
                }
            }
        }

        private static Item Read(IInterpretter it)
        {
            var ia = it as InterpretterAbstract;
            // Fresh copy: some game strings come from a reused buffer.
            string text = new string((ia?.GetDisplayString() ?? "").ToCharArray());
            if (it is SubjectiveAbstract<MainMenu> sa)
            {
                var t = it.GetType();
                if (!Fields.TryGetValue(t, out var f))
                {
                    const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
                    f = (t.GetField("_fnEffect", flags), t.GetField("_texture", flags));
                    Fields[t] = f;
                }
                if (f.act?.GetValue(it) is Action<MainMenu> act && !t.Name.StartsWith("SubjectiveButtonSpecialUiDefinition"))
                {
                    var tex = f.icon?.GetValue(it) as Texture2D;
                    return new Item
                    {
                        Kind = t.Name.StartsWith("SubjectiveButtonWithTexture") ? Kind.Image : Kind.Button,
                        Text = text, Tip = sa.GetToolTip, Icon = Mip(tex),
                        Faded = sa.FadeOut != null && sa.FadeOut.GetFromSubject(sa.Subject),
                        Act = () => act(sa.Subject),
                    };
                }
            }
            if (it is StringDisplay || it.GetType().Name.StartsWith("SubjectiveDisplay"))
                return new Item { Kind = Kind.Text, Text = text, Tip = ia?.GetToolTip };
            return new Item { Kind = Kind.Embed, Source = it, Tip = ia?.GetToolTip };
        }

        // The game's pictures with mipmaps, so they stay sharp when drawn smaller than they are.
        private static Texture Mip(Texture2D tex)
        {
            if (tex == null) return null;
            if (Sharp.TryGetValue(tex, out var rt) && rt != null && rt.IsCreated()) return rt;
            try
            {
                rt = new RenderTexture(tex.width, tex.height, 0, RenderTextureFormat.ARGB32)
                {
                    useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Trilinear, anisoLevel = 8,
                    wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave
                };
                rt.Create();
                Graphics.Blit(tex, rt);
                Sharp[tex] = rt;
                return rt;
            }
            catch { return tex; }
        }

        private static void Draw(ConsoleWindow w, string tipText, bool esc)
        {
            float s = Scale;
            Styles(s);
            float width = 560f * s, pad = 24f * s, inner = width - 2 * pad, gap = 8f * s;

            float content = 0f;
            bool first = esc;
            foreach (var row in Rows) content += Height(row, inner, s, ref first) + gap;
            float tipH = string.IsNullOrEmpty(tipText) ? 0f : tip.CalcHeight(new GUIContent(tipText), inner - 24f * s) + 20f * s;
            bool tabs = Visible(w) > 1;
            float tabsH = tabs ? Tabs(w, 0f, 0f, inner, s, false) + 10f * s : 14f * s;
            float top = pad + 44f * s + tabsH;
            float bottom = (tipH > 0 ? tipH + 14f * s : 0f) + pad;
            float height = Mathf.Min(top + content + bottom, Screen.height * 0.92f);
            float py;
            if (esc)
            {
                // Centred without the tip box, so the top stays put when the tip changes and only the bottom grows.
                py = (Screen.height - Mathf.Min(top + content + pad, Screen.height * 0.92f)) / 2f;
                py = Mathf.Clamp(py, Screen.height * 0.04f, Screen.height * 0.96f - height);
            }
            else
            {
                // Start screen: a fixed top, growing downwards with each tab's content.
                py = 64f * s;
                height = Mathf.Min(top + content + bottom, Screen.height - py - 32f * s);
            }
            // Escape menu in the middle; start screen at the left, clear of the logo at the right.
            var panel = new Rect(esc ? (Screen.width - width) / 2f : 48f * s, py, width, height);
            Block(panel);

            Fill(panel, Back);
            Frame(panel, Line);
            float x = panel.x + pad, y = panel.y + pad;
            // Title: shrunk until it fits on one line (the start screen's welcome line is long).
            string name = new string((esc ? (w.Name ?? "").ToUpperInvariant() : (w.Name ?? "")).ToCharArray());
            int fs = Mathf.RoundToInt(32 * s);
            do { title.fontSize = fs; fs--; } while (fs > 12 && title.CalcSize(new GUIContent(name)).x > inner);
            Label(new Rect(x, y, inner, 40f * s), name, title, UnityEngine.Color.white);
            y += 44f * s;
            if (tabs) { Tabs(w, x, y, inner, s); y += tabsH; }
            else { Fill(new Rect(x, y, inner, 1f), Line); y += 14f * s; }

            // Content, scrolled when taller than the panel allows.
            var view = new Rect(x - 4f * s, y, inner + 8f * s, panel.yMax - bottom - y);
            bool bar = content > view.height + 1f; // +1: rounding made a bar appear on short tabs
            if (bar)
            {
                float track = view.height, thumb = Mathf.Max(30f * s, track * view.height / content);
                float max = content - view.height, f = max > 0 ? Mathf.Clamp01(scroll.y / max) : 0f;
                var tr = new Rect(view.xMax - 6f * s, view.y, 4f * s, track);
                Fill(tr, Field);
                Fill(new Rect(tr.x, tr.y + (track - thumb) * f, tr.width, thumb), Muted);
                // Drag on the bar to scroll.
                var e = Event.current;
                var hit = new Rect(tr.x - 8f * s, tr.y, tr.width + 16f * s, tr.height);
                if ((e.type == EventType.MouseDown || e.type == EventType.MouseDrag) && e.button == 0 && hit.Contains(e.mousePosition))
                {
                    scroll.y = Mathf.Clamp01((e.mousePosition.y - tr.y - thumb / 2f) / Mathf.Max(1f, track - thumb)) * max;
                    e.Use();
                }
            }
            scroll = GUI.BeginScrollView(view, scroll, new Rect(0f, 0f, view.width - (bar ? 16f * s : 0f), content), GUIStyle.none, GUIStyle.none);
            try
            {
                float cy = 0f, cw = view.width - 8f * s - (bar ? 16f * s : 0f);
                first = esc;
                foreach (var row in Rows)
                {
                    bool wasFirst = first;
                    float h = Height(row, cw, s, ref first);
                    DrawRow(row, new Rect(4f * s, cy, cw, h), s, wasFirst && row[0].Kind == Kind.Button);
                    cy += h + gap;
                }
            }
            finally { GUI.EndScrollView(); }

            if (tipH > 0)
            {
                var box = new Rect(x, panel.yMax - pad - tipH, inner, tipH);
                Fill(box, Field);
                Fill(new Rect(box.x, box.y, 3f * s, box.height), Amber);
                Label(new Rect(box.x + 14f * s, box.y + 10f * s, box.width - 24f * s, box.height - 20f * s), tipText, tip, Muted);
            }
        }

        private static float Height(List<Item> row, float w, float s, ref bool first)
        {
            switch (row[0].Kind)
            {
                case Kind.Text: return desc.CalcHeight(new GUIContent(row[0].Text), w - (row[0].Card ? 28f * s : 0f)) + (row[0].Card ? 20f * s : 4f * s);
                case Kind.Heading: return 34f * s;
                case Kind.Image:
                {
                    float cols = Mathf.Max(2, row.Count), cw = (w - 8f * s * (cols - 1)) / cols, aspect = 0f;
                    foreach (var it in row) if (it.Icon != null && it.Icon.height > 0) aspect = Mathf.Max(aspect, (float)it.Icon.height / it.Icon.width);
                    return cw * (aspect > 0f ? aspect : 0.56f) + 4f;
                }
                case Kind.Embed: return 52f * s;
            }
            float h = first ? 60f * s : 46f * s;
            first = false;
            return h;
        }

        private static void DrawRow(List<Item> row, Rect r, float s, bool isPrimary)
        {
            var it0 = row[0];
            if (it0.Kind == Kind.Text)
            {
                if (it0.Card)
                {
                    Fill(r, Field);
                    Fill(new Rect(r.x, r.y, 3f * s, r.height), Line);
                    Label(new Rect(r.x + 14f * s, r.y + 10f * s, r.width - 28f * s, r.height - 20f * s), it0.Text, desc, Muted);
                }
                else Label(r, it0.Text, desc, Muted);
                ShowTip(r, it0);
                return;
            }
            if (it0.Kind == Kind.Heading)
            {
                Fill(new Rect(r.x, r.y + 8f * s, 3f * s, r.height - 12f * s), Amber);
                Label(new Rect(r.x + 12f * s, r.y + 4f * s, r.width - 12f * s, r.height - 4f * s), it0.Text.ToUpperInvariant(), head, UnityEngine.Color.white);
                return;
            }
            if (it0.Kind == Kind.Embed)
            {
                // The game draws these itself (in our theme's styles), inside our row.
                GUILayout.BeginArea(r);
                GUILayout.BeginHorizontal();
                GUILayout.FlexibleSpace();
                foreach (var it in row) it.Source.Draw(ConsoleStyles.Instance.Styles);
                GUILayout.FlexibleSpace();
                GUILayout.EndHorizontal();
                GUILayout.EndArea();
                return;
            }
            float gap = 8f * s, cols = it0.Kind == Kind.Image ? Mathf.Max(2, row.Count) : row.Count, w = (r.width - gap * (cols - 1)) / cols;
            for (int i = 0; i < row.Count; i++)
            {
                var cell = new Rect(r.x + i * (w + gap), r.y, w, r.height);
                if (row[i].Kind == Kind.Image) Image(row[i], cell, s);
                else Button(row[i], cell, s, isPrimary && row.Count == 1);
            }
        }

        // A picture card (planets): the image, a label at the bottom if any, amber border on hover.
        private static void Image(Item it, Rect r, float s)
        {
            bool over = r.Contains(Event.current.mousePosition);
            var old = GUI.color;
            if (it.Faded) GUI.color = new UnityEngine.Color(1f, 1f, 1f, 0.4f);
            Fill(r, Field);
            if (it.Icon != null) GUI.DrawTexture(new Rect(r.x + 2f, r.y + 2f, r.width - 4f, r.height - 4f), it.Icon, ScaleMode.ScaleToFit);
            if (!string.IsNullOrEmpty(it.Text))
            {
                if (it.Icon != null) Fill(new Rect(r.x, r.yMax - 30f * s, r.width, 30f * s), new UnityEngine.Color(0f, 0f, 0f, 0.55f));
                var lr = it.Icon != null ? new Rect(r.x + 10f * s, r.yMax - 30f * s, r.width - 20f * s, 30f * s) : r;
                imgLabel.alignment = it.Icon != null ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
                Label(lr, it.Icon != null ? it.Text.Replace("\n", " ") : it.Text, imgLabel, UnityEngine.Color.white);
            }
            Frame(r, over ? Amber : Line);
            if (over) Frame(new Rect(r.x + 1f, r.y + 1f, r.width - 2f, r.height - 2f), Amber);
            GUI.color = old;
            ShowTip(r, it);
            if (Click(r)) it.Act();
        }

        private static void Button(Item it, Rect r, float s, bool isPrimary)
        {
            bool over = r.Contains(Event.current.mousePosition);
            var old = GUI.color;
            if (it.Faded) GUI.color = new UnityEngine.Color(1f, 1f, 1f, 0.4f);
            if (isPrimary)
            {
                Fill(r, over ? AmberHover : Amber);
                Label(r, it.Text.ToUpperInvariant(), primary, Ink);
            }
            else
            {
                Fill(r, over ? Hover : Field);
                Frame(r, over ? Amber : Line);
                float tx = r.x + 14f * s;
                if (it.Icon != null)
                {
                    float k = r.height - 18f * s;
                    GUI.DrawTexture(new Rect(tx, r.y + 9f * s, k, k), it.Icon, ScaleMode.ScaleToFit);
                    tx += k + 10f * s;
                }
                Label(new Rect(tx, r.y, r.xMax - tx - 8f * s, r.height), it.Text, btn, UnityEngine.Color.white);
            }
            GUI.color = old;
            ShowTip(r, it);
            if (Click(r)) it.Act();
        }

        private static void ShowTip(Rect r, Item it)
        {
            if (it.Tip != null && r.Contains(Event.current.mousePosition)) TipDisplayer.Instance.SetTip(it.Tip);
        }

        private static int Visible(ConsoleWindow w)
        {
            int n = 0;
            foreach (var sc in w.AllScreens) if (sc.Visible) n++;
            return n;
        }

        // Launcher-style tabs: plain words, the selected one on a lighter box with an amber underline.
        // Launcher-style tabs: plain words, the selected one on a lighter box with an amber underline. They wrap onto
        // more rows when they don't fit. With draw false it only measures. Returns the height used.
        private static float Tabs(ConsoleWindow w, float x, float y, float width, float s, bool draw = true)
        {
            float tx = x, ty = y, rowH = 36f * s;
            foreach (var sc in w.AllScreens)
            {
                if (!sc.Visible) continue;
                string name = new string((sc.Name?.Display ?? "").ToCharArray());
                float tw = tab.CalcSize(new GUIContent(name)).x + 28f * s;
                if (tx > x && tx + tw > x + width) { tx = x; ty += rowH + 4f * s; }
                if (draw)
                {
                    var r = new Rect(tx, ty, tw, rowH);
                    bool on = w.Screen == sc, over = r.Contains(Event.current.mousePosition);
                    if (on || over) Fill(r, on ? Hover : Field);
                    if (on) Fill(new Rect(r.x, r.yMax - 2f * s, r.width, 2f * s), Amber);
                    tab.alignment = TextAnchor.MiddleCenter;
                    Label(r, name, tab, on ? UnityEngine.Color.white : Muted);
                    if (!on && Click(r))
                    {
                        w.Screen?.OnDeselectTab?.Invoke(OnDeselectTabSource.SelectOtherTab);
                        w.Screen = sc;
                        sc.OnSelectTab?.Invoke();
                        scroll = Vector2.zero;
                    }
                }
                tx += tw + 4f * s;
            }
            float h = ty - y + rowH;
            if (draw) Fill(new Rect(x, y + h, width, 1f), Line);
            return h;
        }

        private static void Styles(float s)
        {
            title = title ?? Text(Head, 16, FontStyle.Bold);
            tab = tab ?? Text(Head, 16, FontStyle.Bold, TextAnchor.MiddleCenter);
            desc = desc ?? Text(Body, 16, FontStyle.Normal, TextAnchor.UpperLeft, true);
            btn = btn ?? Text(Body, 16);
            primary = primary ?? Text(Head, 16, FontStyle.Bold, TextAnchor.MiddleCenter);
            tip = tip ?? Text(Body, 16, FontStyle.Italic, TextAnchor.UpperLeft, true);
            head = head ?? Text(Head, 16, FontStyle.Bold);
            imgLabel = imgLabel ?? Text(Body, 16, FontStyle.Bold, TextAnchor.MiddleLeft, true);
            head.fontSize = Mathf.RoundToInt(15 * s);
            imgLabel.fontSize = Mathf.RoundToInt(15 * s);
            tab.fontSize = Mathf.RoundToInt(18 * s);
            desc.fontSize = Mathf.RoundToInt(15 * s);
            btn.fontSize = Mathf.RoundToInt(17 * s);
            primary.fontSize = Mathf.RoundToInt(26 * s);
            tip.fontSize = Mathf.RoundToInt(14 * s);
        }
    }
}
