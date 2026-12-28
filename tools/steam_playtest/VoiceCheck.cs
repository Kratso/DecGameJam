// Compiled only in the detached loopback player. No microphone or Steam account.
using System.Collections;
using System.Linq;
using Unity.Netcode.Components;
using UnityEngine;

namespace HumanosVsPalomas
{
    internal sealed partial class PlazaCheck
    {
        internal static bool SyntheticLobby { get; private set; }
        int slot;
        ulong Seat(int i) => session.Room[i].ClientId;

        IEnumerator WithoutCodec()
        {
            Require(!Opus.Available(), "the test copy still has Opus");
            var connection = session.gameObject.AddComponent<Unity.Netcode.Transports.UTP.UnityTransport>();
            connection.SetConnectionData("127.0.0.1", 0);
            session.StartSession(true, connection);
            yield return Until(() => session.State == PlazaSession.Phase.Connected && session.Room, "silent host");
            var voice = session.Voice;
            Require(voice.Status == "Voice off, verify game files", "missing codec guidance");
            voice.SendFrame(Tone());
            Require(!voice.Talking && !FindAnyObjectByType<VoiceSpeaker>(), "voice opened without codec");
            session.Leave();
            yield return Until(Offline, "silent teardown");
            game.Choose(TeamTest.Team.Human);
            Require(game.Player && !game.Player.GetComponent<PlazaAvatar>(), "silent solo");
            Debug.Log("SPEECH codec off lobby solo");
        }

        IEnumerator SpeechDraw(int birds)
        {
            if (Host)
            {
                session.Room.SetPigeons(birds);
                session.Room.Draw();
            }
            yield return Spawned(birds);
            Require(!session.Voice.Talking && !FindAnyObjectByType<VoiceSpeaker>(), "draw started with speech");
            yield return Barrier("speech-draw-" + draws);
            // Hold the motors still. Voice and NGO use unscaled time.
            if (Host) Time.timeScale = 0;
        }

        // Put actual avatar ears at known offsets, regardless of which role was dealt.
        IEnumerator PlaceEars(string stage, int origin, Vector3 first, Vector3 second)
        {
            Vector3 Ear(int i) => new Vector3(0, 5, 0) +
                (i == origin ? Vector3.zero : i == (origin + 1) % 3 ? first : second);
            if (Host)
            {
                for (int i = 0; i < 3; ++i)
                {
                    var a = session.Avatars[Seat(i)];
                    var body = a.GetComponent<CharacterController>();
                    bool active = body.enabled;
                    body.enabled = false;
                    var t = a.transform;
                    t.position += Ear(i) - a.Ear;
                    body.enabled = active;
                    a.GetComponent<NetworkTransform>().Teleport(t.position, t.rotation, Vector3.one);
                }
            }
            yield return Until(() => Vector3.Distance(Mine.Ear, Ear(slot)) < .03f, stage + " ear");
            yield return Barrier(stage + "-position");
        }

        IEnumerator Burst(string stage, int sender)
        {
            var voice = session.Voice;
            var tone = Tone();
            ulong owner = Seat(sender);
            yield return new WaitForSecondsRealtime(.65f);
            Require(!FindAnyObjectByType<VoiceSpeaker>(), stage + " stale speaker");
            yield return Barrier(stage + "-ready");
            int count = 0, low = 1000, high = 0;
            float next = Now, end = Now + 1.15f;
            while (Now < end)
            {
                if (slot == sender && Now >= next)
                {
                    voice.SendFrame(tone);
                    next += .02f;
                }
                Require(!voice.Hearing(Me), stage + " echo");
                if (voice.Hearing(owner))
                {
                    var source = FindAnyObjectByType<VoiceSpeaker>();
                    Require(source && !source.transform.parent, "speaker attached to a body");
                    int level = Mathf.RoundToInt(source.GetComponent<AudioSource>().volume * 1000);
                    low = Mathf.Min(low, level);
                    high = Mathf.Max(high, level);
                    ++count;
                }
                yield return null;
            }
            voice.StopTalking();
            Debug.Log($"SPEECH {stage} {slot} {count} {(count == 0 ? 0 : low)} {high}");
            yield return Barrier(stage + "-end");
        }

