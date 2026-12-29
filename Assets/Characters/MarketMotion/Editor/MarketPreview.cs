using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace HumanosVsPalomas.MarketMotion
{
    // Preview the production clips through the Animator. The built-in scene view is never borrowed.
    public sealed class MarketPreview : EditorWindow
    {
        static readonly string[] Cast =
        {
            "Alba", "Bruno", "Dani", "Hugo", "Ines", "Iris", "Lena", "Leo", "Nico", "Paco", "Rosa", "Violeta"
        };
        // A window can be restored during script deserialization. Use managed labels only.
        static readonly string[] Labels = Take.All.Select(t => t.label).ToArray();
        static readonly string[] Rates = { "¼×", "½×", "1×" };
        static readonly double[] Speed = { .25, .5, 1 };

        int index = Take.All.ToList().IndexOf(Take.Find("H.ReadPaper"));
        int look, frame, rate = 2;
        bool playing = true, original, showFloor = true;
        double zero;
        float yaw, elevation, zoom;
        PreviewRenderUtility preview;
        ReviewStage stage;
        Take Current => Take.All[index];
        int Last => Current.frames - (Current.cycle ? 1 : 0);

        [MenuItem("Humanos vs Palomas/Market motion/Preview in Animator")]
        static void Open()
        {
            var window = GetWindow<MarketPreview>("El Mercado · Movimiento");
            window.minSize = new Vector2(504, 428);
            window.Show();
        }

        void OnDisable()
        {
            stage?.Dispose();
            stage = null;
            preview?.Cleanup();
            preview = null;
        }

        void ResetView()
        {
            yaw = Current.Name switch
            {
                "WindowShop" or "ChangeOutfit" => -77,
                "BuyPaper" => -85,
                "PostLetter" => -104,
                "Peck" or "Preen" => -74,
                "Down" or "GetUp" or "Fall" => 77,
                "Feed" => 54,
                "Walk" or "Run" => -59,
                _ => -30
            };
            elevation = Current.Name switch
            {
                "BuyPaper" or "PostLetter" => 23,
                "Down" or "Preen" => 28,
                "Feed" => 14,
                _ => 9
            };
            zoom = 1;
        }

        void ChangeTake()
        {
            OnDisable();
            frame = 0;
            ResetView();
            preview = new PreviewRenderUtility();
            var camera = preview.camera;
            camera.orthographic = true;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Current.Avian ? new Color(.73f, .84f, .84f) : new Color(.86f, .82f, .73f);
            camera.nearClipPlane = .015f;
            camera.farClipPlane = 16f;
            preview.ambientColor = new Color(.61f, .62f, .66f);
            preview.lights[0].transform.rotation = Quaternion.Euler(38, -125, 0);
            preview.lights[0].intensity = .96f;
            preview.lights[1].transform.rotation = Quaternion.Euler(23, 45, 0);
            preview.lights[1].intensity = .64f;
            stage = new ReviewStage(Current, original ? null : Current.Avian ? "Paloma" : Cast[look],
                camera.gameObject.scene);
            RestartClock();
        }

        void RestartClock() => zero = EditorApplication.timeSinceStartup - frame / (60 * Speed[rate]);

        void Update()
        {
            if (!playing || stage == null) return;
            double frames = (EditorApplication.timeSinceStartup - zero) * 60 * Speed[rate];
            int next = Mathf.Min(Last, (int)(frames % (Current.frames + (Current.cycle ? 0 : 30))));
            if (next == frame) return;
            frame = next;
            Repaint();
        }

        void CameraPose(Rect area)
        {
            string key = Current.Name;
            bool bench = Current.state.Contains(".Bench.");
            float size = Current.Avian ?
                key switch
                {
                    "Celebrate" => .423f,
                    "TakeOff" or "Land" or "PullUp" or "Fly" or "Hover" or "Hop" => .355f,
                    "Aim" or "Dive" or "Glide" or "MarkAir" or "BankLeft" or "BankRight" => .303f,
                    _ => .235f
                } :
                key switch
                {
                    "Jump" or "Celebrate" or "TakeOff" or "Fly" or "Land" => 1.36f,
                    "Down" => .73f,
                    _ => 1.14f
                };
            float y = Current.Avian ?
                key switch
                {
                    "Celebrate" => .312f,
                    "TakeOff" or "Land" or "Hop" => .244f,
                    _ => Current.state.Contains(".Flight.") ? .268f : .184f
                } : key == "Down" ? .26f : size > 1.2f ? 1.15f : .934f;
            float forward = key switch
            {
                "SitDown" or "StandUp" or "Seated" => -.21f,
                "Feed" or "BuyPaper" or "PostLetter" => .31f,
                "Down" => -.39f,
                "Fall" or "GetUp" => -.48f,
                _ => 0
            };
            var target = new Vector3(0, y, forward);
            var camera = preview.camera;
            float width = key == "Down" || bench ? 1.53f : 1.24f;
            camera.orthographicSize = size * Mathf.Max(1, area.height / area.width * width) / zoom;
            camera.transform.position = target + Quaternion.Euler(-elevation, yaw, 0) * Vector3.forward *
                (Current.Avian ? 2 : 5);
            camera.transform.LookAt(target);
        }

        void Controls(Rect area)
        {
            var ev = Event.current;
            if (!area.Contains(ev.mousePosition)) return;
            if (ev.type == EventType.MouseDrag && ev.button == 0)
            {
                yaw -= .45f * ev.delta.x;
                elevation = Mathf.Clamp(elevation + ev.delta.y * .28f, -23, 82);
            }
            else if (ev.type == EventType.ScrollWheel)
                zoom = Mathf.Clamp(zoom * Mathf.Exp(-ev.delta.y * .053f), .48f, 4f);
            else return;
            ev.Use();
            Repaint();
        }

        void OnGUI()
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUI.BeginChangeCheck();
                index = EditorGUILayout.Popup(index, Labels, GUILayout.MinWidth(174));
                original = GUILayout.Toggle(original, "Legacy", GUILayout.Width(117));
                using (new EditorGUI.DisabledScope(original || Current.Avian))
                    look = EditorGUILayout.Popup(look, Cast, GUILayout.Width(105));
                if (EditorGUI.EndChangeCheck() || preview == null) ChangeTake();
                if (GUILayout.Button("Centrar", GUILayout.Width(70))) ResetView();
            }
            if (stage == null) return;
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(playing ? "Pausa" : "Reproducir", GUILayout.Width(82)))
                {
                    if (!playing && frame == Last) frame = 0;
                    playing = !playing;
                    RestartClock();
                }
                EditorGUI.BeginChangeCheck();
                frame = EditorGUILayout.IntSlider(frame, 0, Last);
                if (EditorGUI.EndChangeCheck()) playing = false;
                EditorGUI.BeginChangeCheck();
                rate = GUILayout.Toolbar(rate, Rates, GUILayout.Width(126));
                if (EditorGUI.EndChangeCheck()) RestartClock();
                showFloor = GUILayout.Toggle(showFloor, "Suelo", GUILayout.Width(64));
            }
            var area = GUILayoutUtility.GetRect(100, 100, GUILayout.ExpandHeight(true), GUILayout.ExpandWidth(true));
            var label = GUILayoutUtility.GetRect(100, 22, GUILayout.ExpandWidth(true));
            Controls(area);
            if (Event.current.type != EventType.Repaint) return;

            stage.ShowFloor = showFloor;
            stage.Sample(frame);
            CameraPose(area);
            preview.BeginPreview(area, GUIStyle.none);
            preview.Render();
            GUI.DrawTexture(area, preview.EndPreview());
            string modelName = stage.actor.model.name;
            bool painted = stage.actor.model.GetComponentInChildren<LODGroup>();
            string cast = painted ? modelName : "Legacy";
            string caption = $"{cast}  ·  {Current.id}  ·  {stage.Weight:P0}  ·  F{frame:000}  ·  {frame / 60f:F2} s";
            if (stage.actor.fitting != null)
                caption += stage.actor.fitting.Changed ? "  ·  Cambio confirmado" :
                    stage.actor.fitting.Available ? "  ·  Prueba" : "  ·  Sin vestuario extra";
            GUI.Label(label, caption, EditorStyles.centeredGreyMiniLabel);
        }
    }
}
