#if UNITY_EDITOR || DEVELOPMENT_BUILD
using UnityEngine;

namespace HumanosVsPalomas
{
    internal sealed partial class MotionRoom
    {
        const float Sidebar = 314, Header = 72, Footer = 128, Row = 36, Section = 35, ListTop = 137;
        static readonly Color Ink = new Color32(23, 55, 53, 255);
        static readonly Color Teal = new Color32(18, 105, 94, 255);
        static readonly Color Red = new Color32(173, 64, 42, 255);
        static readonly Color Gold = new Color32(255, 200, 104, 255);
        static readonly Color Cream = new Color32(255, 242, 211, 255);
        static readonly Color Mint = new Color32(186, 212, 196, 255);
        static readonly string[] RateLabels = { "0.25x", "0.5x", "1x" };
        static float Scale => Mathf.Min(Screen.width / 1136f, Screen.height / 728f);
        static float ListHeight => Screen.height / Scale - ListTop - 78;
        GUIStyle label;
        Vector2 scroll;
        bool seeking;

        int First => Current.Motion.Avian ? FirstBird : 0;
        int Limit => Current.Motion.Avian ? Shots.Length : FirstBird;
        static bool Heading(int i) => i == 0 || Shots[i - 1].Group != Shots[i].Group;

        float Top(int until)
        {
            float y = 0;
            for (int i = First; i < until; ++i)
                y += Row + (Heading(i) ? Section : 0);
            return y;
        }

        void RevealRow()
        {
            float y = Top(index);
            float bottom = y + (Heading(index) ? Section : 0) + Row;
            scroll.y = Mathf.Clamp(scroll.y, bottom - ListHeight, y);
        }

        static void Fill(Rect area, Color tint)
        {
            var old = GUI.color;
            GUI.color = tint;
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = old;
        }

        void Text(Rect area, string value, int size, Color tint, bool bold = false,
            TextAnchor align = TextAnchor.MiddleLeft)
        {
            label.fontSize = size;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.normal.textColor = tint;
            label.alignment = align;
            GUI.Label(area, value, label);
        }

        bool Button(Rect area, string text, Color fill, int size = 15)
        {
            bool hover = area.Contains(Event.current.mousePosition);
            Fill(area, hover ? Color.Lerp(fill, Gold, .23f) : fill);
            Text(area, text, size, Cream, true, TextAnchor.MiddleCenter);
            return GUI.Button(area, GUIContent.none, GUIStyle.none);
        }

        void List(float height)
        {
            Fill(new Rect(0, 0, Sidebar, height), Ink);
            for (int i = 0; i < 16; ++i)
                Fill(new Rect(i * Sidebar / 16, 0, Sidebar / 16 + .3f, 8), i % 2 == 0 ? Red : Cream);
            Text(new Rect(20, 17, 271, 24), "EL MERCADO     /     MOVIMIENTO", 14, Gold, true);
            Text(new Rect(20, 36, 272, 42), "Animaciones", 29, Cream, true);
            bool bird = Current.Motion.Avian;
            if (Button(new Rect(17, 87, 140, 38), "Humanos   " + FirstBird, bird ? Teal : Red)) Select(0);
            if (Button(new Rect(160, 87, 137, 38), "Paloma   " + (Shots.Length - FirstBird), bird ? Red : Teal))
                Select(FirstBird);
            scroll = GUI.BeginScrollView(new Rect(0, ListTop, Sidebar, ListHeight), scroll,
                new Rect(0, 0, Sidebar - 22, Top(Limit)), false, false);
            float y = 0;
            for (int i = First; i < Limit; ++i)
            {
                if (Heading(i))
                {
                    Text(new Rect(19, y, 270, Section), Shots[i].Group.ToUpperInvariant(), 13, Gold, true);
                    y += Section;
                }
                var area = new Rect(12, y, Sidebar - 36, Row - 2);
                bool selected = i == index;
                if (selected || area.Contains(Event.current.mousePosition))
                    Fill(area, selected ? Cream : Teal);
                Text(new Rect(21, y, 30, Row), (i + 1).ToString("00"), 13, selected ? Red : Mint, true);
                Text(new Rect(54, y, 234, Row), Shots[i].Title, 16, selected ? Ink : Cream, selected);
                if (GUI.Button(area, GUIContent.none, GUIStyle.none)) Select(i);
                y += Row;
            }
            GUI.EndScrollView();
            if (Button(new Rect(17, height - 60, Sidebar - 34, 41), "Esc    Volver a la plaza", Teal, 16))
                Exit = true;
        }

