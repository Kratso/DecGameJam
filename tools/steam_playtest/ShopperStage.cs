// Copy into Runtime only in the detached reference player. See mvp-b-shoppers.md.
using System;
using System.Collections;
using System.IO;
using System.Linq;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

namespace HumanosVsPalomas
{
    sealed class ShopperStage : MonoBehaviour
    {
        [Serializable]
        sealed class Row
        {
            public string type, stream, actor, look, prop;
            public int tick, endTick, round;
            public float[] pos, to;
        }

        static readonly string[] Args = Environment.GetCommandLineArgs();
        const int OutputRate = 24;
        readonly WaitForEndOfFrame end = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install()
        {
            if (Args.Contains("-shoppers"))
                new GameObject("Shopper replay").AddComponent<ShopperStage>();
        }

        static Vector3 Point(float[] v) => new(v[0], v[1], v[2]);

        // The script supplies paths, not input. Keep the two original Animator bindings.
        sealed class Shopper
        {
            readonly Animator animator;
            readonly ErrandProps props;
            readonly Row[] events;
            readonly Vector3 start;
            int next;
            bool carry;

            public Shopper(Animator animator, Row[] rows, string actor)
            {
                this.animator = animator;
                props = new ErrandProps(animator);
                events = rows.Where(r => r.actor == actor).ToArray();
                var first = events.First();
                start = Point(first.pos);
                carry = first.prop == "FoldedPaper";
                animator.transform.SetPositionAndRotation(PedestrianVisual.Ground(start), Quaternion.identity);
                animator.Rebind();
                animator.Play(Walker.GroundPath, 0, actor == "q7" ? .2f : .7f);
            }

            public void Step(float tick, float dt)
            {
                while (next < events.Length && events[next].tick <= tick)
                {
                    switch (events[next++].type)
                    {
                        case "ActionStarted":
                            animator.Play("Base Layer.Market.BuyPaper", 0, 0);
                            break;
                        case "PaperTransferred":
                            carry = true;
                            break;
                        case "ActionCancelled":
                        case "QueueLeft":
                            animator.Play(Walker.GroundPath, 0, 0);
                            break;
                    }
                }
                Vector3 p = start;
                foreach (var e in events)
                    if (e.tick <= tick && e.to?.Length == 3)
                        p = Vector3.Lerp(p, Point(e.to), Mathf.InverseLerp(e.tick, e.endTick, tick));
                var t = animator.transform;
                var delta = p - t.position;
                delta.y = 0;
                PedestrianVisual.Stride(animator, delta / dt, dt);
                if (delta.sqrMagnitude > 0)
                    t.rotation = Quaternion.RotateTowards(t.rotation, Quaternion.LookRotation(delta), 600 * dt);
                t.position = PedestrianVisual.Ground(p);
            }

            public void Pose() => props.Pose(carry);
        }

        IEnumerator Start()
        {
            int arg = Array.IndexOf(Args, "-shoppers");
            var rows = File.ReadAllLines(Args[arg + 1]).Select(JsonUtility.FromJson<Row>).ToArray();
            int rate = int.Parse(Args[arg + 2]);
            bool swap = Args.Contains("-swap");
            if (rows.Any(r => r.stream != "public" || r.round != 1) || (rate != 24 && rate != 120) ||
                !rows.Any(r => r.type == "PaperTransferred" && r.actor == "q7") ||
                !rows.Any(r => r.type == "ActorShown" && r.actor == "m4" && r.look == "AlbaAnimated") ||
                !rows.Any(r => r.type == "ActorShown" && r.actor == "q7" && r.look == "AlbaAnimated"))
                throw new ArgumentException("Use round one public replay and rate 24 or 120.");
            Time.captureDeltaTime = 1f / rate;
            yield return null;
            yield return null;
            var game = FindAnyObjectByType<TeamTest>();
            var session = game.Session;
            var transport = session.gameObject.AddComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", 0);
            session.StartSession(true, transport);
            yield return null;
            var crowd = session.Crowd;
            crowd.Open(1);
            crowd.enabled = false;
            string look = rows.First(r => r.actor == "q7").look;
            int index = Enumerable.Range(0, crowd.Cast.Count).Single(i => crowd.Cast[i].name == look);
            var neighbour = crowd.People.First(w => w.Look == index);
            foreach (var w in crowd.People)
                if (w != neighbour) w.Actor.SetActive(false);
            var player = Instantiate(session.Human);
            player.NetworkObject.SpawnWithOwnership(NetworkManager.ServerClientId, true);
            player.Dress(crowd, index, session.transform);
            game.PauseControls();
            player.GetComponent<HumanMotor>().enabled = false;
            player.enabled = false;
            var a = new Shopper(player.Body.GetComponent<Animator>(), rows, swap ? "m4" : "q7");
            var b = new Shopper(neighbour.Actor.GetComponent<Animator>(), rows, swap ? "q7" : "m4");

            var lens = Camera.main;
            lens.GetComponent<ThirdPersonCamera>().enabled = false;
            lens.orthographic = false;
            lens.nearClipPlane = .05f;
            var centre = crowd.Lines[0].Slot(0);
            var target = RenderTexture.GetTemporary(960, 540, 24, RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.Default, 4);
            var pixels = new Texture2D(target.width, target.height, TextureFormat.RGBA32, false);
            var path = Path.GetDirectoryName(Application.consoleLogPath);
            using (var street = File.Open(Path.Combine(path, "street.rgba"), FileMode.CreateNew, FileAccess.Write))
            using (var roof = File.Open(Path.Combine(path, "roof.rgba"), FileMode.CreateNew, FileAccess.Write))
            {
                for (int i = 0; i < 7 * rate; ++i)
                {
                    a.Step(i * 30f / rate, 1f / rate);
                    b.Step(i * 30f / rate, 1f / rate);
                    yield return end;
                    a.Pose();
                    b.Pose();
                    if (i % (rate / OutputRate) == 0)
                    {
                        Capture(street, new Vector3(-2.2f, 1.55f, -5.2f), 35);
                        Capture(roof, new Vector3(3, 10.9f, -14), 13);
                    }
                    yield return null;
                }
            }
            Destroy(pixels);
            RenderTexture.ReleaseTemporary(target);
            Debug.Log($"SHOPPERS PASS look={index} rate={rate} swap={swap} frames={7 * OutputRate}");
            Application.Quit();

            void Capture(Stream file, Vector3 offset, float fov)
            {
                lens.transform.position = centre + offset;
                lens.transform.LookAt(centre + new Vector3(0, .92f, -.55f));
                lens.fieldOfView = fov;
                var prior = RenderTexture.active;
                lens.targetTexture = target;
                lens.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0, false);
                var bytes = pixels.GetRawTextureData();
                file.Write(bytes, 0, bytes.Length);
                lens.targetTexture = null;
                RenderTexture.active = prior;
            }
        }
    }
}
