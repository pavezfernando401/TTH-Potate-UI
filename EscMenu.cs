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
using BrilliantSkies.Ui.Special.Tips;
using BrilliantSkies.Ui.Tips;
using UnityEngine;
using static TTHFerchoUI.UiLook;

namespace TTHFerchoUI
{
    // The Escape menu (GameMenuUi, one window with a mode tab and a Shortcuts tab), drawn in the launcher look.
    // The game still builds the window and its buttons for each mode; we only replace the drawing and call each
    // button's own action, so every mode (designer, campaign, adventure, missions...) keeps working as before.
    // Anything we don't recognise makes us fall back to the game's own drawing.
    public static class EscMenu
    {
        private class Item
        {
            public string Text;
            public Texture2D Icon;
            public Action Act;
            public IToolTip Tip;
            public bool Faded, Button;
        }

        private static readonly Dictionary<Type, (FieldInfo act, FieldInfo icon)> Fields = new Dictionary<Type, (FieldInfo, FieldInfo)>();
        private static readonly List<List<Item>> Rows = new List<List<Item>>();
        private static GUIStyle title, tab, desc, btn, primary, tip;
        private static Vector2 scroll;
        private static bool broken;

        public static bool Prefix(ConsoleWindow __instance)
        {
            if (broken || !(__instance._governingUi is GameMenuUi) || !UiConfig.On) return true;
            try
            {
                var screen = __instance.Screen;
                if (screen == null) return true;
                screen.OnGui();
                screen.ProcessIfDirty();
                if (!Collect(screen, out string tipText)) return true;
                Draw(__instance, tipText);
                return false;
            }
            catch (Exception ex)
            {
                broken = true; // the game's own menu from now on
                AdvLogger.LogError("TTH FERCHO UI - Escape menu: " + ex.GetType().Name + ": " + ex.Message + "\n" + ex.StackTrace, (LogOptions)0);
                return true;
            }
        }

        // Read the screen into rows of items. False when something unknown is on it.
        private static bool Collect(ConsoleUiScreen screen, out string tipText)
        {
            Rows.Clear();
            tipText = null;
            foreach (var seg in screen.Segments)
            {
                if (!seg.ShouldIDisplay) continue;
                bool across = seg is ScreenSegmentStandardHorizontal;
                List<Item> row = null;
                foreach (var it in seg.Interpretters)
                {
                    if (it is Blank || !it.ShouldIDisplay()) continue;
                    if (it is TipOfTheDayDisplay) { tipText = TipsOfTheDayCollection.CurrentTip; continue; }
                    var item = Read(it);
                    if (item == null) return false;
                    if (!item.Button && string.IsNullOrEmpty(item.Text)) continue;
                    if (row == null || !across || !item.Button) { row = new List<Item>(); Rows.Add(row); }
                    row.Add(item);
                    if (!across) row = null;
                }
            }
            return true;
        }

        private static Item Read(IInterpretter it)
        {
            if (!(it is InterpretterAbstract ia)) return null;
            // Fresh copy: some game strings come from a reused buffer.
            string text = new string((ia.GetDisplayString() ?? "").ToCharArray());
            if (it is SubjectiveAbstract<MainMenu> sa)
            {
                var t = it.GetType();
                if (!Fields.TryGetValue(t, out var f))
                {
                    const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
                    f = (t.GetField("_fnEffect", flags), t.GetField("_texture", flags));
                    Fields[t] = f;
                }
                if (f.act?.GetValue(it) is Action<MainMenu> act)
                {
                    return new Item
                    {
                        Text = text, Button = true, Tip = sa.GetToolTip,
                        Icon = f.icon?.GetValue(it) as Texture2D,
                        Faded = sa.FadeOut != null && sa.FadeOut.GetFromSubject(sa.Subject),
                        Act = () => act(sa.Subject),
                    };
                }
            }
            return new Item { Text = text, Tip = ia.GetToolTip };
        }

