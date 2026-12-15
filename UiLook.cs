using BrilliantSkies.Core.UiSounds;
using BrilliantSkies.Ui.Displayer;
using System.Collections.Generic;
using UnityEngine;

namespace TTHPotateUI
{
    // The launcher look shared by every restyled menu: flat navy panels, thin borders, Bahnschrift text,
    // condensed bold headings and the launcher's amber highlight.
    public static class UiLook
    {
        public static readonly Color Back = new Color(0.086f, 0.106f, 0.141f, 0.97f);   // panel
        public static readonly Color Field = new Color(0.118f, 0.145f, 0.188f, 1f);     // boxes
        public static readonly Color Hover = new Color(0.165f, 0.2f, 0.255f, 1f);
        public static readonly Color Line = new Color(0.22f, 0.27f, 0.34f, 1f);         // borders
        public static readonly Color Muted = new Color(0.62f, 0.67f, 0.74f, 1f);        // small text
        public static readonly Color Amber = new Color(0.96f, 0.66f, 0.2f, 1f);         // launcher highlight
        public static readonly Color AmberHover = new Color(1f, 0.74f, 0.32f, 1f);
        public static readonly Color Ink = new Color(0.08f, 0.09f, 0.11f, 1f);          // text on amber

        private static Font body;

        public static Font Body => body ?? (body = Font.CreateDynamicFontFromOSFont(new[] { "Bahnschrift", "Segoe UI" }, 16));
        // One font object only: a second font made from the same Windows font file (Bahnschrift Condensed) made
        // IMGUI draw other strings in its labels. Headings use bold of this one.
        public static Font Head => Body;

        public static GUIStyle Text(Font f, float size, FontStyle fs = FontStyle.Normal, TextAnchor a = TextAnchor.MiddleLeft, bool wrap = false) =>
            new GUIStyle { font = f, fontSize = Mathf.RoundToInt(size), fontStyle = fs, alignment = a, wordWrap = wrap, richText = true, clipping = TextClipping.Clip };

        // A copy of a game picture with mipmaps, so it stays sharp (not jagged) when drawn smaller than it is.
        private static readonly Dictionary<Texture2D, RenderTexture> SharpCache = new Dictionary<Texture2D, RenderTexture>();
        public static Texture Sharp(Texture2D tex)
        {
            if (tex == null) return null;
            if (SharpCache.TryGetValue(tex, out var rt) && rt != null && rt.IsCreated()) return rt;
            if (SharpCache.Count > 800) return tex; // ponytail: no eviction; a cap keeps memory bounded
            var prev = RenderTexture.active;
            try
            {
                rt = new RenderTexture(tex.width, tex.height, 0, RenderTextureFormat.ARGB32)
                {
                    useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Trilinear, anisoLevel = 8,
                    wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave
                };
                rt.Create();
                Graphics.Blit(tex, rt);
                SharpCache[tex] = rt;
                return rt;
            }
            catch { return tex; }
            finally { RenderTexture.active = prev; }
        }

        public static float Scale => Mathf.Clamp(Screen.height / 1080f, 0.75f, 2f);

        public static void Fill(Rect r, Color c)
        {
            if (Event.current.type != EventType.Repaint) return;
            var old = GUI.color;
            GUI.color = c * old;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        public static void Frame(Rect r, Color c)
        {
            Fill(new Rect(r.x, r.y, r.width, 1f), c);
            Fill(new Rect(r.x, r.yMax - 1f, r.width, 1f), c);
            Fill(new Rect(r.x, r.y, 1f, r.height), c);
            Fill(new Rect(r.xMax - 1f, r.y, 1f, r.height), c);
        }

        public static void Label(Rect r, string s, GUIStyle st, Color c)
        {
            st.normal.textColor = c;
            GUI.Label(r, s, st);
        }

        public static bool Click(Rect r)
        {
            var e = Event.current;
            if (e.type != EventType.MouseDown || e.button != 0 || !r.Contains(e.mousePosition)) return false;
            e.Use();
            GUISoundManager.GetSingleton()?.PlayBeep();
            return true;
        }

        // Tell the game the mouse is over a GUI element, so a click here does nothing in the world behind.
        public static void Block(Rect r)
        {
            if (r.Contains(Event.current.mousePosition)) GuiDisplayBase._mouseOverGuiElement = 2;
        }
    }
}
