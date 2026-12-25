using UnityEngine;

namespace HumanosVsPalomas
{
    /// <summary>
    /// Test menu for trying both teams. It starts by itself in any scene with a MarketLayout, so no map
    /// has to be edited. Delete Resources/TeamTest.prefab to turn it off.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TeamTest : MonoBehaviour
    {
        public enum Team { None, Human, Paloma }

        // Every map shares this floor size. The walls keep characters from walking or flying off it.
        const float HalfWidth = 50, HalfDepth = 35, WallHeight = 40;
        const int IgnoreRaycast = 2;

        [SerializeField] HumanMotor human;
        [SerializeField] PigeonMotor pigeon;
        [SerializeField] Material markerMaterial;
        [SerializeField, Min(0)] float mouseSensitivity = 2.5f;

        MarketLayout layout;
        ThirdPersonCamera view;
        Transform marker;
        GameObject player;
        MonoBehaviour controls;
        int humanSpawns, pigeonSpawns;

        public Team Current { get; private set; }
        public bool MenuOpen { get; private set; } = true;
        public GameObject Player => player;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            var layout = FindAnyObjectByType<MarketLayout>();
            var prefab = layout ? Resources.Load<TeamTest>("TeamTest") : null;
            if (prefab)
                Instantiate(prefab).layout = layout;
        }

        void Start()
        {
            view = Camera.main.gameObject.AddComponent<ThirdPersonCamera>();
            marker = BuildMarker();
            BuildWall("East", new Vector3(HalfWidth + 0.5f, 0, 0), new Vector3(1, WallHeight, HalfDepth * 2));
            BuildWall("West", new Vector3(-HalfWidth - 0.5f, 0, 0), new Vector3(1, WallHeight, HalfDepth * 2));
            BuildWall("North", new Vector3(0, 0, HalfDepth + 0.5f), new Vector3(HalfWidth * 2, WallHeight, 1));
            BuildWall("South", new Vector3(0, 0, -HalfDepth - 0.5f), new Vector3(HalfWidth * 2, WallHeight, 1));
        }

