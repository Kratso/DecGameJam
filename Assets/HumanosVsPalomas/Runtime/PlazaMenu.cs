using Unity.Netcode;
using UnityEngine;

namespace HumanosVsPalomas
{
    // Match the existing IMGUI team selector. No Canvas or scene dependencies.
    internal sealed partial class PlazaMenu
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
            var round = session.Room ? session.Room.State : default;
            bool countdown = round.Active && round.Stage < MatchRound.Phase.Playing;
            if (game.MenuOpen)
            {
                // Before play, standing still among frozen neighbours could give somebody away.
                Fill(0, 0, Screen.width, Screen.height, countdown ? Ink : new Color32(9, 25, 30, 95));
                float scale = Mathf.Min(Screen.width / 960f, Screen.height / 680f);
                GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 880 * scale) / 2,
                    (Screen.height - 600 * scale) / 2, 0), Quaternion.identity, Vector3.one * scale);
                Fill(6, 8, 880, 600, new Color32(0, 0, 0, 76));
                Fill(0, 0, 880, 600, Ink);
                for (int i = 0; i < 22; ++i)
                    Fill(i * 40, 0, 40, 10, i % 2 == 0 ? Cream : Red);
                var audio = MarketAudio.Instance;
                if (audio && audio.Adjusting)
                {
                    SoundPage(audio);
                    GUI.matrix = previous;
                    return;
                }
                Text(34, 24, 570, 56, "Humanos vs. Palomas", 37, Cream, true);
                if (audio)
                {
                    if (Button(665, 30, 183, 44, "F8    Sonido", Teal)) audio.BeginAdjustment();
                }
                else Text(600, 32, 246, 40, "EL MERCADO", 17, Gold, true, TextAnchor.MiddleRight);
                if (!session.Online) Welcome();
                else if (session.State == PlazaSession.Phase.Connected && session.Room)
                {
                    if (round.Active && round.Stage == MatchRound.Phase.Finished) Results(session.Room, round);
                    else Lobby(session.Room);
                }
                else Connecting();
            }
            else if (countdown)
                RoleCard(round);
            else
                Hud(bird, round);
            GUI.matrix = previous;
        }

        // The screens of a scored round are placeholders. #48 and #54 own the final ones.
        // A guest's estimate of the server clock runs slightly behind. Never show more than the full stage.
        float Remaining(RoundState round) =>
            Mathf.Clamp((float)(round.Until - session.MatchTime), 0,
                (round.Stage == MatchRound.Phase.Countdown ? MatchRound.CountdownTicks : MatchRound.PlayTicks) /
                (float)MatchRound.Hz);

        static string Clock(float seconds) => $"{(int)seconds / 60}:{(int)seconds % 60:00}";

        void RoleCard(RoundState round)
        {
            float scale = Mathf.Min(Screen.width / 960f, Screen.height / 680f);
            Fill(0, 0, Screen.width, Screen.height, Ink);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            float width = Screen.width / scale, y = Screen.height / scale / 2 - 170;
            bool human = game.Current == TeamTest.Team.Human;
            Text(0, y, width, 70, human ? "You are a human" : "You are a pigeon", 48, Gold, true, TextAnchor.MiddleCenter);
            Text(0, y + 84, width, 70, human
                ? "Do your errands and stay alive until time runs out.\nBlend in with the neighbours."
                : "Find every human before time runs out.\nHitting neighbours costs your team.", 22, Cream, false, TextAnchor.MiddleCenter);
            string count = round.Stage == MatchRound.Phase.Countdown
                ? Mathf.Max(1, Mathf.CeilToInt(Remaining(round))).ToString() : "Waiting for everybody";
            // The list arrives with the countdown. It belongs to this player alone.
            if (human && session.Avatars.TryGetValue(session.Manager.LocalClientId, out var mine))
            {
                string list = "";
                foreach (var (errand, text) in ErrandNames)
                    if ((mine.Own.Assigned & errand) != 0) list += (list.Length > 0 ? "     /     " : "") + text;
                Text(0, y + 168, width, 40, list, 21, Gold, true, TextAnchor.MiddleCenter);
            }
            Text(0, y + 210, width, 100, count, round.Stage == MatchRound.Phase.Countdown ? 78 : 26, Cream, true,
                TextAnchor.MiddleCenter);
        }

        static string LimitText(int limit) => limit == RoundState.Unlimited ? "Unlimited" :
            limit == 0 ? "1 per human" : limit.ToString();

        static string Mistakes(RoundState round) => round.Limit == RoundState.Unlimited
            ? $"{round.Mistakes}  (unlimited)" : $"{round.Mistakes} / {round.Limit}";

        void Results(PlazaRoom room, RoundState round)
        {
            var (winner, reason) = round.Outcome switch
            {
                MatchRound.Result.LastHumanDown => ("Pigeons win", "They found every human."),
                MatchRound.Result.MistakeLimit => ("Humans win", "The pigeons hit too many neighbours."),
                MatchRound.Result.LivingFinisher => ("Humans win", "Somebody finished their errands and survived."),
                _ => ("Draw", "Humans survived, but nobody alive finished their errands.")
            };
            Text(34, 110, 812, 70, winner, 48, Gold, true, TextAnchor.MiddleCenter);
            Text(34, 184, 812, 36, reason, 21, Cream, false, TextAnchor.MiddleCenter);
            Text(34, 244, 812, 34, $"Time   {Clock(round.Elapsed)}          Neighbours hit   {Mistakes(round)}", 19,
                Cream, true, TextAnchor.MiddleCenter);
            if (session.Avatars.TryGetValue(session.Manager.LocalClientId, out var mine))
            {
                var own = mine.Own;
                Text(34, 306, 812, 34, mine.IsPigeon
                    ? $"You hit {own.Hits} human{(own.Hits == 1 ? "" : "s")} and {own.Mistakes} neighbour{(own.Mistakes == 1 ? "" : "s")}, and missed {own.Misses}."
                    : $"You did {Count(own.Assigned & own.Done)} of {Count(own.Assigned)} errands and {(mine.Alive ? "survived" : "were caught")}.",
                    19, Gold, true, TextAnchor.MiddleCenter);
            }
            if (!room.IsServer)
                Text(34, 460, 812, 36, "Waiting for the host to return to the lobby.", 17, Cream, false, TextAnchor.MiddleCenter);
            else if (Button(32, 532, 210, 46, "Back to lobby", Teal))
                room.ReturnToLobby();
            if (Button(676, 532, 172, 46, "Leave lobby", Red))
                session.Leave();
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
            Text(472, 266, 350, 45, "WASD   Walk    Shift   Run    Space   Jump\nE   Join a line or read your paper", 16, Ink);
            if (Button(472, 322, 350, 52, "2    Pigeon", Teal))
                game.Choose(TeamTest.Team.Paloma);
            Text(472, 380, 350, 87, "WASD to steer, Space to climb, Ctrl to land.\nE to perch. Hold left click to aim,\nthen release to dive. Right click to zoom.", 16, Ink);
            if (game.Player && Button(32, 532, 196, 44, "Tab   Resume", Teal))
                game.ShowMenu(false);
#if UNITY_EDITOR || DEBUG
            if (session.Crowd && Button(457, 532, 235, 44, "F6    Animaciones", Teal))
                game.TogglePreview();
#endif
            if (Button(711, 532, 137, 44, "Quit", Red))
                Application.Quit();
            Text(32, 492, 816, 37, session.Message, 16, Gold, true);
            if (!game.Player)
                Text(32, 532, 415, 44, "Mouse   Look around      /      Tab or Esc   Menu", 16, Cream);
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
                bool ready = !playing && room.IsReady(i);
                Text(x + 82, y, ready ? 150 : 216, 41, name, 17, Ink, true);
                if (ready)
                    Text(x + 236, y, 64, 41, "READY", 14, Red, true);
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
                    "WASD   Fly     Space   Climb     Ctrl   Land     E   Perch     Left click   Dive\nHold right click   Zoom     Middle click or Q   Mark a pedestrian";
                Text(32, 424, 816, 42, help, 16, Cream, true);
                if (Button(32, 532, 210, 46, "Tab   Resume", Teal))
                    game.ShowMenu(false);
                if (host && Button(255, 532, 208, 46, room.State.Active ? "Cancel match" : "End round", Red))
                    room.ReturnToLobby();
            }
            else
            {
                Text(32, 424, 185, 42, $"Pigeons    {room.Pigeons}", 21, Cream, true);
                if (host && Button(215, 424, 50, 42, "−", Teal, room.Pigeons > 1))
                    room.SetPigeons(room.Pigeons - 1);
                if (host && Button(273, 424, 50, 42, "+", Teal, room.Pigeons < room.Count - 1))
                    room.SetPigeons(room.Pigeons + 1);
                bool scored = session.Crowd;
                if (scored)
                {
                    // One per human, then 1 to 99, then unlimited.
                    int limit = room.Limit;
                    Text(350, 424, 340, 42, $"Neighbours allowed    {LimitText(limit)}", 19, Cream, true);
                    if (host && Button(740, 424, 50, 42, "−", Teal, limit != 0))
                        room.SetLimit(limit == RoundState.Unlimited ? 99 : limit - 1);
                    if (host && Button(798, 424, 50, 42, "+", Teal, limit != RoundState.Unlimited))
                        room.SetLimit(limit == 99 ? RoundState.Unlimited : limit + 1);
                }
                if (host && Button(32, 532, 210, 46, scored ? "Start match" : "Draw teams", Teal,
                    scored ? room.CanStart : room.CanDraw))
                {
                    if (scored) room.StartMatch();
                    else room.Draw();
                }
                else if (!host && !playing && scored)
                {
                    bool ready = false;
                    for (int i = 0; i < room.Count; ++i)
                        ready |= room[i].ClientId == session.Manager.LocalClientId && room.IsReady(i);
                    if (Button(32, 532, 210, 46, ready ? "Not ready" : "Ready", ready ? Red : Teal))
                        room.ReadyRpc(!ready);
                }
            }
            Text(32, 472, 816, 46, session.Message.Length > 0 ? session.Message : playing
                ? $"{session.Voice.Status}   /   Both teams within {ProximityVoice.Range:0} m can hear you."
                : Situation(room), 16, Gold);
            if (Button(477, 532, 185, 46, session.Voice.Muted ? "Unmute all" : "Mute all", Teal))
                session.Voice.Muted = !session.Voice.Muted;
            if (Button(676, 532, 172, 46, "Leave lobby", Red))
                session.Leave();
        }

        string Situation(PlazaRoom room)
        {
            string last = room.State.Stop switch
            {
                MatchRound.Stop.Departure => "The match was cancelled because a player left.   ",
                MatchRound.Stop.LoadTimeout => "The match was cancelled because somebody could not load in time.   ",
                MatchRound.Stop.Cancelled => "The host cancelled the match.   ",
                _ => ""
            };
            return last + (room.Count < 2 ? "Invite at least one other player." :
                !room.CanDraw ? "Leave at least one player on each team." :
                session.Crowd && !room.CanStart ? "Waiting for everybody to be ready." :
                room.IsServer ? "Everyone gets a random role." : "Waiting for the host to start.");
        }

        void Hud(PigeonControls bird, RoundState round)
        {
            float scale = Mathf.Min(Screen.width / 1120f, Screen.height / 680f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            float width = Screen.width / scale;
            Fill(20, 20, 322, 44, Shade);
            Text(35, 20, 300, 44, $"{(bird ? "Pigeon" : "Human")}     /     Tab   Menu", 17, Cream, true);
#if UNITY_EDITOR || DEBUG
            if (!session.Online)
            {
                Fill(width - 405, 20, 385, 44, Shade);
                Text(width - 405, 20, 385, 44, "F6   Animaciones      /      G   Gestos", 16, Gold, true,
                    TextAnchor.MiddleCenter);
                if (Input.GetKey(KeyCode.G))
                {
                    Fill(width - 405, 68, 385, 113, Shade);
                    Text(width - 386, 72, 350, 104, bird
                        ? "Q   Señalar desde el suelo o en vuelo\nEn tierra     F   Picotear     R   Dar cuerda\nZ   Sacudirse     X   Saltar     T   Celebrar"
                        : "Q   Saludar     R   Señalar     T   Celebrar\nZ / X   Esquivar     F   Caer o levantarse\nC   Cambiarse junto al perchero",
                        16, Cream);
                }
            }
#endif
            if (session.Online)
            {
                var voice = session.Voice;
                Fill(width - 405, 20, 385, 44, voice.Talking ? Teal : Shade);
                Text(width - 390, 20, 360, 44, $"{voice.Status}     /     M   {(voice.Muted ? "Unmute" : "Mute all")}",
                    16, voice.Talking ? Cream : Gold, true, TextAnchor.MiddleCenter);
            }
            if (round.Active)
            {
                Fill(width / 2 - 130, 20, 260, 66, Shade);
                Text(width / 2 - 130, 20, 260, 38, Clock(Mathf.Ceil(Remaining(round))), 27, Cream, true, TextAnchor.MiddleCenter);
                Text(width / 2 - 130, 56, 260, 26, $"Neighbours hit   {Mistakes(round)}", 14, Gold, true, TextAnchor.MiddleCenter);
            }
            if (!bird)
            {
                if (session.Online && game.Player && game.Player.TryGetComponent<PlazaAvatar>(out var avatar))
                    ErrandList(avatar, round.Active, width, Screen.height / scale);
                else if (!session.Online && game.Player && game.Player.TryGetComponent<SoloErrands>(out var solo))
                    Prompt(solo.Prompt, 470, width, Screen.height / scale);
                return;
            }
            if (round.Active) Marks(scale);
            var motor = bird.GetComponent<PigeonMotor>();
            bool penalty = motor.RecoveryLeft > 0 && motor.Current == PigeonMotor.Mode.Perch && round.Active &&
                motor.TryGetComponent<PlazaAvatar>(out var seat) && seat.Own.LastContact == MatchRound.Contact.Neighbour;
            string message = penalty ? $"That was a neighbour. Watch from here  {motor.RecoveryLeft:0.0}" :
                motor.RecoveryLeft > 0 ? $"Recovering  {motor.RecoveryLeft:0.0}" :
                motor.Current == PigeonMotor.Mode.Perch ? "Space   Take off" : bird.PerchInReach ? "E   Perch" : null;
            Prompt(message, penalty ? 440 : 230, width, Screen.height / scale);
        }

        // Only this player has the list. Nothing in the plaza shows whose errand it is.
        void ErrandList(PlazaAvatar avatar, bool scored, float width, float height)
        {
            if (!avatar.Alive)
            {
                Prompt("You were caught. Stay until the match ends.", 470, width, height);
                return;
            }
            if (scored)
            {
                var own = avatar.Own;
                int total = Count(own.Assigned), finished = Count(own.Assigned & own.Done);
                Fill(20, 72, 322, 69 + total * 29, Shade);
                Text(35, 76, 300, 28, $"Your errands     {finished} / {total}", 15, Gold, true);
                float row = 104;
                foreach (var (errand, text) in ErrandNames)
                {
                    if ((own.Assigned & errand) == 0) continue;
                    bool ticked = (own.Done & errand) != 0;
                    Text(35, row, 300, 28, (ticked ? "Done   " : "To do   ") + text, 16, ticked ? Gold : Cream);
                    row += 29;
                }
                Text(35, row, 300, 28, finished == total ? "Stay alive until time runs out" : "Any order. Other stops are cover.",
                    15, Gold);
                Prompt(Situation(avatar), 420, width, height);
                return;
            }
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

        static readonly (Errands, string)[] ErrandNames =
        {
            (Errands.Paper, "Buy a newspaper"), (Errands.Post, "Post a letter"), (Errands.Bench, "Feed the pigeons"),
            (Errands.Window, "Look in the shop window"), (Errands.Street, "Leave and come back")
        };

        static int Count(Errands list)
        {
            int count = 0;
            foreach (var (errand, _) in ErrandNames)
                if ((list & errand) != 0) ++count;
            return count;
        }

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
                case PlazaAvatar.Step.Buying:
                    return stop.Stop switch
                    {
                        Errand.Post => "Posting a letter     Move to stop",
                        Errand.Bench => "Feeding the pigeons     Move to stop",
                        Errand.Window => "Looking in the window     Move to stop",
                        _ => "Buying a newspaper"
                    };
                case PlazaAvatar.Step.SteppingAside: return "Stepping aside";
                case PlazaAvatar.Step.Reading: return "Reading     Move to stop";
                case PlazaAvatar.Step.Changing: return "Changing clothes     Move to stop";
                case PlazaAvatar.Step.Stopping: return null;
            }
            switch (stop.Refusal)
            {
                case PlazaAvatar.Refusal.LineFull: return "Line full";
                case PlazaAvatar.Refusal.GoToBack: return "Move to the back of the line";
                case PlazaAvatar.Refusal.GoToCounter: return "Step closer to the front";
                case PlazaAvatar.Refusal.Blocked: return "Somebody or something is in the way";
                case PlazaAvatar.Refusal.NoRoomToRead: return "Find a clear spot to read";
                case PlazaAvatar.Refusal.RackBusy: return "Somebody is using this rack";
                case PlazaAvatar.Refusal.RackUsed: return "You already changed here";
                case PlazaAvatar.Refusal.RackOpen: return "This rack needs its awning";
                case PlazaAvatar.Refusal.RackLate: return "The awning closes too soon";
                case PlazaAvatar.Refusal.NoOutfit: return "Nobody here wears your other outfit";
            }
            switch (avatar.Available)
            {
                case PlazaAvatar.Offer.Line: return "E   Join the newspaper line";
                case PlazaAvatar.Offer.Post: return "E   Join the postbox line";
                case PlazaAvatar.Offer.Bench: return "E   Wait for the bench";
                case PlazaAvatar.Offer.Window: return "E   Join the shop window line";
                case PlazaAvatar.Offer.Rack:
                    var rack = avatar.NearRack;
                    return rack == null ? null : (stop.Racks & rack.Bit) != 0 ? "You already changed here" :
                        rack.Awning.Covered ? "E   Change clothes" : "This rack needs its awning";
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
