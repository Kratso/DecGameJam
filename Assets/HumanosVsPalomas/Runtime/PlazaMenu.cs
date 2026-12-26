using Unity.Netcode;
using UnityEngine;

namespace HumanosVsPalomas
{
    // Match the existing IMGUI team selector. No Canvas or scene dependencies.
    internal sealed class PlazaMenu
    {
        static readonly Color Ink = new Color32(23, 55, 53, 255);
        static readonly Color Teal = new Color32(18, 105, 94, 255);
        static readonly Color Red = new Color32(173, 64, 42, 255);
        static readonly Color Cream = new Color32(255, 242, 211, 255);
        static readonly Color Paper = new Color32(242, 224, 188, 255);
        static readonly Color Gold = new Color32(255, 200, 104, 255);
        static readonly Color Shade = new Color32(12, 31, 31, 229);
        readonly TeamTest game;
        readonly PlazaSession session;
        GUIStyle label, field;
        string lobbyId = "";
        public bool Editing { get; private set; }

        public PlazaMenu(TeamTest game, PlazaSession session)
        {
            this.game = game;
            this.session = session;
        }

        public void Draw(PigeonControls bird)
        {
            label ??= new GUIStyle(GUI.skin.label)
            {
                padding = new RectOffset(), clipping = TextClipping.Clip, richText = false
            };
            var previous = GUI.matrix;
            Editing = false;
            if (game.MenuOpen)
            {
                Fill(0, 0, Screen.width, Screen.height, new Color32(9, 25, 30, 95));
                float scale = Mathf.Min(Screen.width / 960f, Screen.height / 680f);
                GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 880 * scale) / 2,
                    (Screen.height - 600 * scale) / 2, 0), Quaternion.identity, Vector3.one * scale);
                Fill(6, 8, 880, 600, new Color32(0, 0, 0, 76));
                Fill(0, 0, 880, 600, Ink);
                for (int i = 0; i < 22; ++i)
                    Fill(i * 40, 0, 40, 10, i % 2 == 0 ? Cream : Red);
                Text(34, 24, 570, 56, "Humanos vs. Palomas", 37, Cream, true);
                Text(600, 32, 246, 40, "EL MERCADO", 17, Gold, true, TextAnchor.MiddleRight);
                if (!session.Online) Welcome();
                else if (session.State == PlazaSession.Phase.Connected && session.Room) Lobby(session.Room);
                else Connecting();
            }
            else
                Hud(bird);
            GUI.matrix = previous;
        }

        void Welcome()
        {
            Fill(32, 96, 402, 392, Cream);
            Fill(446, 96, 402, 392, Cream);
            Text(58, 112, 355, 52, "Play on Steam", 27, Ink, true);
            Text(58, 161, 350, 28, "2–12 friends   /   Random teams", 17, Teal, true);
            Text(58, 196, 355, 56, "Hold V to talk to nearby players.\nBoth teams can hear you.", 17, Ink);
            if (Button(58, 269, 350, 58, "Host a lobby", Teal))
                session.Host();
            Text(58, 341, 350, 36, "Join with a lobby ID", 16, Ink, true);
            var input = new Rect(58, 382, 239, 51);
            Fill(input.x, input.y, input.width, input.height, Ink);
            field ??= new GUIStyle(GUI.skin.textField)
            {
                alignment = TextAnchor.MiddleLeft, fontSize = 17, padding = new RectOffset(10, 10, 2, 2)
            };
            GUI.SetNextControlName("SteamLobbyId");
            lobbyId = GUI.TextField(input, lobbyId, 20, field);
            Editing = GUI.GetNameOfFocusedControl() == "SteamLobbyId";
            if (Button(305, 382, 103, 51, "Join", Teal) ||
                Editing && Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Return)
                session.Join(lobbyId.Trim());
            Text(58, 438, 350, 32, "You can also accept a Steam invite.", 15, Ink);

            Text(472, 112, 350, 52, "Explore solo", 27, Ink, true);
            Text(472, 161, 350, 28, "Switch characters at any time", 17, Teal, true);
            if (Button(472, 207, 350, 52, "1    Human", Red))
                game.Choose(TeamTest.Team.Human);
            Text(472, 266, 350, 45, "WASD to walk, Shift to run, Space to jump.", 16, Ink);
            if (Button(472, 322, 350, 52, "2    Pigeon", Teal))
                game.Choose(TeamTest.Team.Paloma);
            Text(472, 380, 350, 87, "WASD to steer, Space to climb, Ctrl to land.\nE to perch. Hold left click to aim,\nthen release to dive.", 16, Ink);
            if (game.Player && Button(32, 532, 196, 44, "Tab   Resume", Teal))
                game.ShowMenu(false);
            if (Button(711, 532, 137, 44, "Quit", Red))
                Application.Quit();
            Text(32, 492, 816, 37, session.Message, 16, Gold, true);
            if (!game.Player)
                Text(32, 532, 640, 44, "Mouse   Look around      /      Tab or Esc   Menu", 16, Cream);
        }

        void Connecting()
        {
            Text(34, 220, 812, 90, session.Message, 22, Cream, true, TextAnchor.MiddleCenter);
            if (session.State != PlazaSession.Phase.Leaving && Button(320, 329, 240, 54, "Cancel", Red))
                session.Leave();
        }

        void Lobby(PlazaRoom room)
        {
            bool host = room.IsServer;
            bool playing = room.Playing;
            Text(32, 85, 300, 45, $"Players   {room.Count} / {PlazaSession.Capacity}", 23, Cream, true);
            if (session.Steam.Id != 0 && !playing)
            {
                Text(275, 85, 254, 44, session.Steam.Id.ToString(), 17, Gold, true, TextAnchor.MiddleRight);
                if (Button(546, 86, 133, 42, "Copy ID", Teal))
                {
                    GUIUtility.systemCopyBuffer = session.Steam.Id.ToString();
                    session.Message = "Lobby ID copied.";
                }
                if (Button(687, 86, 161, 42, "Invite friends", Teal) && !session.Steam.Invite())
                    session.Message = "Steam overlay unavailable. Share the lobby ID instead.";
            }
            for (int i = 0; i < PlazaSession.Capacity; ++i)
            {
                int x = 32 + i % 2 * 412, y = 144 + i / 2 * 45;
                Fill(x, y, 404, 41, i < room.Count ? Cream : new Color32(41, 79, 74, 255));
                if (i >= room.Count) continue;
                var member = room[i];
                ulong id = member.ClientId;
                bool me = id == session.Manager.LocalClientId;
                string name = session.Steam.Name(member.SteamId) ?? $"Player {id + 1}";
                Text(x + 13, y, 75, 41, id == NetworkManager.ServerClientId ? "HOST" : $"#{i + 1}", 14, Teal, true);
                Text(x + 82, y, 216, 41, name, 17, Ink, true);
                if (session.Voice.Hearing(id))
                    Fill(x, y, 6, 41, Gold);
                if (me)
                    Text(x + 304, y, 90, 41, "YOU", 14, Teal, true, TextAnchor.MiddleCenter);
                else if (Button(x + 304, y + 4, 96, 33, session.Voice.IsMuted(id) ? "Unmute" : "Mute", Teal))
                    session.Voice.Toggle(id);
            }

            if (playing && game.Player)
            {
                string help = game.Current == TeamTest.Team.Human ? "WASD   Move     Shift   Run     E   Use a stop or street" :
                    "WASD   Fly     Space   Climb     Ctrl   Land     E   Perch     Left click   Dive";
                Text(32, 424, 816, 42, help, 17, Cream, true);
                if (Button(32, 532, 210, 46, "Tab   Resume", Teal))
                    game.ShowMenu(false);
                if (host && Button(255, 532, 208, 46, "End round", Red))
                    room.ReturnToLobby();
            }
            else
            {
                Text(32, 424, 185, 42, $"Pigeons    {room.Pigeons}", 21, Cream, true);
                if (host && Button(215, 424, 50, 42, "−", Teal, room.Pigeons > 1))
                    room.SetPigeons(room.Pigeons - 1);
                if (host && Button(273, 424, 50, 42, "+", Teal, room.Pigeons < room.Count - 1))
                    room.SetPigeons(room.Pigeons + 1);
                Text(338, 424, 510, 42, room.Count < 2 ? "Invite at least one other player." :
                    !room.CanDraw ? "Leave at least one player on each team." :
                    host ? "Everyone gets a random role." : "Waiting for the host to draw teams.", 16, Gold);
                if (host && Button(32, 532, 210, 46, "Draw teams", Teal, room.CanDraw))
                    room.Draw();
            }
            Text(32, 472, 816, 46, session.Message.Length > 0 ? session.Message :
                $"{session.Voice.Status}   /   Both teams within {ProximityVoice.Range:0} m can hear you.", 16, Gold);
            if (Button(477, 532, 185, 46, session.Voice.Muted ? "Unmute all" : "Mute all", Teal))
                session.Voice.Muted = !session.Voice.Muted;
            if (Button(676, 532, 172, 46, "Leave lobby", Red))
                session.Leave();
        }

        void Hud(PigeonControls bird)
        {
            float scale = Mathf.Min(Screen.width / 1120f, Screen.height / 680f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            float width = Screen.width / scale;
            Fill(20, 20, 322, 44, Shade);
            Text(35, 20, 300, 44, $"{(bird ? "Pigeon" : "Human")}     /     Tab   Menu", 17, Cream, true);
            if (session.Online)
            {
                var voice = session.Voice;
                Fill(width - 405, 20, 385, 44, voice.Talking ? Teal : Shade);
                Text(width - 390, 20, 360, 44, $"{voice.Status}     /     M   {(voice.Muted ? "Unmute" : "Mute all")}",
                    16, voice.Talking ? Cream : Gold, true, TextAnchor.MiddleCenter);
            }
            if (!bird)
            {
                if (session.Online && game.Player && game.Player.TryGetComponent<PlazaAvatar>(out var avatar))
                    Errands(avatar, width, Screen.height / scale);
                return;
            }
            var motor = bird.GetComponent<PigeonMotor>();
            string message = motor.RecoveryLeft > 0 ? $"Recovering  {motor.RecoveryLeft:0.0}" :
                motor.Current == PigeonMotor.Mode.Perch ? "Space   Take off" : bird.PerchInReach ? "E   Perch" : null;
            Prompt(message, 230, width, Screen.height / scale);
        }

        // Only this player has the list. Nothing in the plaza shows whose errand it is.
        void Errands(PlazaAvatar avatar, float width, float height)
        {
            if (avatar.ToDo == 0)
                return;
            Fill(20, 72, 322, 98, Shade);
            int count = 0;
            float y = 104;
            foreach (var (task, text) in Names)
            {
                if ((avatar.ToDo & task) == 0) continue;
                bool done = (avatar.Done & task) != 0;
                if (done) ++count;
                Text(35, y, 300, 28, (done ? "Done   " : "To do   ") + text, 16, done ? Gold : Cream);
                y += 29;
            }
            Text(35, 76, 300, 28, $"Your errands     {count} / {Names.Length}", 15, Gold, true);
            Prompt(Situation(avatar), 420, width, height);
        }

        static readonly (PlazaAvatar.Tasks, string)[] Names =
        {
            (PlazaAvatar.Tasks.Paper, "Buy a newspaper"), (PlazaAvatar.Tasks.Street, "Leave and come back")
        };

        static string Situation(PlazaAvatar avatar)
        {
            var trip = avatar.Outing;
            switch (trip.Stage)
            {
                case PlazaAvatar.Stage.Leaving: return "Leaving the plaza";
                case PlazaAvatar.Stage.Away:
                    return avatar.Left > 0 ? $"Back in  {Mathf.CeilToInt(avatar.Left)}" : "Waiting for a quiet street";
                case PlazaAvatar.Stage.Returning:
                    return trip.Note == PlazaAvatar.Note.Watched ? "Somebody was watching" :
                        trip.Note == PlazaAvatar.Note.Blocked ? "The street was blocked" : "Coming back";
            }
            var stop = avatar.AtStop;
            switch (stop.Step)
            {
                case PlazaAvatar.Step.InLine:
                    return (stop.Place == 1 ? "Your turn" : $"Number {stop.Place} in line") + "     Move to leave";
                case PlazaAvatar.Step.Buying: return "Buying a newspaper";
                case PlazaAvatar.Step.SteppingAside: return "Stepping aside";
                case PlazaAvatar.Step.Reading: return "Reading     Move to stop";
                case PlazaAvatar.Step.Stopping: return null;
            }
            switch (stop.Refusal)
            {
                case PlazaAvatar.Refusal.LineFull: return "Line full";
                case PlazaAvatar.Refusal.GoToBack: return "Move to the back of the line";
                case PlazaAvatar.Refusal.GoToCounter: return "Step up to the counter";
                case PlazaAvatar.Refusal.Blocked: return "Somebody or something is in the way";
                case PlazaAvatar.Refusal.NoRoomToRead: return "Find a clear spot to read";
            }
            switch (avatar.Available)
            {
                case PlazaAvatar.Offer.Line: return "E   Join the newspaper line";
                case PlazaAvatar.Offer.Read: return "E   Read the paper";
                case PlazaAvatar.Offer.Street:
                    return trip.Note == PlazaAvatar.Note.Blocked ? "E   Leave from the middle of the street" : "E   Leave by this street";
            }
            return avatar.Shown && avatar.Left > 0 && PlazaCrowd.StreetAt(avatar.Shown.position) >= 0
                ? $"Leave again in  {Mathf.CeilToInt(avatar.Left)}" : null;
        }

        void Prompt(string message, float size, float width, float height)
        {
            if (message == null) return;
            float x = (width - size) / 2, y = height - 74;
            Fill(x, y, size, 46, Shade);
            Text(x, y, size, 46, message, 19, Cream, true, TextAnchor.MiddleCenter);
        }

        void Text(float x, float y, float w, float h, string copy, int size, Color tint, bool bold = false,
            TextAnchor align = TextAnchor.MiddleLeft)
        {
            label.fontSize = size;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            label.normal.textColor = tint;
            label.alignment = align;
            GUI.Label(new Rect(x, y, w, h), copy, label);
        }

        bool Button(float x, float y, float w, float h, string text, Color tint, bool enabled = true)
        {
            var area = new Rect(x, y, w, h);
            bool hover = area.Contains(Event.current.mousePosition);
            Fill(x, y, w, h, !enabled ? new Color32(62, 86, 81, 255) : hover ? Color.Lerp(tint, Cream, 0.13f) : tint);
            Text(x, y, w, h, text, h < 40 ? 15 : 18, enabled ? Cream : Paper, true, TextAnchor.MiddleCenter);
            return enabled && GUI.Button(area, GUIContent.none, GUIStyle.none);
        }

        static void Fill(float x, float y, float w, float h, Color tint)
        {
            var color = GUI.color;
            GUI.color = tint;
            GUI.DrawTexture(new Rect(x, y, w, h), Texture2D.whiteTexture);
            GUI.color = color;
        }
    }
}
