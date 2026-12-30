using UnityEngine;

namespace HumanosVsPalomas
{
    /// <summary>
    /// Camera, local controls and the menu for any scene with a MarketLayout.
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
        PlazaMenu menu;
        int humanSpawns, pigeonSpawns;

        internal PlazaSession Session { get; private set; }
        public Team Current { get; private set; }
        public bool MenuOpen { get; private set; } = true;
        public GameObject Player => player;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        internal static void Begin()
        {
            var layout = FindAnyObjectByType<MarketLayout>();
            var prefab = layout ? Resources.Load<TeamTest>("TeamTest") : null;
            if (prefab && !FindAnyObjectByType<TeamTest>())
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
            Session = new GameObject("Plaza session").AddComponent<PlazaSession>();
            Session.Setup(this, layout);
            if (layout && layout.gameObject.scene.name == "ElMercado")
                gameObject.AddComponent<MarketAudio>();
            menu = new PlazaMenu(this, Session);
            ShowMenu(true);
#if DEBUG && !UNITY_EDITOR
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-motion-check") >= 0)
                StartCoroutine(MotionCheck.Run(this));
#endif
        }

#if UNITY_EDITOR || DEBUG
        internal MotionRoom Preview { get; private set; }

        internal void TogglePreview()
        {
            if (Preview != null)
            {
                bool wasOpen = Preview.WasOpen;
                Preview.Dispose();
                Preview = null;
                ShowMenu(wasOpen);
            }
            else if (!Session.Online && Session.Crowd && Session.Crowd.Running)
            {
                Preview = new MotionRoom(this, view, pigeon);
                Preview.Select(Current == Team.Paloma
                    ? System.Array.FindIndex(MotionRoom.Shots, s => s.Motion.id == "P.TakeOff") : 0);
            }
        }

        void LateUpdate() => Preview?.Present();
#endif

        void OnDestroy()
        {
#if UNITY_EDITOR || DEBUG
            Preview?.Dispose();
            Preview = null;
#endif
            if (Session)
                Destroy(Session.gameObject);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void Update()
        {
#if UNITY_EDITOR || DEBUG
            if (Preview != null)
            {
                if (Session.Online || Preview.Exit || Input.GetKeyDown(KeyCode.F6) || Input.GetKeyDown(KeyCode.Escape))
                    TogglePreview();
                else
                    Preview.Tick();
                return;
            }
#endif
            if (MarketAudio.Instance && MarketAudio.Instance.AudioKeys()) return;
#if UNITY_EDITOR || DEBUG
            if (!Session.Online && Input.GetKeyDown(KeyCode.F6))
            {
                TogglePreview();
                return;
            }
#endif
            if (Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.Escape))
                ShowMenu(!MenuOpen);
            if (!Session.Online && !menu.Editing)
            {
                if (Input.GetKeyDown(KeyCode.Alpha1))
                    Choose(Team.Human);
                else if (Input.GetKeyDown(KeyCode.Alpha2))
                    Choose(Team.Paloma);
            }
            if (Session.InRound && Input.GetKeyDown(KeyCode.M))
                Session.Voice.Muted = !Session.Voice.Muted;
            float turn = mouseSensitivity * view.Precision;
            if (!MenuOpen)
                view.Look(Input.GetAxisRaw("Mouse X") * turn, -Input.GetAxisRaw("Mouse Y") * turn);
        }

        /// <summary>Replaces the current character with one on the chosen team, at that team's next start.</summary>
        public void Choose(Team team)
        {
            if (Session.Online)
                return;
            EndLocalPlay();
            Session.Message = "";
            if (team == Team.Human)
            {
                var start = layout.HumanStarts[humanSpawns++ % layout.HumanStarts.Count];
                Attach(Instantiate(human, start.position, start.rotation).gameObject, team);
            }
            else
            {
                var start = layout.PigeonPerches[pigeonSpawns++ % layout.PigeonPerches.Count];
                var motor = Instantiate(pigeon, start.position, start.rotation);
                motor.PerchAt(start);
                Attach(motor.gameObject, team);
            }
        }

        internal void PlayOnline(PlazaAvatar avatar) =>
            Attach(avatar.gameObject, avatar.IsPigeon ? Team.Paloma : Team.Human);

        /// <summary>Points the camera at the body everybody sees. Null holds the last view.</summary>
        internal void Follow(Transform body) => view.Retarget(body);

        void Attach(GameObject character, Team team)
        {
            player = character;
            Current = team;
            if (team == Team.Human)
            {
                if (!Session.Online && GetComponent<MarketAudio>())
                    player.AddComponent<MarketStride>();
                var input = player.AddComponent<HumanControls>();
                if (!Session.Online && Session.Crowd)
                {
                    input.Solo = player.AddComponent<SoloErrands>();
                    input.Solo.Crowd = Session.Crowd;
                }
                input.View = view;
                controls = input;
                view.Follow(player.transform, 1.5f, 3.5f);
            }
            else
            {
                var input = player.AddComponent<PigeonControls>();
                input.View = view;
                input.Perches = layout.PigeonPerches;
                input.ImpactMarker = marker;
                controls = input;
                view.Follow(player.transform, 0.35f, 1.8f);
            }
            ShowMenu(false);
        }

        internal void EndLocalPlay()
        {
#if UNITY_EDITOR || DEBUG
            if (Preview != null) TogglePreview();
#endif
            ShowMenu(true);
            if (player && !player.TryGetComponent<PlazaAvatar>(out _))
            {
                player.SetActive(false);
                Destroy(player);
            }
            player = null;
            Current = Team.None;
            controls = null;
            view.Overview();
        }

        internal void PauseControls()
        {
            if (!MenuOpen)
                ShowMenu(true);
        }

        internal void ShowMenu(bool open)
        {
            // There is nothing to return to until a team is chosen.
            MenuOpen = open || !player;
            if (controls)
                controls.enabled = !MenuOpen;
            if (MenuOpen)
                Session.Voice.StopTalking();
            Cursor.lockState = MenuOpen ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = MenuOpen;
        }

        void OnGUI()
        {
#if UNITY_EDITOR || DEBUG
            if (Preview != null)
            {
                Preview.Draw();
                return;
            }
#endif
            menu?.Draw(controls as PigeonControls);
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
