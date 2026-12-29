#if DEVELOPMENT_BUILD && !UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;

namespace HumanosVsPalomas
{
    // Optional rendered, offline acceptance run for the built player. Never registered
    // in the release build. It requires the explicit -motion-check command line switch.
    internal static class MotionCheck
    {
        static readonly WaitForEndOfFrame Rendered = new();

        internal static IEnumerator Run(TeamTest game)
        {
            Application.runInBackground = true;
            var folder = Path.Combine(Path.GetDirectoryName(Application.consoleLogPath), "MotionChecks");
            Directory.CreateDirectory(folder);
            bool error = false;
            void Observe(string message, string trace, LogType type)
            {
                if (type is LogType.Exception or LogType.Error or LogType.Assert) error = true;
            }
            void Capture(string name)
            {
                var image = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(folder, name + ".jpg"), image.EncodeToJPG(94));
                Object.Destroy(image);
            }

            Application.logMessageReceived += Observe;
            yield return new WaitForSecondsRealtime(.8f);
            if (game.Session.Online)
            {
                Application.logMessageReceived -= Observe;
                yield break;
            }
            Debug.Log($"Motion check | development={Debug.isDebugBuild} | market={game.Session.Layout.gameObject.scene.name}" +
                $" | crowd={game.Session.Crowd.People.Count} | {Screen.width} x {Screen.height}");
            yield return Rendered;
            Capture("Menu");
            foreach (var team in new[] { TeamTest.Team.Human, TeamTest.Team.Paloma })
            {
                game.Choose(team);
                yield return new WaitForSecondsRealtime(.35f);
                game.ShowMenu(false);
                yield return Rendered;
                Capture("Solo-" + team);
            }
            game.TogglePreview();
            var room = game.Preview;
            room.Pause();
            int verified = 0;
            for (int i = 0; i < MotionRoom.Shots.Length; ++i)
            {
                var shot = MotionRoom.Shots[i];
                room.Select(i, i);
                room.Seek(shot.Poster);
                yield return null;
                yield return Rendered;
                var actor = room.Actor;
                float weight = actor.GetCurrentAnimatorClipInfo(0)
                    .Where(c => c.clip.name == shot.Motion.Name).Sum(c => c.weight);
                if (weight > .99f && !actor.applyRootMotion &&
                    actor.GetCurrentAnimatorStateInfo(0).fullPathHash == Animator.StringToHash(shot.Motion.state))
                    ++verified;
                else Debug.LogError($"Unexpected motion {shot.Motion.id} at {shot.Poster}, weight {weight}");
                Capture(shot.Motion.id);
                if (shot.Motion.Name == "ChangeOutfit")
                {
                    room.Seek(shot.Motion.frames);
                    yield return null;
                    yield return Rendered;
                    Capture("Outfit");
                }
            }
            game.TogglePreview();
            yield return null;
            bool ok = verified == 50 && !error && Debug.isDebugBuild && game.Preview == null &&
                Time.timeScale > 0 && game.Player && game.Player.GetComponent<PigeonMotor>();
            Debug.Log($"Motion check | verified={verified} | restored={game.Preview == null} | passed={ok}");
            Application.logMessageReceived -= Observe;
            Application.Quit(ok ? 0 : 1);
        }
    }
}
#endif
