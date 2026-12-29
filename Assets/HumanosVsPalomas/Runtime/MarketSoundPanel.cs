using UnityEngine;
using Bus = HumanosVsPalomas.MarketLevels.Bus;

namespace HumanosVsPalomas
{
    internal sealed partial class MarketAudio
    {
        public bool Adjusting { get; private set; }
        bool resume, connected;
        GameObject adjustingFor;

        internal bool AudioKeys()
        {
            if (Adjusting)
            {
                if (connected != game.Session.Online || game.Player != adjustingFor || !game.MenuOpen)
                    EndAdjustment(false);
                else if (Input.GetKeyDown(KeyCode.F8) || Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Tab))
                    EndAdjustment(true);
                else if (Input.GetKeyDown(KeyCode.Backspace)) Levels.Reset();
                else if (game.Session.InRound && Input.GetKeyDown(KeyCode.M))
                    game.Session.Voice.Muted = !game.Session.Voice.Muted;
                return true;
            }
            if (!Input.GetKeyDown(KeyCode.F8) || game.Session.Online && !game.MenuOpen) return false;
            BeginAdjustment();
            return true;
        }

        internal void BeginAdjustment()
        {
            if (Adjusting) return;
            connected = game.Session.Online;
            resume = !game.MenuOpen;
            adjustingFor = game.Player;
            game.ShowMenu(true);
            Adjusting = true;
        }

        internal void EndAdjustment(bool restore)
        {
            Adjusting = false;
            Levels.Save();
            if (restore && resume && adjustingFor && adjustingFor == game.Player && !game.Session.Online)
                game.ShowMenu(false);
            adjustingFor = null;
        }
    }

    internal sealed partial class PlazaMenu
    {
        static readonly (Bus bus, string label)[] Strips =
        {
            (Bus.Master, "General"), (Bus.Music, "Música"), (Bus.Ambience, "Ambiente"),
            (Bus.World, "Efectos"), (Bus.Voice, "Voz de proximidad"),
            (Bus.Crowd, "Murmullo de la plaza"), (Bus.Coast, "Mar, viento y gaviotas"),
            (Bus.Footsteps, "Pasos"), (Bus.Wings, "Alas"), (Bus.Props, "Terrazas")
        };

        // Uses the same 880 x 600 coordinates and menu colours as the role selector.
        void SoundPage(MarketAudio audio)
        {
            var levels = audio.Levels;
            Text(32, 24, 540, 56, "Sonido", 38, Cream, true);
            Text(480, 32, 366, 40, "EL MERCADO     /     MEZCLA LOCAL", 15, Gold, true, TextAnchor.MiddleRight);
            for (int col = 0; col < 2; ++col)
            {
                int x = 32 + col * 414;
                Fill(x, 96, 402, 392, Cream);
                Text(x + 24, 109, 340, 37, col == 0 ? "Volúmenes" : "Detalle de la plaza", 23, Ink, true);
                for (int row = 0; row < 5; ++row)
                {
                    var (bus, name) = Strips[col * 5 + row];
                    Fader(levels, bus, name, x + 24, 153 + row * 65);
                }
            }
            string hint = game.Player && !session.Online
                ? "Escucha los cambios en directo. La marca de cada barra indica la mezcla original."
                : "Los ajustes se guardan en este equipo. La marca indica la mezcla original.";
            Text(32, 488, 816, 39, hint, 17, Gold);
            if (Button(32, 530, 248, 46, "Restablecer mezcla", Teal)) levels.Reset();
            if (Button(620, 530, 228, 46, "F8    Volver", Red)) audio.EndAdjustment(true);
        }

        void Fader(MarketLevels levels, Bus bus, string title, float x, float y)
        {
            const float wide = 354;
            var area = new Rect(x, y + 24, wide, 27);
            int id = GUIUtility.GetControlID(FocusType.Keyboard, area);
            var e = Event.current;
            float value = levels.Level(bus);
            if (e.type == EventType.MouseDown && e.button == 0 && area.Contains(e.mousePosition))
            {
                GUIUtility.hotControl = id;
                GUIUtility.keyboardControl = id;
            }
            if (GUIUtility.hotControl == id)
            {
                if (e.type is EventType.MouseDown or EventType.MouseDrag)
                {
                    value = Mathf.Clamp01((e.mousePosition.x - x) / wide);
                    levels.Level(bus, value);
                    e.Use();
                }
                else if (e.type == EventType.MouseUp)
                {
                    GUIUtility.hotControl = 0;
                    e.Use();
                }
            }
            if (GUIUtility.keyboardControl == id && e.type == EventType.KeyDown &&
                e.keyCode is KeyCode.LeftArrow or KeyCode.RightArrow)
            {
                value = Mathf.Clamp01(value + (e.keyCode == KeyCode.LeftArrow ? -.025f : .025f));
                levels.Level(bus, value);
                e.Use();
            }
            var tint = bus == Bus.Master ? Red : Teal;
            Text(x, y, 246, 26, title, 17, Ink, true);
            Text(x + 247, y, 107, 26, value <= 0 ? "Silencio" : $"{Mathf.RoundToInt(value * 100)} %",
                16, tint, true, TextAnchor.MiddleRight);
            Fill(x, y + 34, wide, 6, new Color32(213, 203, 176, 255));
            Fill(x, y + 34, wide * value, 6, tint);
            Fill(x + wide * .8f - 1, y + 30, 2, 14, Ink);
            Fill(x + wide * value - 6, y + 27, 12, 20, tint);
            if (GUIUtility.keyboardControl == id) Fill(x + wide * value - 3, y + 32, 6, 10, Cream);
        }
    }
}