        void Timeline(float x, float y, float width)
        {
            var area = new Rect(x, y, width, 29);
            var e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 0 && area.Contains(e.mousePosition))
            {
                seeking = true;
                playing = false;
            }
            if (seeking && (e.type == EventType.MouseDown || e.type == EventType.MouseDrag))
            {
                Seek(Mathf.Round(Mathf.InverseLerp(x, x + width, e.mousePosition.x) * Current.Motion.frames));
                e.Use();
            }
            if (e.rawType == EventType.MouseUp) seeking = false;
            float elapsed = width * Frame / Current.Motion.frames;
            Fill(new Rect(x, y + 12, width, 5), Teal);
            Fill(new Rect(x, y + 12, elapsed, 5), Gold);
            Fill(new Rect(x + elapsed - 4, y + 6, 8, 17), Cream);
        }

        internal void Draw()
        {
            if (clean) return;
            label ??= new GUIStyle(GUI.skin.label)
            {
                padding = new RectOffset(), clipping = TextClipping.Clip, richText = false
            };
            var previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(Scale, Scale, 1));
            float height = Screen.height / Scale, width = Screen.width / Scale - Sidebar;
            List(height);
            GUI.BeginGroup(new Rect(Sidebar, 0, width, height));
            Fill(new Rect(0, 0, width, Header + 1), Cream);
            Text(new Rect(25, 0, width - 255, Header), Current.Title, 25, Ink, true);
            if (Current.Motion.Avian)
                Text(new Rect(width - 218, 0, 194, Header), "PALOMA", 15, Teal, true, TextAnchor.MiddleRight);
            else if (Button(new Rect(width - 218, 15, 194, 42), crowd.Cast[cast].name + "    /    Tab", Teal, 16))
                NextLook();
            float y = height - Footer;
            Fill(new Rect(0, y - 1, width, Footer + 1), Ink);
            Timeline(28, y + 6, width - 56);
            if (Button(new Rect(25, y + 41, 46, 39), "<", Teal, 19)) Select(index - 1);
            if (Button(new Rect(76, y + 41, 141, 39), playing ? "Pausa" : "Reproducir", Red, 16)) playing = !playing;
            if (Button(new Rect(222, y + 41, 46, 39), ">", Teal, 19)) Select(index + 1);
            if (Button(new Rect(281, y + 41, 46, 39), "-1", Teal)) Step(-1);
            if (Button(new Rect(332, y + 41, 46, 39), "+1", Teal)) Step(1);
            if (Button(new Rect(391, y + 41, 76, 39), RateLabels[rate], Teal)) rate = (rate + 1) % Rates.Length;
            Text(new Rect(478, y + 41, width - 504, 39),
                $"F {Mathf.RoundToInt(Frame):000} / {Current.Motion.frames:000}      {Frame / 60:0.00} s",
                17, Gold, true, TextAnchor.MiddleRight);
            Text(new Rect(26, y + 84, width - 48, 34),
                "Botón derecho   Girar      Rueda   Zoom      R   Centrar      H   Ocultar      L   " +
                (fill.enabled ? "Luz de apoyo" : "Luz de partida"),
                15, Mint);
            GUI.EndGroup();
            GUI.matrix = previous;
        }
    }
}
#endif