        private static void Draw(ConsoleWindow w, string tipText)
        {
            float s = Scale;
            Styles(s);
            float width = 560f * s, pad = 24f * s, inner = width - 2 * pad, gap = 8f * s;

            // Measure.
            float content = 0f;
            bool first = true;
            foreach (var row in Rows)
            {
                content += Height(row, inner, s, ref first) + gap;
            }
            float tipH = string.IsNullOrEmpty(tipText) ? 0f : tip.CalcHeight(new GUIContent(tipText), inner - 24f * s) + 20f * s;
            bool tabs = Visible(w) > 1;
            float top = pad + 44f * s + (tabs ? 46f * s : 14f * s);
            float bottom = (tipH > 0 ? tipH + 14f * s : 0f) + pad;
            float height = Mathf.Min(top + content + bottom, Screen.height * 0.92f);
            // Centred without the tip box, so the top stays put when the tip changes and only the bottom grows.
            float py = (Screen.height - Mathf.Min(top + content + pad, Screen.height * 0.92f)) / 2f;
            py = Mathf.Clamp(py, Screen.height * 0.04f, Screen.height * 0.96f - height);
            var panel = new Rect((Screen.width - width) / 2f, py, width, height);
            Block(panel);

            Fill(panel, Back);
            Frame(panel, Line);
            float x = panel.x + pad, y = panel.y + pad;
            Label(new Rect(x, y, inner, 40f * s), (w.Name ?? "").ToUpperInvariant(), title, UnityEngine.Color.white);
            y += 44f * s;
            if (tabs) { Tabs(w, x, y, inner, s); y += 46f * s; }
            else { Fill(new Rect(x, y, inner, 1f), Line); y += 14f * s; }

            // Content, scrolled when taller than the screen allows.
            var view = new Rect(x - 4f * s, y, inner + 8f * s, panel.yMax - bottom - y);
            scroll = GUI.BeginScrollView(view, scroll, new Rect(0f, 0f, view.width - (content > view.height ? 16f * s : 0f), content), GUIStyle.none, content > view.height ? GUI.skin.verticalScrollbar : GUIStyle.none);
            try
            {
                float cy = 0f, cw = view.width - 8f * s - (content > view.height ? 16f * s : 0f);
                first = true;
                foreach (var row in Rows)
                {
                    bool wasFirst = first;
                    float h = Height(row, cw, s, ref first);
                    DrawRow(row, new Rect(4f * s, cy, cw, h), s, wasFirst && row[0].Button);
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
            if (!row[0].Button) return desc.CalcHeight(new GUIContent(row[0].Text), w) + 4f * s;
            float h = first ? 60f * s : 46f * s;
            first = false;
            return h;
        }

        private static void DrawRow(List<Item> row, Rect r, float s, bool isPrimary)
        {
            if (!row[0].Button) { Label(r, row[0].Text, desc, Muted); ShowTip(r, row[0]); return; }
            float gap = 8f * s, w = (r.width - gap * (row.Count - 1)) / row.Count;
            for (int i = 0; i < row.Count; i++)
                Button(row[i], new Rect(r.x + i * (w + gap), r.y, w, r.height), s, isPrimary && row.Count == 1);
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
        private static void Tabs(ConsoleWindow w, float x, float y, float width, float s)
        {
            Fill(new Rect(x, y + 36f * s, width, 1f), Line);
            float tx = x;
            foreach (var sc in w.AllScreens)
            {
                if (!sc.Visible) continue;
                string name = new string((sc.Name?.Display ?? "").ToCharArray());
                float tw = tab.CalcSize(new GUIContent(name)).x + 32f * s;
                var r = new Rect(tx, y, tw, 36f * s);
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
                tx += tw + 4f * s;
            }
        }

        private static void Styles(float s)
        {
            title = title ?? Text(Head, 16, FontStyle.Bold);
            tab = tab ?? Text(Head, 16, FontStyle.Bold, TextAnchor.MiddleCenter);
            desc = desc ?? Text(Body, 16, FontStyle.Normal, TextAnchor.UpperLeft, true);
            btn = btn ?? Text(Body, 16);
            primary = primary ?? Text(Head, 16, FontStyle.Bold, TextAnchor.MiddleCenter);
            tip = tip ?? Text(Body, 16, FontStyle.Italic, TextAnchor.UpperLeft, true);
            title.fontSize = Mathf.RoundToInt(32 * s);
            tab.fontSize = Mathf.RoundToInt(18 * s);
            desc.fontSize = Mathf.RoundToInt(15 * s);
            btn.fontSize = Mathf.RoundToInt(17 * s);
            primary.fontSize = Mathf.RoundToInt(26 * s);
            tip.fontSize = Mathf.RoundToInt(14 * s);
        }
    }
}