        void CheckMutes()
        {
            var voice = session.Voice;
            Require(voice.IsMuted(Seat(slot == 2 ? 0 : 2)), "lost account mute");
            Require(!voice.IsMuted(Seat(slot == 1 ? 0 : 1)), "muted wrong seat");
        }

        IEnumerator SpeechCheck()
        {
            Require(clients == 3 && SyntheticLobby, "three simulated accounts");
            slot = Enumerable.Range(0, 3).Single(i => Seat(i) == Me);
            ulong leaving = Seat(2);
            ulong account = session.Room[2].SteamId;
            Require(account != 0 && Host == (slot == 0), "fixture roster");
            var voice = session.Voice;
            var near = 2 * Vector3.right;

            yield return SpeechDraw(1);
            yield return PlaceEars("start", 0, near, -near);
            yield return InvalidVoice(Tone());
            yield return PlaceEars("range", 0, near, 19 * Vector3.right);
            yield return Burst("range", 0);
            // Incoming mute leaves outgoing frames alone.
            if (slot == 1) Require(voice.Hearing(Seat(0)), "nothing to mute globally");
            voice.Muted = slot == 1;
            Require(!voice.Hearing(Seat(0)), "incoming mute waited for another update");
            yield return PlaceEars("height", 1, 10 * Vector3.right, 10 * Vector3.up);
            yield return Burst("height", 1);
            yield return PlaceEars("close", 0, near, -near);
            yield return Burst("all", 0);
            voice.Muted = false;
            yield return Burst("listen", 2);
            if (slot == 1)
            {
                // A locally departing listener must silence an already playing
                // source even before a fresh host position reaches this guest.
                Require(voice.Hearing(Seat(2)), "missing listener source");
                var before = Mine.transform.position;
                Mine.transform.position += Vector3.up * 20;
                voice.Tick(false);
                Require(!voice.Hearing(Seat(2)), "listener skipped distance check");
                Mine.transform.position = before;
            }
            yield return PlaceEars("together", 2, near, -near);
            yield return Burst("before", 2);
            if (slot != 2) Require(voice.Hearing(Seat(2)), "nothing to mute");
            voice.Toggle(Seat(slot == 2 ? 0 : 2));
            Require(!voice.Hearing(Seat(2)), "mute waited for another update");
            CheckMutes();
            yield return Burst("muted", 2);

            if (Host)
            {
                Time.timeScale = 1;
                session.Room.ReturnToLobby();
            }
            yield return Until(() => !session.InRound && NoPlayers(), "redraw cleanup");
            yield return Barrier("speech-lobby");
            yield return SpeechDraw(2);
            CheckMutes();
            yield return PlaceEars("redraw", 0, near, -near);
            yield return Burst("redraw", 0);
            if (Host) Time.timeScale = 1;
            if (slot == 2)
            {
                session.Leave();
                yield return Until(Offline, "end listener session");
            }
            else
                yield return Until(() => session.Room && session.Room.Count == 2 &&
                    !session.InRound && NoPlayers(), "listener left");
            yield return Barrier("speech-left");
            if (slot == 2) session.StartSession(false, transport);
            yield return Connected("speech-return");
            Require(Seat(2) != leaving && Seat(slot) == Me && session.Room[2].SteamId == account,
                "expected same account on a fresh connection");
            CheckMutes();
            yield return SpeechDraw(1);
            yield return PlaceEars("returned", 0, near, -near);
            yield return Burst("incoming", 0);
            yield return Burst("outgoing", 2);
            voice.Toggle(Seat(slot == 2 ? 0 : 2));
            yield return Burst("reply", 0);
            yield return PlaceEars("again", 2, near, -near);
            yield return Burst("open", 2);
            if (Host) Time.timeScale = 1;
            yield return CloseSession("speech-offline");
            Debug.Log("SPEECH stopped");
        }
    }
}
