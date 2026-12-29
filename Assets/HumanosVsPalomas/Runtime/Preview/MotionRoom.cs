#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections.Generic;
using HumanosVsPalomas.MarketMotion;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HumanosVsPalomas
{
    // A temporary view of the existing market, available only outside a session.
    // Hide the original renderers without disabling the characters or losing tickets.
    internal sealed partial class MotionRoom : System.IDisposable
    {
        readonly PlazaCrowd crowd;
        readonly MarketLayout layout;
        readonly PigeonMotor pigeon;
        readonly ThirdPersonCamera orbit;
        readonly Camera lens;
        readonly Light fill;
        readonly Pose oldPose;
        readonly Rect viewport;
        readonly bool orthographic, audioPaused;
        readonly float fov, near, clock;
        readonly List<Renderer> hidden = new();
        static readonly float[] Rates = { .25f, .5f, 1 };
        static readonly int FirstBird = System.Array.FindIndex(Shots, shot => shot.Motion.Avian);
        MotionSample sample;
        MarketOutfit outfit;
        GameObject crumb;
        int index, cast, rate = 2;
        float cursor, yaw, pitch, zoom = 1;
        bool clean, playing = true;
        internal readonly bool WasOpen;
        internal Animator Actor { get; private set; }
        internal Shot Current => Shots[index];
        internal float Frame => Mathf.Min(cursor, Current.Motion.frames);
        internal bool Exit { get; private set; }

        internal MotionRoom(TeamTest game, ThirdPersonCamera orbit, PigeonMotor pigeon)
        {
            this.orbit = orbit;
            this.pigeon = pigeon;
            crowd = game.Session.Crowd;
            layout = game.Session.Layout;
            lens = orbit.GetComponent<Camera>();
            WasOpen = game.MenuOpen;
            oldPose = new Pose(lens.transform.position, lens.transform.rotation);
            viewport = lens.rect;
            orthographic = lens.orthographic;
            near = lens.nearClipPlane;
            fov = lens.fieldOfView;
            clock = Time.timeScale;
            audioPaused = AudioListener.pause;
            game.ShowMenu(true);
            Time.timeScale = 0;
            AudioListener.pause = true;
            orbit.enabled = false;
            lens.orthographic = false;
            lens.nearClipPlane = .025f;
            fill = new GameObject("Review reflector").AddComponent<Light>();
            fill.type = LightType.Point;
            fill.shadows = LightShadows.None;
            fill.color = new Color(1f, .905f, .784f);
            foreach (var walker in crowd.People) Hide(walker.Actor);
            Hide(game.Player);
        }

        void Hide(GameObject person)
        {
            if (!person) return;
            foreach (var r in person.GetComponentsInChildren<Renderer>(true))
            {
                if (r.forceRenderingOff) continue;
                hidden.Add(r);
                r.forceRenderingOff = true;
            }
        }

        void ClearActor()
        {
            if (!Actor) return;
            Actor.gameObject.SetActive(false);
            Object.Destroy(Actor.gameObject);
            Actor = null;
            outfit = null;
            crumb = null;
        }

        internal void Select(int choice, int look = -1)
        {
            index = (choice + Shots.Length) % Shots.Length;
            if (look >= 0) cast = look % crowd.Cast.Count;
            ClearActor();
            var motion = Current.Motion;
            var at = Blocking(motion, 0);
            var prefab = motion.Avian ? pigeon.gameObject : crowd.Cast[cast];
            var model = Object.Instantiate(prefab, at.position, at.rotation);
            if (motion.Avian)
            {
                model.GetComponent<CharacterController>().enabled = false;
                model.GetComponent<PigeonMotor>().enabled = false;
            }
            else outfit = model.GetComponent<MarketOutfit>();
            Actor = model.GetComponent<Animator>();
            sample = new MotionSample(Actor, motion);
            if (motion.id == "P.Peck")
                crumb = SoloGestures.Crumb(model.transform);
            ResetCamera();
            RevealRow();
            Seek(0);
        }

        void ResetCamera()
        {
            yaw = pitch = 0;
            zoom = 1;
        }

        internal void Pause() => playing = false;

        internal void Seek(float frame)
        {
            cursor = Mathf.Clamp(frame, 0, Current.Motion.frames);
            Present();
        }

        // Re-evaluate after Unity's animation pass, including the hand props at zero time scale.
        internal void Present()
        {
            var at = Blocking(Current.Motion, Frame);
            Actor.transform.SetPositionAndRotation(at.position, at.rotation);
            sample.Seek(Frame);
            if (outfit) outfit.Confirm(Current.Motion.Name == "ChangeOutfit" && Frame >= Current.Motion.frames);
            if (crumb) crumb.SetActive(Frame < 45);
            FrameCamera(Actor.transform);
        }

        void Step(int delta)
        {
            playing = false;
            Seek(Mathf.Round(Frame) + delta);
        }

        void NextLook()
        {
            if (Current.Motion.Avian) return;
            float prior = Frame;
            Select(index, cast + 1);
            Seek(prior);
        }

        internal void Tick()
        {
            if (Input.GetKeyDown(KeyCode.LeftArrow)) Select(index - 1);
            if (Input.GetKeyDown(KeyCode.RightArrow)) Select(index + 1);
            if (Input.GetKeyDown(KeyCode.Alpha1)) Select(0);
            if (Input.GetKeyDown(KeyCode.Alpha2)) Select(FirstBird);
            if (Input.GetKeyDown(KeyCode.Tab)) NextLook();
            if (Input.GetKeyDown(KeyCode.Space)) playing = !playing;
            if (Input.GetKeyDown(KeyCode.Comma)) Step(-1);
            if (Input.GetKeyDown(KeyCode.Period)) Step(1);
            if (Input.GetKeyDown(KeyCode.H)) clean = !clean;
            if (Input.GetKeyDown(KeyCode.R)) ResetCamera();
            if (Input.GetKeyDown(KeyCode.L)) fill.enabled = !fill.enabled;
            if (Input.GetMouseButton(1))
            {
                yaw -= Input.GetAxisRaw("Mouse X") * 4;
                pitch = Mathf.Clamp(pitch + Input.GetAxisRaw("Mouse Y") * 4, -35, 75);
            }
            if (clean || Input.mousePosition.x > Sidebar * Scale)
                zoom = Mathf.Clamp(zoom - .09f * Input.mouseScrollDelta.y, .48f, 1.65f);
            if (!playing) return;
            float hold = Current.Motion.cycle ? 0 : Current.Motion.Name == "ChangeOutfit" ? 65 : 23;
            cursor = Mathf.Repeat(cursor + 60 * Time.unscaledDeltaTime * Rates[rate], Current.Motion.frames + hold);
        }

        public void Dispose()
        {
            Time.timeScale = clock;
            AudioListener.pause = audioPaused;
            if (fill)
            {
                fill.enabled = false;
                Object.Destroy(fill.gameObject);
            }
            ClearActor();
            foreach (var r in hidden)
                if (r) r.forceRenderingOff = false;
            if (orbit) orbit.enabled = true;
            if (!lens) return;
            lens.transform.SetPositionAndRotation(oldPose.position, oldPose.rotation);
            lens.rect = viewport;
            lens.orthographic = orthographic;
            lens.nearClipPlane = near;
            lens.fieldOfView = fov;
        }
    }
}
#endif