        void OnDestroy() => ShowMenu(true);

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.Escape))
                ShowMenu(!MenuOpen);
            if (Input.GetKeyDown(KeyCode.Alpha1))
                Choose(Team.Human);
            else if (Input.GetKeyDown(KeyCode.Alpha2))
                Choose(Team.Paloma);
            if (!MenuOpen)
                view.Look(Input.GetAxisRaw("Mouse X") * mouseSensitivity,
                    -Input.GetAxisRaw("Mouse Y") * mouseSensitivity);
        }

        /// <summary>Replaces the current character with one on the chosen team, at that team's next start.</summary>
        public void Choose(Team team)
        {
            if (player)
            {
                player.SetActive(false);
                Destroy(player);
            }

            Current = team;
            if (team == Team.Human)
            {
                var start = layout.HumanStarts[humanSpawns++ % layout.HumanStarts.Count];
                var motor = Instantiate(human, start.position, start.rotation);
                player = motor.gameObject;
                var input = player.AddComponent<HumanControls>();
                input.View = view;
                controls = input;
                view.Follow(player.transform, 1.5f, 3.5f);
            }
            else
            {
                var start = layout.PigeonPerches[pigeonSpawns++ % layout.PigeonPerches.Count];
                var motor = Instantiate(pigeon, start.position, start.rotation);
                motor.PerchAt(start);
                player = motor.gameObject;
                var input = player.AddComponent<PigeonControls>();
                input.View = view;
                input.Perches = layout.PigeonPerches;
                input.ImpactMarker = marker;
                controls = input;
                view.Follow(player.transform, 0.35f, 1.8f);
            }
            ShowMenu(false);
        }

        void ShowMenu(bool open)
        {
            // There is nothing to return to until a team is chosen.
            MenuOpen = open || !player;
            if (controls)
                controls.enabled = !MenuOpen;
            Cursor.lockState = MenuOpen ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = MenuOpen;
        }

        void OnGUI()
        {
            // Lay out for a 720p screen and scale to the real one.
            float scale = Screen.height / 720f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            float width = Screen.width / scale;
            if (MenuOpen)
                DrawMenu(width);
            else
                DrawHud(width);
        }

        void DrawMenu(float width)
        {
            var title = new GUIStyle(GUI.skin.label)
                { fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            var button = new GUIStyle(GUI.skin.button) { fontSize = 20, fontStyle = FontStyle.Bold };
            var help = new GUIStyle(GUI.skin.label) { fontSize = 15 };

            var panel = new Rect(width / 2 - 320, 170, 640, 380);
            DrawPanel(panel);
            GUI.Label(new Rect(panel.x, panel.y + 18, panel.width, 36), "Choose your team", title);
            DrawTeam(new Rect(panel.x + 24, panel.y + 72, 284, 220), "1 · Human", Team.Human, HumanControls.Help);
            DrawTeam(new Rect(panel.x + 332, panel.y + 72, 284, 220), "2 · Paloma", Team.Paloma, PigeonControls.Help);
            if (player && GUI.Button(new Rect(panel.x + 220, panel.y + 322, 200, 40), "Tab · Back", button))
                ShowMenu(false);

            void DrawTeam(Rect area, string label, Team team, string keys)
            {
                if (GUI.Button(new Rect(area.x, area.y, area.width, 60), label, button))
                    Choose(team);
                GUI.Label(new Rect(area.x + 6, area.y + 72, area.width - 6, area.height - 60), keys, help);
            }
        }

        void DrawHud(float width)
        {
            var text = new GUIStyle(GUI.skin.label) { fontSize = 15 };
            var prompt = new GUIStyle(text) { fontSize = 20, alignment = TextAnchor.MiddleCenter };
            DrawPanel(new Rect(12, 12, 300, 32));
            GUI.Label(new Rect(22, 16, 290, 26), $"{Current}   Tab  change team", text);

            if (!(controls is PigeonControls input))
                return;
            var motor = input.GetComponent<PigeonMotor>();
            string message = motor.RecoveryLeft > 0 ? $"Recovering  {motor.RecoveryLeft:0.0}"
                : motor.Current == PigeonMotor.Mode.Perch ? "Space  take off"
                : input.PerchInReach ? "E  perch" : null;
            if (message == null)
                return;
            DrawPanel(new Rect(width / 2 - 110, 640, 220, 40));
            GUI.Label(new Rect(width / 2 - 110, 640, 220, 40), message, prompt);
        }

        static void DrawPanel(Rect area)
        {
            var color = GUI.color;
            GUI.color = new Color(0.08f, 0.1f, 0.12f, 0.8f);
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = color;
        }

        void BuildWall(string side, Vector3 position, Vector3 size)
        {
            // Raycasts skip this layer, so the walls never catch the camera or a dive.
            var wall = new GameObject(side + " limit") { layer = IgnoreRaycast };
            wall.transform.SetParent(transform);
            wall.transform.position = position;
            wall.AddComponent<BoxCollider>().size = size;
        }

        Transform BuildMarker()
        {
            const int Points = 32;
            const float Radius = 0.6f;
            var ring = new GameObject("Impact marker").AddComponent<LineRenderer>();
            ring.transform.SetParent(transform);
            ring.transform.rotation = Quaternion.Euler(90, 0, 0);
            ring.sharedMaterial = markerMaterial;
            ring.alignment = LineAlignment.TransformZ;
            ring.useWorldSpace = false;
            ring.loop = true;
            ring.widthMultiplier = 0.12f;
            ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ring.positionCount = Points;
            for (int i = 0; i < Points; ++i)
            {
                float angle = i * Mathf.PI * 2 / Points;
                ring.SetPosition(i, new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0) * Radius);
            }
            ring.gameObject.SetActive(false);
            return ring.transform;
        }
    }
}
