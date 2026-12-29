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
                // The Windows player can be hidden on a build machine. Render its game
                // camera into a matching viewport even if no swapchain image is available.
                var lens = Camera.main;
                var viewport = lens.rect;
                var prior = RenderTexture.active;
                var target = lens.targetTexture;
                var image = new Texture2D(lens.pixelWidth, lens.pixelHeight, TextureFormat.RGB24, false);
                var frame = RenderTexture.GetTemporary(image.width, image.height, 24);
                try
                {
                    lens.targetTexture = frame;
                    lens.rect = new Rect(0, 0, 1, 1);
                    lens.Render();
                    RenderTexture.active = frame;
                    image.ReadPixels(new Rect(0, 0, image.width, image.height), 0, 0, false);
                }
                finally
                {
                    lens.targetTexture = target;
                    lens.rect = viewport;
                    RenderTexture.active = prior;
                    RenderTexture.ReleaseTemporary(frame);
                }
                // The project intentionally omits the screenshot and image codec modules.
                // Write bottom-up 24-bit rows as a Windows bitmap, including the row padding.
                byte[] rgb = image.GetRawTextureData();
                int row = image.width * 3, stride = (row + 3) & ~3;
                for (int i = 0; i < rgb.Length; i += 3)
                    (rgb[i], rgb[i + 2]) = (rgb[i + 2], rgb[i]);
                using var output = new BinaryWriter(File.Create(Path.Combine(folder, name + ".bmp")));
                output.Write((ushort)0x4d42);
                output.Write(54 + stride * image.height);
                output.Write(0);
                output.Write(54);
                output.Write(40);
                output.Write(image.width);
                output.Write(image.height);
                output.Write((ushort)1);
                output.Write((ushort)24);
                output.Write(new byte[24]);
                var padding = new byte[stride - row];
                for (int y = 0; y < image.height; ++y)
                {
                    output.Write(rgb, row * y, row);
                    output.Write(padding);
                }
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
            Capture("Overview");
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
