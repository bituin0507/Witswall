using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Screen = UnityEngine.Device.Screen;   // simulated in the Device Simulator

namespace ArcLance
{
    public enum GState { Name, Title, Play, Over }
    public enum FireState { Idle, Wind, Cool }

    public struct RayHit { public float x, y; public Enemy e; }

    /// <summary>
    /// Rampart Rumble game controller. Owns the scene hierarchy (cameras, floor, castle, player, HUD layers) and
    /// runs the simulation in the same 1280x720 canvas-pixel space as the original HTML.
    /// The static part of the hierarchy can be baked into the scene (see the Game inspector / Rampart Rumble menu);
    /// Build() re-uses whatever already exists and only creates what is missing.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed partial class Game : MonoBehaviour
    {
        // ---- tweakable in the Inspector ----
        [Header("Shield (protects the castle; enemies bounce off it)")]
        public float shieldRadius = 72f;
        [Tooltip("How long the shield stays up each time it is raised (seconds).")]
        public float shieldDuration = 5f;
        [Tooltip("The shield is raised after this many shots (button presses) while it is ready.")]
        [Min(1)] public int shotsToShield = 7;
        public float shieldMax = 100f;
        [Tooltip("Shield points regained per second after 1.5 s without being hit.")]
        public float shieldRegen = 6f;
        [Tooltip("Seconds the shield stays down after it breaks.")]
        public float shieldDownTime = 10f;

        [Header("Lives")]
        [Min(1)] public int startLives = 3;
        [Min(1)] public int maxLives = 5;

        [Header("Enemies")]
        public float enemySpeedScale = 1f;

        [Header("Screen Shake")]
        [Range(0f, 1f), Tooltip("Scales the maximum arena movement from impacts.")]
        public float screenShakeIntensity = 1f;

        [Header("Ammo (number keys). Every weapon except the basic Lance has a cooldown of at least 3 seconds.")]
        public WeaponDef[] weapons;
        [SerializeField, HideInInspector] int settingsVersion;

        // ---- runtime state (never serialised into the scene) ----
        [System.NonSerialized] public GState State = GState.Name;
        [System.NonSerialized] public string PilotName = "";
        [System.NonSerialized] public FireState St = FireState.Idle;
        [System.NonSerialized] public float StT, Now, Flash, FlashHue = 190f, Hitstop, Ts = 1f;
        [System.NonSerialized] public int Score, Best, Combo, Wave, Weapon;
        const string BestScorePreference = "ArcLance.BestScore";
        [System.NonSerialized] public float ShieldHp;
        [System.NonSerialized] public bool ShieldUp = true;
        public readonly List<Enemy> Enemies = new List<Enemy>();
        public readonly List<Bolt> Bolts = new List<Bolt>();
        public readonly Fx FX = new Fx();
        [HideInInspector] public PlayerShip Player;

        string leaderLabel = ""; float leaderHue = 355f; int shieldShots; MedKit kit; Transform pickupsRoot; bool waveRewarded; int layoutWave; float layoutFade = 1f, themeHue = 217f; string layoutName = "";
        Transform obstaclesRoot; SpriteRenderer floorTintSr;
        readonly List<SpriteRenderer> obstacleSrs = new List<SpriteRenderer>();
        readonly List<Sprite> obstacleSprites = new List<Sprite>();
        readonly List<Vector2> obstacleLamps = new List<Vector2>();
        readonly List<SpriteRenderer> boundaryBodies = new List<SpriteRenderer>();
        float shieldLife, comboT, waveDelay = 0.6f, banner, overT, lastWallSfx, shieldT, lastShieldHit, shieldFlash, denyT;
        // ---- ability selection feedback ----
        const float SelectFlashDuration = 0.6f, WeaponNoticeDuration = 0.9f;
        float weaponSelectedAt = float.NegativeInfinity, deniedUntil, weaponNoticeAt, weaponNoticeHue;
        int deniedSlot = -1;
        string weaponNotice;
        float aegisCastAt = float.NegativeInfinity;
        float[] cd = new float[0], cdTotal = new float[0];
        int[] charges = new int[0];
        float nameDeny;
        Vector2 mouse = new Vector2(AL.W * 0.5f, AL.H * 0.5f);
        bool mouseDown, pressedShakeControl, suppressFireUntilRelease;
        float dim;
        string overReason = "HULL BREACH";
        bool breached;

        Transform world, screen, enemiesRoot, boltsRoot;
        Immediate fxImm, topImm, hudImm, crossImm, fortImm, shieldImm;
        SpriteRenderer flashSr, dimSr;
        Camera cam, backCam;
        AudioSource audioSrc;
        float gs = 1f, gx0, gy0;
        Rect lastRect;
        readonly List<GameObject> created = new List<GameObject>();

        public const string ShaderName = "ArcLance/Sprite";

        // =====================================================================================
        //  lifecycle
        // =====================================================================================

        void Reset() { weapons = WeaponDef.Defaults(); }

        void OnValidate()
        {
            EnsureWeapons();
            for (int i = 0; i < weapons.Length; i++)
            {
                if (weapons[i].kind != WeaponKind.Lance) weapons[i].cooldown = Mathf.Max(3f, weapons[i].cooldown);
                weapons[i].wallHits = Mathf.Max(1, weapons[i].wallHits);
                if (weapons[i].kind != WeaponKind.Lance) weapons[i].charges = Mathf.Max(1, weapons[i].charges);
            }
            shieldRadius = Mathf.Max(60f, shieldRadius);
            shieldMax = Mathf.Max(1f, shieldMax);
            shotsToShield = Mathf.Max(1, shotsToShield);
            maxLives = Mathf.Max(1, maxLives);
            startLives = Mathf.Clamp(startLives, 1, maxLives);
            shieldDuration = Mathf.Max(0.5f, shieldDuration);
        }

        void EnsureWeapons()
        {
            if (settingsVersion < 2) { shieldRadius = 72f; }
            if (settingsVersion < 3 && weapons != null)
            {
                WeaponDef[] dd = WeaponDef.Defaults();      // damage field arrived with the leaders
                if (dd.Length == weapons.Length) for (int i = 0; i < dd.Length; i++) weapons[i].damage = dd[i].damage;
            }
            if (settingsVersion < 4) { shieldDuration = 5f; shieldDownTime = 10f; }   // 5 s up, 10 s cooldown
            if (settingsVersion < 4) settingsVersion = 4;
            if (weapons == null || weapons.Length == 0) weapons = WeaponDef.Defaults();
            // older saved scenes bound the specials to 2-6: move them to the U I J K L keys
            WeaponDef[] defs = WeaponDef.Defaults();
            if (defs.Length == weapons.Length)
                for (int i = 1; i < weapons.Length; i++)
                    if (weapons[i].key == (KeyCode)((int)KeyCode.Alpha1 + i)) weapons[i].key = defs[i].key;
            if (cd.Length != weapons.Length)
            {
                cd = new float[weapons.Length]; cdTotal = new float[weapons.Length];
                charges = new int[weapons.Length];
                for (int i = 0; i < weapons.Length; i++) charges[i] = MaxCharges(i);
            }
        }

        Texture2D startupArtwork;
        float startupProgress;
        const float StartupFillDuration = 2.1f;

        void Awake()
        {
            if (!Application.isBatchMode)
                startupArtwork = Resources.Load<Texture2D>("WitswallLoading");
            if (startupArtwork == null)
            {
                Build(false);
                InitializeRun();
            }
        }

        void InitializeRun()
        {
            ResetRun();
            Best = Mathf.Max(0, PlayerPrefs.GetInt(BestScorePreference, 0));
            PilotName = PlayerPrefs.GetString("ArcLance.Pilot", "");
            shakeLevel = Mathf.Clamp(PlayerPrefs.GetInt(ShakePreference, 2), 0, 2);
            State = GState.Name;
        }

        IEnumerator Start()
        {
            if (startupArtwork != null)
            {
                // Give IMGUI a frame to draw the artwork before building the arena.
                yield return null;
                Build(false);
                InitializeRun();

                float elapsed = 0f;
                while (elapsed < StartupFillDuration)
                {
                    yield return null;
                    // Keep slow frames from skipping a visible portion of the fill.
                    elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
                    startupProgress = Mathf.Clamp01(elapsed / StartupFillDuration);
                }

                yield return new WaitForSecondsRealtime(0.3f);
                startupArtwork = null;
                ReleaseStartupBar();
            }

            UpdateCursor(Application.isFocused);
        }

        void OnDestroy()
        {
            if (paused) AudioListener.pause = audioWasPaused;
            ReleaseObstacleSprites();
            if (!Application.isPlaying) return;
            ReleaseStartupBar();
            if (!UseTouchControls)
            {
                Cursor.visible = true;
                Cursor.lockState = CursorLockMode.None;
            }
        }

        void ReleaseObstacleSprites()
        {
            foreach (Sprite sprite in obstacleSprites)
            {
                if (sprite == null) continue;
                Texture2D texture = sprite.texture;
                Kill(sprite);
                Kill(texture);
            }
            obstacleSprites.Clear();
        }

        void OnApplicationFocus(bool focus)
        {
            UpdateCursor(focus);
        }

        void UpdateCursor(bool focus)
        {
            if (!Application.isPlaying || UseTouchControls) return;
            bool releasePointer = !focus || paused || DeploymentOpen;
            bool showPointer = releasePointer || (State == GState.Play && PauseControl.Contains(mouse));
            CursorLockMode mode = releasePointer ? CursorLockMode.None : CursorLockMode.Confined;
            if (Cursor.lockState != mode) Cursor.lockState = mode;
            if (Cursor.visible != showPointer) Cursor.visible = showPointer;
        }

        void Update()
        {
            if (startupArtwork != null) return;
            float rdt = Mathf.Min(0.05f, Time.unscaledDeltaTime);
            FitViewport();
            FollowTouchLayout();
            if (UseTouchControls) ReadMobileInput();
            else if (State == GState.Play && (paused || !DeploymentOpen) && Input.GetKeyDown(KeyCode.Escape))
            {
                SetPaused(!paused);
                return;
            }
            if (paused) return;
            if (!UseTouchControls) ReadInput();
            Step(rdt);
            SaveBestScore();
            UpdateCursor(Application.isFocused);
        }

        void SaveBestScore()
        {
            if (Score <= Best) return;
            Best = Score;
            PlayerPrefs.SetInt(BestScorePreference, Best);
            PlayerPrefs.Save();
        }

        // =====================================================================================
        //  hierarchy (get-or-create, so a baked scene is simply adopted)
        // =====================================================================================

        static void Kill(Object item)
        {
            if (Application.isPlaying) Destroy(item); else DestroyImmediate(item);
        }

        Transform Child(Transform parent, string childName)
        {
            Transform t = parent.Find(childName);
            if (t != null) return t;
            var go = new GameObject(childName);
            go.transform.SetParent(parent, false);
            created.Add(go);
            return go.transform;
        }

        static SpriteRenderer Sr(Transform t, int order)
        {
            var sr = t.GetComponent<SpriteRenderer>();
            if (sr == null) sr = t.gameObject.AddComponent<SpriteRenderer>();
            sr.sortingOrder = order;
            return sr;
        }

        static void UseMaterial(SpriteRenderer sr, bool add)
        {
            Material m = sr.sharedMaterial;
            if (m == null || m.shader == null || m.shader.name != ShaderName) sr.sharedMaterial = add ? Gfx.Add : Gfx.Alpha;
        }

        /// <summary>Removes everything this component built (used before a fresh bake).</summary>
        public void ClearBuilt()
        {
            for (int i = transform.childCount - 1; i >= 0; i--) Kill(transform.GetChild(i).gameObject);
            created.Clear();
        }

        /// <summary>
        /// Creates any missing part of the scene hierarchy under this object.
        /// preview = edit-mode (no cameras/audio); dontSave = flag newly made objects so they are not saved with the scene.
        /// </summary>
        public void Build(bool preview, bool dontSave = true)
        {
            Gfx.Init();
            EnsureWeapons();
            Enemies.Clear(); Bolts.Clear(); FX.Clear();
            created.Clear();

            if (!preview)
            {
                audioSrc = GetComponent<AudioSource>();
                if (audioSrc == null) audioSrc = gameObject.AddComponent<AudioSource>();
                audioSrc.playOnAwake = false;
                Sfx.Init(audioSrc);
                SetupCameras();
            }

            world = Child(transform, "World");
            screen = Child(transform, "Screen");

            // ---- floor ----
            var floorSr = Sr(Child(world, "Floor"), 0);
            Sprite background = Gfx.Art?.Background;
            floorSr.sprite = background != null ? background : Gfx.RampartFloor;
            Vector2 floorSize = floorSr.sprite.bounds.size;
            floorSr.transform.localScale = new Vector3(AL.W * AL.U / floorSize.x, AL.H * AL.U / floorSize.y, 1f);
            UseMaterial(floorSr, false);

            // additive colour wash over the floor; its hue follows the wave theme
            Transform tintT = Child(world, "Floor Tint");
            tintT.localPosition = new Vector3(0f, 0f, -0.01f);
            tintT.localScale = new Vector3(AL.W * AL.U, AL.H * AL.U, 1f);
            floorTintSr = Sr(tintT, 0);
            floorTintSr.sprite = Gfx.Square;
            UseMaterial(floorTintSr, true);

            var gridSr = Sr(Child(world, "Defense Grid"), 1);
            gridSr.sprite = Gfx.DefenseGrid;
            gridSr.enabled = background == null;
            gridSr.transform.localPosition = new Vector3(0f, 0f, -0.005f);
            UseMaterial(gridSr, true);

            // ---- walls & obstacles (shadow + body each, painted in order like the original) ----
            var walls = Child(world, "Walls");
            var keep = new HashSet<string>();
            boundaryBodies.Clear();
            for (int i = 0; i < AL.StaticCount; i++)
            {
                Box b = AL.StaticBoxes[i];
                bool fort = i >= AL.FortressFirst && i < AL.FortressFirst + AL.FortressCount;
                string label = i < AL.FortressFirst ? "Boundary " + (i + 1)
                             : fort ? "Castle Wall " + (i - AL.FortressFirst + 1)
                             : "Wall " + (i + 1);
                keep.Add(label);

                Transform wall = Child(walls, label);
                wall.localPosition = AL.P(b.x + b.w * 0.5f, b.y + b.h * 0.5f);
                var col = wall.GetComponent<BoxCollider2D>();
                if (col == null) col = wall.gameObject.AddComponent<BoxCollider2D>();
                col.size = new Vector2(b.w * AL.U, b.h * AL.U);

                var shSr = Sr(Child(wall, "Shadow"), 1 + i * 2);
                Vector2 ss = Gfx.ShadowSizePx(b);
                if (shSr.sprite == null || Mathf.Abs(shSr.sprite.rect.width - ss.x) > 0.5f || Mathf.Abs(shSr.sprite.rect.height - ss.y) > 0.5f)
                    shSr.sprite = Gfx.MakeShadow(b);
                UseMaterial(shSr, false);

                var bodySr = Sr(Child(wall, "Body"), 2 + i * 2);
                if (fort) bodySr.sprite = Gfx.MakeFortification(b);
                UseMaterial(bodySr, false);
                bodySr.enabled = fort && Gfx.Stonework == null;   // the reference art replaces these
                shSr.enabled = fort;
                if (i < AL.FortressFirst) boundaryBodies.Add(bodySr);
            }
            for (int i = walls.childCount - 1; i >= 0; i--)
                if (!keep.Contains(walls.GetChild(i).name)) Kill(walls.GetChild(i).gameObject);

            // this wave's obstacles are rebuilt every wave and are never saved with the scene
            obstaclesRoot = Child(world, "Obstacles");
            pickupsRoot = Child(world, "Pickups");

            // ---- dynamic layers (drawn every frame by Immediate pools) ----
            fortImm = new Immediate(Child(world, "Castle Core"), 60);
            enemiesRoot = Child(world, "Enemies");
            Transform playerT = Child(world, "Player");
            Player = playerT.GetComponent<PlayerShip>();
            if (Player == null) Player = playerT.gameObject.AddComponent<PlayerShip>();
            Player.Init();
            shieldImm = new Immediate(Child(world, "Shield"), 115);
            boltsRoot = Child(world, "Bolts");
            fxImm = new Immediate(Child(world, "FX"), 120);
            topImm = new Immediate(Child(world, "Aim & Charge FX"), 140);
            soldierImm = new Immediate(Child(world, "Gate Soldiers"), 115);
            deploymentIcon = Resources.Load<Sprite>("Deploy");
            LoadGateButtonArt();

            // ---- screen layers (not affected by screen shake) ----
            Transform flashT = Child(screen, "Flash");
            flashSr = Sr(flashT, 200);
            flashSr.sprite = Gfx.Square;
            UseMaterial(flashSr, true);
            flashT.localScale = new Vector3(AL.W * AL.U, AL.H * AL.U, 1f);
            flashSr.enabled = false;

            var vigSr = Sr(Child(screen, "Vignette"), 210);
            if (vigSr.sprite == null) vigSr.sprite = Gfx.MakeVignette();
            UseMaterial(vigSr, false);

            Transform hud = Child(screen, "HUD");
            hudImm = new Immediate(hud, 220);
            scoreImm = MakeHudLayer(hud, "Score", ScoreHud);
            waveImm = MakeHudLayer(hud, "Wave", WaveHud);
            statusImm = MakeHudLayer(hud, "Status", StatusHud);
            ammoImm = MakeHudLayer(hud, "Ammo", AmmoHud);
            ammoLayer = hud.Find("Ammo");
            touchLayout = UseTouchControls;

            Transform dimT = Child(screen, "Dim");
            dimSr = Sr(dimT, 230);
            dimSr.sprite = Gfx.Square;
            UseMaterial(dimSr, false);
            dimT.localScale = new Vector3(AL.W * AL.U, AL.H * AL.U, 1f);
            dimSr.color = new Color(4f / 255f, 6f / 255f, 12f / 255f, 0f);
            dimSr.enabled = false;

            crossImm = new Immediate(Child(screen, "Crosshair"), 240);

            layoutWave = 0;
            ApplyLayout(1, false);

            if (preview)
            {
                if (dontSave) foreach (GameObject go in created) if (go != null) go.hideFlags = HideFlags.DontSave;
                Render();
            }
        }

        void SetupCameras()
        {
            Color bg = AL.C(5, 7, 13);

            cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera");
                go.tag = "MainCamera";
                cam = go.AddComponent<Camera>();
            }
            if (Object.FindFirstObjectByType<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();
            cam.orthographic = true;
            cam.orthographicSize = 9f;
            cam.transform.position = new Vector3(0f, 0f, -10f);
            cam.transform.rotation = Quaternion.identity;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = bg;
            cam.depth = 0f;
            cam.allowHDR = false;
            cam.allowMSAA = false;

            Transform old = transform.Find("Letterbox Camera");
            if (old != null) Destroy(old.gameObject);
            var bgGo = new GameObject("Letterbox Camera");
            bgGo.transform.SetParent(transform, false);
            backCam = bgGo.AddComponent<Camera>();
            backCam.orthographic = true;
            backCam.clearFlags = CameraClearFlags.SolidColor;
            backCam.backgroundColor = bg;
            backCam.cullingMask = 0;
            backCam.depth = -10f;
            backCam.allowHDR = false;
            backCam.allowMSAA = false;

            lastRect = new Rect(-1, -1, 0, 0);
            FitViewport();
        }

        /// <summary>Fits a 16:9 arena in the usable screen area and aligns its IMGUI controls.</summary>
        void FitViewport()
        {
            float sw = Mathf.Max(1f, Screen.width), sh = Mathf.Max(1f, Screen.height);
            Rect area = FitCanvas(GameScreenArea, AL.W, AL.H);
            gs = area.width / AL.W;
            gx0 = area.x;
            gy0 = sh - area.yMax;
            if (cam == null) return;
            var r = new Rect(area.x / sw, area.y / sh, area.width / sw, area.height / sh);
            if (r != lastRect) { cam.rect = r; lastRect = r; }
        }

        static Rect GameScreenArea
        {
            get
            {
                Rect safe = Screen.safeArea;
                return UseTouchControls && safe.width >= 1f && safe.height >= 1f
                    ? safe : new Rect(0f, 0f, Mathf.Max(1f, Screen.width), Mathf.Max(1f, Screen.height));
            }
        }

        static Rect FitCanvas(Rect area, float width, float height)
        {
            float scale = Mathf.Min(area.width / width, area.height / height);
            Vector2 size = new Vector2(width, height) * scale;
            return new Rect(area.center - size * 0.5f, size);
        }

        Vector2 ScreenToArena(Vector2 point) => new Vector2((point.x - gx0) / gs, (Screen.height - point.y - gy0) / gs);

        // =====================================================================================
        //  input
        // =====================================================================================

        void ReadInput()
        {
            Vector2 point = ScreenToArena(Input.mousePosition);
            mouse = new Vector2(Mathf.Clamp(point.x, 0f, AL.W), Mathf.Clamp(point.y, 0f, AL.H));

            if (State == GState.Name)
            {
                mouseDown = false;
                ReadNameInput();
                return;
            }

            bool mouseHeld = Input.GetMouseButton(0);
            bool mousePressed = Input.GetMouseButtonDown(0);
            if (!mouseHeld) pressedShakeControl = suppressFireUntilRelease = false;
            // Read ability keys first: the pause button and the deployment picker below return early,
            // and a key press is only reported for a single frame.
            if (State == GState.Play)
            {
                for (int i = 0; i < weapons.Length; i++)
                {
                    bool pick = Input.GetKeyDown(weapons[i].key);
                    if (!pick && i < 9 && i != 6) pick = Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1 + i)) || Input.GetKeyDown((KeyCode)((int)KeyCode.Keypad1 + i));
                    if (pick) SelectWeapon(i);
                }
            }
            if (mousePressed && State == GState.Play && PauseControl.Contains(mouse))
            {
                suppressFireUntilRelease = true;
                mouseDown = false;
                return;
            }
            if (State == GState.Play && ReadDeploymentInput(mousePressed, mouseHeld))
            {
                mouseDown = false;
                return;
            }

            if (mousePressed && State == GState.Play && ShakeHitbox.Contains(mouse))
                pressedShakeControl = true;
            bool shakeKey = (State == GState.Title || State == GState.Over) && Input.GetKeyDown(KeyCode.V);
            if (shakeKey || (mousePressed && pressedShakeControl)) CycleScreenShake();

            mouseDown = mouseHeld && !pressedShakeControl && !suppressFireUntilRelease;
            bool pressed = (mousePressed && !pressedShakeControl && !suppressFireUntilRelease) ||
                (State != GState.Play && Input.GetKeyDown(KeyCode.Space));

            if (pressed)
            {
                if (State == GState.Title) StartMatch();
                else if (State == GState.Over && overT > 0.8f) StartMatch();
                else StartCharge();
            }
        }

        /// <summary>Equips an ability and confirms it on screen. Returns false if it has no uses left.</summary>
        bool SelectWeapon(int index)
        {
            choosingGate = false;     // picking an ability also dismisses the deployment picker
            WeaponDef d = weapons[index];
            if (!HasCharge(index))
            {
                deniedSlot = index; deniedUntil = Now + 0.6f;
                ShowWeaponNotice(d.DisplayName + " RELOADING " + cd[index].ToString("0.0") + "s", 8f);
                Sfx.Play(Sfx.Wall, 0.45f);
                return false;
            }
            if (index != Weapon)
            {
                if (St == FireState.Wind) { St = FireState.Idle; StT = 0f; }
                Weapon = index;
            }
            // pressing the equipped ability again repeats the confirmation
            weaponSelectedAt = Now;
            deniedSlot = -1;
            ShowWeaponNotice(d.DisplayName + " SELECTED", d.hue);
            Sfx.Play(Sfx.Spawn, 0.6f);
            return true;
        }

        void ShowWeaponNotice(string text, float hue)
        {
            weaponNotice = text; weaponNoticeHue = hue; weaponNoticeAt = Now;
        }

        void CycleScreenShake()
        {
            shakeLevel = shakeLevel == 0 ? 2 : shakeLevel - 1;
            PlayerPrefs.SetInt(ShakePreference, shakeLevel);
            PlayerPrefs.Save();
        }

        // ---- username page ----
        const int MaxNameLength = 12;

        void ReadNameInput()
        {
            foreach (char c in Input.inputString)
            {
                if (c == '\b')
                {
                    if (PilotName.Length > 0) PilotName = PilotName.Substring(0, PilotName.Length - 1);
                }
                else if (c == '\n' || c == '\r') ConfirmName();
                else if (PilotName.Length < MaxNameLength && IsPilotNameCharacter(c))
                    PilotName += c;
            }
            if (Input.GetMouseButtonDown(0)) ConfirmName();
            if (nameDeny > 0f) nameDeny -= Time.unscaledDeltaTime;
        }

        static bool IsPilotNameCharacter(char c) => char.IsLetterOrDigit(c) || c == ' ' || c == '_' || c == '-';

        void ConfirmName()
        {
            PilotName = PilotName.Trim();
            if (PilotName.Length == 0) { nameDeny = 0.4f; Sfx.Play(Sfx.Wall, 0.5f); return; }
            PlayerPrefs.SetString("ArcLance.Pilot", PilotName);
            PlayerPrefs.Save();
            Sfx.Play(Sfx.Spawn);
            State = GState.Title;
        }
        // =====================================================================================
        //  run control
        // =====================================================================================

        // Waves 1, 6, 11, ... are checkpoints: retrying after a failure restarts at the latest one reached.
        const int CheckpointInterval = 5;
        int startWave = 1;

        static int CheckpointWave(int wave) => (Mathf.Max(wave, 1) - 1) / CheckpointInterval * CheckpointInterval + 1;

        /// <summary>The wave being played, or the one about to arrive at the start of a run.</summary>
        int DisplayWave => Wave > 0 ? Wave : startWave;

        void StartMatch()
        {
            int firstWave = State == GState.Over ? CheckpointWave(DisplayWave) : 1;
            ResetRun();
            startWave = firstWave;
            suppressFireUntilRelease = !UseTouchControls && Input.GetMouseButton(0);
            State = GState.Play;
            if (startWave > 1) ApplyLayout(startWave, true);
            ShieldIntro();
        }

        /// <summary>The shield is visibly raised the moment a match begins.</summary>
        void ShieldIntro()
        {
            ShieldUp = true; ShieldHp = shieldMax; shieldLife = shieldDuration; lastShieldHit = Now; shieldFlash = 1f;
            FX.Ring(AL.CoreX, AL.CoreY, 20f, shieldRadius, 0.6f, 4f, 190f);
            FX.Ring(AL.CoreX, AL.CoreY, 0f, shieldRadius * 1.3f, 0.5f, 0f, 190f, true);
            FX.PopText(AL.CoreX, AL.CoreY - shieldRadius - 14f, "SHIELD ONLINE", 190f);
            Sfx.Play(Sfx.Spawn);
        }

        void ResetRun()
        {
            ResetMobileTouches();
            touchAim = new Vector2(AL.PlayerStartX + 160f, AL.PlayerStartY);
            ResetDeployment();
            for (int i = 0; i < Enemies.Count; i++) if (Enemies[i] != null) Destroy(Enemies[i].gameObject);
            for (int i = 0; i < Bolts.Count; i++) if (Bolts[i] != null) Destroy(Bolts[i].gameObject);
            Enemies.Clear();
            Bolts.Clear();
            FX.Clear();
            EnsureWeapons();
            for (int i = 0; i < cd.Length; i++) { cd[i] = 0f; cdTotal[i] = 0f; charges[i] = MaxCharges(i); }
            Weapon = 0;
            weaponSelectedAt = float.NegativeInfinity; deniedSlot = -1; weaponNotice = null;
            if (Player != null) { Player.ResetState(); Player.hp = Mathf.Clamp(startLives, 1, maxLives); }
            waveRewarded = true;
            if (layoutWave != 1 && obstaclesRoot != null) ApplyLayout(1, false);
            Score = Combo = 0; comboT = 0f; Wave = 0; startWave = 1; waveDelay = 0.6f;
            St = FireState.Idle; StT = 0f; Hitstop = 0f; Ts = 1f;
            mouseDown = pressedShakeControl = suppressFireUntilRelease = false;
            leaderLabel = "";
            shakePulses.Clear();
            Flash = 0f; banner = 0f; overT = 0f; denyT = 0f;
            ShieldHp = shieldMax; ShieldUp = true; shieldLife = shieldDuration; shieldT = 0f; shieldShots = 0;
            aegisCastAt = float.NegativeInfinity;
            if (kit != null) { Destroy(kit.gameObject); kit = null; } lastShieldHit = -10f; shieldFlash = 0f;
            breached = false; overReason = "HULL BREACH";
        }

        // =====================================================================================
        //  simulation
        // =====================================================================================

        void Step(float rdt)
        {
            Now += rdt;
            if (Hitstop > 0f) { Hitstop -= rdt; Render(); return; }

            Ts += (1f - Ts) * Mathf.Min(1f, rdt * 2.6f);
            float dt = rdt * Ts;
            Flash *= Mathf.Exp(-rdt * 7f);
            shieldFlash *= Mathf.Exp(-rdt * 6f);
            if (banner > 0f) banner -= rdt;
            if (denyT > 0f) denyT -= rdt;
            if (comboT > 0f) { comboT -= dt; if (comboT <= 0f) Combo = 0; }
            Player.recoil *= Mathf.Exp(-dt * 16f);
            for (int i = 0; i < cd.Length; i++)
            {
                // special ammo: one stored use comes back every Cooldown (>= 3) seconds
                if (Unlimited(i) || charges[i] >= MaxCharges(i)) continue;
                cd[i] -= dt;
                if (cd[i] <= 0f)
                {
                    charges[i]++;
                    cdTotal[i] = weapons[i].Cooldown;
                    cd[i] = charges[i] < MaxCharges(i) ? cdTotal[i] : 0f;
                    Sfx.Play(Sfx.Spawn, 0.35f);
                }
            }
            UpdateShield(dt);
            if (State == GState.Play && St != FireState.Wind && Weapon != 0 && !HasCharge(Weapon))
            {
                Weapon = 0;                                   // this special is used up: back to the standard lance
                weaponSelectedAt = Now; weaponNotice = null;
                FX.PopText(Player.x, Player.y - 52f, weapons[0].DisplayName, weapons[0].hue);
                Sfx.Play(Sfx.Spawn, 0.6f);
            }
            if (layoutFade < 1f)
            {
                layoutFade = Mathf.Min(1f, layoutFade + rdt / 0.6f);
                for (int i = 0; i < obstacleSrs.Count; i++)
                    if (obstacleSrs[i] != null) { Color c = obstacleSrs[i].color; c.a = layoutFade; obstacleSrs[i].color = c; }
            }

            if (State == GState.Play) PlayerMove(dt);
            Vector2 aim = UseTouchControls ? touchAim : mouse;
            Player.aim = Mathf.Atan2(aim.y - Player.y, aim.x - Player.x);

            if (State == GState.Play)
            {
                if (St == FireState.Wind)
                {
                    StT += dt;
                    UpdateCharge(dt);
                    if (StT >= AL.Wind) { FireWeapon(); St = FireState.Cool; StT = 0f; }
                }
                else if (St == FireState.Cool)
                {
                    StT += dt;
                    if (StT >= AL.Cool)
                    {
                        St = FireState.Idle;
                        if (mouseDown || mobileShotPending) StartCharge();
                        mobileShotPending = false;
                    }
                }
                else if (mouseDown) StartCharge();
            }
            else if (State == GState.Over) overT += rdt;

            UpdateEnemies(dt);
            UpdateSoldiers(dt);
            UpdateBolts(dt);
            UpdateKit(dt);
            FX.Tick(dt);
            FX.TickPops(rdt);
            Render();
        }

        void PlayerMove(float dt)
        {
            PlayerShip p = Player;
            float ax = UseTouchControls ? mobileMovement.x :
                (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1f : 0f)
                - (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1f : 0f);
            float ay = UseTouchControls ? mobileMovement.y :
                (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 1f : 0f)
                - (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1f : 0f);
            float l = AL.Hyp(ax, ay);
            if (UseTouchControls || l < 1e-4f) l = 1f;
            p.chill = Mathf.Max(0f, p.chill - dt);
            float sp = 255f * (St == FireState.Wind ? 0.5f : 1f) * (p.chill > 0f ? 0.6f : 1f);
            p.vx += (ax / l * sp - p.vx) * Mathf.Min(1f, dt * 12f);
            p.vy += (ay / l * sp - p.vy) * Mathf.Min(1f, dt * 12f);
            Vector2 previous = new Vector2(p.x, p.y);
            p.x += p.vx * dt; p.y += p.vy * dt;
            ResolveActorMove(previous, ref p.x, ref p.y, p.r);
            p.inv -= dt;
            p.trailT -= dt;
            if ((ax != 0f || ay != 0f) && p.trailT <= 0f)
            {
                p.trailT = 0.04f;
                FX.Spark(p.x - p.vx * 0.03f, p.y - p.vy * 0.03f, -p.vx * 0.1f, -p.vy * 0.1f, 0.35f, 195f, 0, 2.6f, 3f);
            }
        }

        readonly List<Vector2[]> hudExclusions = new List<Vector2[]>();
        static readonly Vector2[] RectOutline =
        {
            new Vector2(-1f, 1f), new Vector2(1f, 1f), new Vector2(1f, -1f), new Vector2(-1f, -1f)
        };

        void UpdateHudExclusions()
        {
            hudExclusions.Clear();
            AddHudExclusion(ScoreHud, ScoreRail, Gfx.HudOutline);
            BuildHudExclusions();
        }

        /// <summary>The areas the HUD covers, which the player and enemies keep out of.</summary>
        void BuildHudExclusions()
        {
            hudExclusions.Clear();
            AddHudExclusion(ScoreHud, ScorePanel, Gfx.ScoreOutline);
            AddHudExclusion(ScoreHud, Rect.MinMaxRect(47f, ScoreRail.yMax - 1f, 323f, ScorePanel.yMin + 1f), RectOutline);
            AddHudExclusion(StatusHud, StatusRail, Gfx.HudOutline);
            AddHudExclusion(StatusHud, StatusPanel, Gfx.StatusOutline);
            AddHudExclusion(StatusHud, Rect.MinMaxRect(944f, StatusRail.yMax - 1f, 1240f, StatusPanel.yMin + 1f), RectOutline);
            AddHudExclusion(StatusHud, ShakeControl, Gfx.HudOutline);
            AddHudExclusion(WaveHud, TitlePanel, Gfx.HudOutline);
            AddHudExclusion(WaveHud, WavePanel, Gfx.WaveOutline);
            AddHudExclusion(WaveHud, LayoutPanel, Gfx.HudOutline);
            AddHudExclusion(WaveHud, PennantArea(WestPennantX), RectOutline);
            AddHudExclusion(WaveHud, PennantArea(EastPennantX), RectOutline);
            AddHudExclusion(AmmoHud, EquipmentPanel, Gfx.HudOutline);
            AddHudExclusion(new HudPlacement(0f, 0f, 1f), PauseControl, PauseOutline);
        }

        /// <summary>
        /// The equipment bar is a different size on phones. A device never changes kind, but the editor can switch
        /// between Game and Simulator view during play, so keep the cards, labels and tap areas in step.
        /// </summary>
        void FollowTouchLayout()
        {
            if (touchLayout == UseTouchControls || ammoLayer == null) return;
            touchLayout = UseTouchControls;
            AmmoHud.Apply(ammoLayer);
            BuildHudExclusions();
            Nav.Build(IsHudExcluded);
            ResetMobileTouches();
        }

        void AddHudExclusion(HudPlacement placement, Rect area, Vector2[] outline)
        {
            Rect panel = placement.Place(area);
            Vector2 center = panel.center;
            Vector2[] polygon = new Vector2[outline.Length];
            for (int i = 0; i < polygon.Length; i++)
                polygon[i] = center + new Vector2(outline[i].x * panel.width * 0.5f, -outline[i].y * panel.height * 0.5f);
            hudExclusions.Add(polygon);
        }

        bool IsHudExcluded(Vector2 point) => HudMoveFraction(point, point) < 1f;

        static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;

        float HudMoveFraction(Vector2 start, Vector2 end)
        {
            Vector2 delta = end - start;
            float nearest = 1f;
            foreach (Vector2[] polygon in hudExclusions)
            {
                // Clip the actor center against the panel's convex outline in canvas space.
                float enter = 0f, exit = nearest;
                for (int i = 0; i < polygon.Length && enter < exit; i++)
                {
                    Vector2 vertex = polygon[i];
                    Vector2 edge = polygon[(i + 1) % polygon.Length] - vertex;
                    float side = Cross(edge, start - vertex);
                    float along = Cross(edge, delta);
                    if (along > 0f) enter = Mathf.Max(enter, -side / along);
                    else if (along < 0f) exit = Mathf.Min(exit, -side / along);
                    else if (side <= 0f) exit = 0f;
                }
                if (enter < exit) nearest = enter;
            }
            return nearest;
        }

        Vector2 ClipHudMove(Vector2 start, Vector2 target)
        {
            float fraction = HudMoveFraction(start, target);
            if (fraction >= 1f) return target;
            float distance = Vector2.Distance(start, target);
            return distance > 0f ? Vector2.Lerp(start, target, Mathf.Max(0f, fraction - 0.01f / distance)) : start;
        }

        void ResolveActorMove(Vector2 previous, ref float x, ref float y, float radius)
        {
            AL.PushOut(ref x, ref y, radius);
            Vector2 target = new Vector2(x, y);
            if (HudMoveFraction(previous, target) >= 1f) return;

            // Split the blocked move by axis so actors can slide along a HUD edge.
            Vector2 slide = ClipHudMove(previous, new Vector2(target.x, previous.y));
            slide = ClipHudMove(slide, new Vector2(slide.x, target.y));
            x = slide.x;
            y = slide.y;
            AL.PushOut(ref x, ref y, radius);
            if (HudMoveFraction(slide, new Vector2(x, y)) >= 1f) return;

            x = previous.x;
            y = previous.y;
        }

        public Vector2 Muzzle()
        {
            float d = Player.BarrelLength(CurrentWeapon.kind);
            Vector2 muzzle = new Vector2(Player.x + Mathf.Cos(Player.aim) * d, Player.y + Mathf.Sin(Player.aim) * d);
            return AL.ShotFraction(Player.x, Player.y, muzzle.x, muzzle.y, ignoreFortress: true) < 1f
                ? new Vector2(Player.x, Player.y) : muzzle;
        }

        bool Unlimited(int i) { return weapons[i].kind == WeaponKind.Lance; }
        int MaxCharges(int i) { return Unlimited(i) ? 0 : Mathf.Max(1, weapons[i].charges); }
        bool AnySpecialReady()
        {
            for (int i = 0; i < weapons.Length; i++) if (!Unlimited(i) && charges[i] > 0) return true;
            return false;
        }

        bool HasCharge(int i) { return Unlimited(i) || charges[i] > 0; }

        public WeaponDef CurrentWeapon { get { return weapons[Mathf.Clamp(Weapon, 0, weapons.Length - 1)]; } }

        /// <summary>Player aim guide, limited by the first wall that blocks a player shot.</summary>
        public RayHit Ray(float x, float y, float a, float max)
        {
            float dx = Mathf.Cos(a), dy = Mathf.Sin(a);
            max *= AL.ShotFraction(x, y, x + dx * max, y + dy * max, ignoreFortress: true);
            for (float d = 0f; d < max; d += 5f)
            {
                float px = x + dx * d, py = y + dy * d;
                for (int i = 0; i < Enemies.Count; i++)
                {
                    Enemy e = Enemies[i];
                    if (!e.dead && e.spawn >= 1f && AL.Hyp(px - e.x, py - e.y) < e.r + 7f &&
                        AL.ShotFraction(px, py, e.x, e.y, ignoreFortress: true) == 1f)
                        return new RayHit { x = px, y = py, e = e };
                }
            }
            return new RayHit { x = x + dx * max, y = y + dy * max, e = null };
        }

        // ---- phase 1: charge ----
        void StartCharge()
        {
            if (St != FireState.Idle || State != GState.Play) return;
            if (!HasCharge(Weapon))
            {
                if (denyT <= 0f) { denyT = 0.35f; Sfx.Play(Sfx.Wall, 0.45f); }
                return;
            }
            St = FireState.Wind; StT = 0f;
            Sfx.Play(Sfx.Charge);
        }

        void UpdateCharge(float dt)
        {
            float c = Mathf.Clamp01(StT / AL.Wind);
            Vector2 m = Muzzle();
            float hue = CurrentWeapon.hue;
            if (Random.value < 0.9f)
                for (int i = 0; i < 2; i++)
                    FX.AddMote(AL.Rnd(0f, AL.TAU), AL.Rnd(46f, 92f), AL.Rnd(0.16f, 0.3f), AL.Rnd(2f, 5f) * (Random.value < 0.5f ? -1f : 1f));
            if (Mathf.Floor(StT * 40f) != Mathf.Floor((StT - dt) * 40f) && c < 0.9f)
                FX.Ring(m.x, m.y, 56f - c * 20f, 6f, 0.14f, 1.2f, hue);
        }

        // ---- phase 2: fire ----
        void FireWeapon()
        {
            WeaponDef d = CurrentWeapon;
            RegisterShot();
            if (!Unlimited(Weapon))
            {
                if (charges[Weapon] >= MaxCharges(Weapon)) { cd[Weapon] = d.Cooldown; cdTotal[Weapon] = d.Cooldown; }
                charges[Weapon]--;
            }
            Vector2 m = Muzzle();
            float a = Player.aim, ca = Mathf.Cos(a), sa = Mathf.Sin(a);

            AddScreenShake(1.4f, 0.15f, a + Mathf.PI);
            Player.recoil = 9f; Flash = 0.18f; FlashHue = d.hue;
            FX.Ring(m.x, m.y, 4f, 70f, 0.28f, 3f, d.hue);
            FX.Ring(m.x, m.y, 2f, 38f, 0.2f, 5f, d.hue + 10f);
            FX.Ring(m.x, m.y, 0f, 120f, 0.22f, 0f, d.hue, true);

            if (d.kind == WeaponKind.Aegis)
            {
                CastAegis(d);
                return;
            }

            FX.Burst(m.x, m.y, a, 0.28f, 400f, 1100f, 26, d.hue, 0.45f, 1, 2.2f, 3f);
            FX.Burst(m.x, m.y, a + Mathf.PI, 0.9f, 80f, 380f, 12, d.hue + 10f, 0.3f, 0, 2.4f, 4f);
            for (int i = 0; i < 2; i++) FX.Ring(m.x + ca * 10f, m.y + sa * 10f, 6f, 60f, 0.2f, 2f, d.hue + 5f);
            Player.vx -= ca * 120f; Player.vy -= sa * 120f;

            FireFriendlyVolley(m, a, d);
            Sfx.Play(Sfx.Fire);
        }

        void FireFriendlyVolley(Vector2 origin, float angle, WeaponDef weapon, bool fromSoldier = false)
        {
            int pellets = weapon.kind == WeaponKind.Fan ? 5 : 1;
            for (int k = 0; k < pellets; k++)
            {
                float spread = (k - (pellets - 1) * 0.5f) * 0.24f;
                SpawnBolt(origin, angle + spread, weapon, false, fromSoldier: fromSoldier);
            }
        }

        void SpawnBolt(Vector2 origin, float angle, WeaponDef weapon, bool hostile, float? hue = null, bool fromSoldier = false)
        {
            var go = new GameObject("Bolt");
            go.transform.SetParent(boltsRoot, false);
            var bolt = go.AddComponent<Bolt>();
            bolt.Init(this, origin.x, origin.y, angle, weapon, hostile, hue, fromSoldier);
            Bolts.Add(bolt);
        }

        /// <summary>Applies a hit. Regular enemies die outright; leaders lose hit points first.</summary>
        public void DamageEnemy(Enemy e, int dmg, float hx, float hy, float ang)
        {
            if (e.dead || dmg <= 0) return;
            if (!e.leader || dmg >= e.hp) { KillEnemy(e, hx, hy, ang); return; }

            e.hp -= dmg;
            e.hitFlash = 0.15f;
            float col = e.Hue;
            FX.Ring(hx, hy, 4f, 56f, 0.3f, 3f, col);
            FX.Burst(hx, hy, ang, 0.7f, 150f, 620f, 18, col, 0.5f, 1, 2.2f, 2.8f);
            FX.PopText(e.x, e.y - e.r - 26f, "-" + dmg, col);
            e.vx += Mathf.Cos(ang) * 40f; e.vy += Mathf.Sin(ang) * 40f;     // a small shove
            AddScreenShake(1.8f, 0.16f, ang);
            Hitstop = Mathf.Max(Hitstop, 0.03f);
            Sfx.Play(Sfx.Wall, 0.8f);
        }

        public void KillEnemy(Enemy e, float hx, float hy, float ang)
        {
            if (e.dead) return;
            e.dead = true;
            Combo = comboT > 0f ? Combo + 1 : 1; comboT = 2.4f;
            int pts = 100 * Combo * (e.leader ? 5 : 1); Score += pts;
            float col = e.Hue;

            FX.Ring(e.x, e.y, 0f, 230f, 0.4f, 0f, 190f, true);
            FX.Ring(e.x, e.y, 6f, 150f, 0.45f, 5f, 190f);
            FX.Ring(e.x, e.y, 4f, 210f, 0.6f, 2f, col);
            FX.Ring(e.x, e.y, 2f, 90f, 0.3f, 8f, 0f);
            FX.Burst(e.x, e.y, ang, 0.45f, 300f, 1000f, 40, 190f, 0.7f, 1, 2.6f, 2.4f);
            FX.Burst(e.x, e.y, 0f, Mathf.PI, 60f, 520f, 56, col, 0.9f, 1, 2.4f, 2.2f);
            FX.Burst(e.x, e.y, 0f, Mathf.PI, 20f, 200f, 30, col, 1.1f, 0, 3.2f, 1.6f);

            int n = e.leader ? 18 : 9;
            for (int i = 0; i < n; i++)
            {
                float a = (float)i / n * AL.TAU + AL.Rnd(-0.3f, 0.3f), s = AL.Rnd(120f, 460f);
                FX.AddShard(e.x + Mathf.Cos(a) * 5f, e.y + Mathf.Sin(a) * 5f,
                            Mathf.Cos(a) * s + Mathf.Cos(ang) * 260f, Mathf.Sin(a) * s + Mathf.Sin(ang) * 260f, col);
            }
            if (e.leader)
            {
                FX.Ring(e.x, e.y, 0f, 420f, 0.7f, 0f, col, true);
                FX.Ring(e.x, e.y, 10f, 320f, 0.8f, 6f, col);
                FX.Burst(e.x, e.y, 0f, Mathf.PI, 100f, 800f, 70, col, 1.1f, 1, 2.8f, 2.0f);
            }

            AddScreenShake(e.leader ? 4.8f : 2.8f, e.leader ? 0.27f : 0.19f, ang);
            Flash = e.leader ? 0.8f : 0.55f; FlashHue = e.leader ? col : 190f;
            Hitstop = e.leader ? 0.12f : 0.07f; Ts = e.leader ? 0.12f : 0.18f;
            FX.PopText(e.x, e.y - 26f, (e.leader ? "LEADER DOWN  " : "") + (Combo > 1 ? "x" + Combo + "  " : "") + "+" + pts,
                       e.leader ? col : (Combo > 1 ? 45f : 190f));
            Sfx.Play(Sfx.Kill);
            TrySpawnKit(e);
            Destroy(e.gameObject);
        }

        // ---- first-aid kits ----
        const float KitLifetime = 15f;

        /// <summary>A kill occasionally drops a first-aid kit at a random open spot (only while lives are missing).</summary>
        void TrySpawnKit(Enemy killed)
        {
            if (kit != null || State != GState.Play || Player.hp >= maxLives || pickupsRoot == null) return;
            float chance = killed.leader ? 0.6f : 0.14f;
            if (Random.value >= chance) return;

            float x = 0f, y = 0f; bool found = false;
            for (int tries = 0; tries < 12 && !found; tries++)
            {
                if (!Nav.RandomSpot(110f, out x, out y)) break;
                found = true;
                for (int i = 0; i < Enemies.Count; i++)
                    if (!Enemies[i].dead && Enemies[i] != killed && AL.Hyp(Enemies[i].x - x, Enemies[i].y - y) < 120f) { found = false; break; }
                if (AL.Hyp(Player.x - x, Player.y - y) < 90f) found = false;
                // Nav only rules out the centre; keep the whole kit out from under the buttons
                if (!ClearOfHud(new Vector2(x, y), MedKit.Radius + 16f)) found = false;
            }
            if (!found) return;

            var go = new GameObject("First Aid Kit");
            go.transform.SetParent(pickupsRoot, false);
            kit = go.AddComponent<MedKit>();
            kit.Init(x, y, KitLifetime, Now);
            FX.Ring(x, y, 4f, 70f, 0.5f, 3f, 135f);
            FX.PopText(x, y - 34f, "FIRST AID", 135f);
            Sfx.Play(Sfx.Spawn, 0.8f);
        }

        void UpdateKit(float dt)
        {
            if (kit == null) return;
            kit.life -= dt;
            if (kit.life <= 0f)
            {
                FX.Ring(kit.x, kit.y, 10f, 40f, 0.3f, 2f, 135f);
                Destroy(kit.gameObject); kit = null;
                return;
            }
            if (State == GState.Play && AL.Hyp(kit.x - Player.x, kit.y - Player.y) < MedKit.Radius + Player.r)
            {
                if (Player.hp < maxLives)
                {
                    Player.hp++;
                    FX.PopText(Player.x, Player.y - 52f, "+1 LIFE", 130f);
                    FX.Ring(Player.x, Player.y, 10f, 120f, 0.5f, 3f, 130f);
                    FX.Burst(Player.x, Player.y, 0f, Mathf.PI, 60f, 320f, 22, 130f, 0.6f, 1, 2f, 2.8f);
                    Sfx.Play(Sfx.Spawn);
                }
                Destroy(kit.gameObject); kit = null;
            }
        }
        // ---- special ammo effects ----
        public void Detonate(WeaponDef d, float x, float y, float ang)
        {
            float R = Mathf.Max(60f, d.power);
            if (d.kind == WeaponKind.Nova)
            {
                FX.Ring(x, y, 0f, R * 1.7f, 0.5f, 0f, d.hue, true);
                FX.Ring(x, y, 6f, R, 0.45f, 6f, d.hue);
                FX.Ring(x, y, 4f, R * 1.35f, 0.6f, 2f, d.hue + 20f);
                FX.Burst(x, y, 0f, Mathf.PI, 120f, 900f, 70, d.hue, 0.8f, 1, 2.6f, 2.2f);
                AddScreenShake(3.8f, 0.24f, ang);
                Flash = Mathf.Max(Flash, 0.5f); FlashHue = d.hue;
                for (int i = 0; i < Enemies.Count; i++)
                {
                    Enemy e = Enemies[i];
                    if (e.dead || e.spawn < 1f) continue;
                    if (AL.Hyp(e.x - x, e.y - y) < R + e.r && AL.ShotFraction(x, y, e.x, e.y, ignoreFortress: true) == 1f)
                        DamageEnemy(e, d.damage, e.x, e.y, Mathf.Atan2(e.y - y, e.x - x));
                }
                Sfx.Play(Sfx.Kill);
            }
            else
            {
                FX.Ring(x, y, 0f, R * 1.4f, 0.5f, 0f, d.hue, true);
                FX.Ring(x, y, 6f, R, 0.5f, 4f, d.hue);
                FX.Burst(x, y, 0f, Mathf.PI, 60f, 520f, 44, d.hue, 0.8f, 1, 2.2f, 2.4f);
                AddScreenShake(1.6f, 0.22f);
                for (int i = 0; i < Enemies.Count; i++)
                {
                    Enemy e = Enemies[i];
                    if (e.dead || e.spawn < 1f) continue;
                    if (AL.Hyp(e.x - x, e.y - y) < R + e.r && AL.ShotFraction(x, y, e.x, e.y, ignoreFortress: true) == 1f)
                    {
                        e.frozen = 3.5f * (e.leader ? (e.kind == 0 ? 0.15f : 0.4f) : 1f); e.vx = e.vy = 0f;   // leaders resist (brutes almost immune)
                        FX.Ring(e.x, e.y, 4f, 46f, 0.4f, 2f, d.hue);
                        FX.Burst(e.x, e.y, 0f, Mathf.PI, 40f, 260f, 12, d.hue, 0.6f, 1, 1.8f, 2.8f);
                    }
                }
                Sfx.Play(Sfx.Wall);
            }
        }

        void CastAegis(WeaponDef d)
        {
            ShieldUp = true; ShieldHp = shieldMax; shieldLife = shieldDuration; shieldShots = 0; shieldT = 0f; shieldFlash = 1f; lastShieldHit = Now;
            aegisCastAt = Now;
            float R = Mathf.Max(100f, d.power);
            FX.Ring(AL.CoreX, AL.CoreY, 10f, R * 1.2f, 0.7f, 0f, d.hue, true);
            FX.Ring(AL.CoreX, AL.CoreY, 10f, R, 0.6f, 5f, d.hue);
            FX.Ring(AL.CoreX, AL.CoreY, 10f, shieldRadius, 0.5f, 3f, d.hue + 20f);
            for (int i = 0; i < Enemies.Count; i++)
            {
                Enemy e = Enemies[i];
                if (e.dead) continue;
                float dx = e.x - AL.CoreX, dy = e.y - AL.CoreY, dd = AL.Hyp(dx, dy);
                if (dd < 1e-3f) { dx = 1f; dy = 0f; dd = 1f; }
                if (dd < R)
                {
                    e.vx = dx / dd * 780f; e.vy = dy / dd * 780f; e.stun = 0.8f;
                    FX.Ring(e.x, e.y, 4f, 40f, 0.3f, 2f, d.hue);
                }
            }
            AddScreenShake(2.4f, 0.24f);
            Sfx.Play(Sfx.Spawn);
            Sfx.Play(Sfx.Wall, 0.7f);
        }

        // ---- ricochet ----
        public void OnBoltBounce(float x, float y, float nx, float ny, float hue)
        {
            float na = Mathf.Atan2(ny, nx);
            FX.Ring(x, y, 2f, 54f, 0.26f, 2.5f, hue);
            FX.Ring(x, y, 0f, 80f, 0.18f, 0f, hue, true);
            FX.Burst(x, y, na, 1.0f, 140f, 620f, 22, hue, 0.5f, 1, 2.2f, 2.6f);
            FX.Burst(x, y, na, 1.25f, 30f, 200f, 8, hue + 10f, 0.5f, 0, 3f, 3f);
            FX.Burst(x, y, na, 0.5f, 300f, 700f, 6, 45f, 0.4f, 1, 2f, 2.6f);
            AddScreenShake(0.75f, 0.12f, na + Mathf.PI);
            Flash = Mathf.Max(Flash, 0.07f);
            if (Time.unscaledTime - lastWallSfx > 0.05f) { lastWallSfx = Time.unscaledTime; Sfx.Play(Sfx.Wall, 0.8f); }
        }

        public void OnBoltExpired(float x, float y, float hue)
        {
            FX.Ring(x, y, 2f, 36f, 0.25f, 2f, hue);
            FX.Burst(x, y, 0f, Mathf.PI, 40f, 260f, 14, hue, 0.4f, 1, 1.8f, 3f);
        }

        void UpdateBolts(float dt)
        {
            for (int i = 0; i < Bolts.Count; i++) if (!Bolts[i].dead) Bolts[i].Tick(dt);
            for (int i = Bolts.Count - 1; i >= 0; i--)
            {
                if (Bolts[i].dead)
                {
                    Destroy(Bolts[i].gameObject);       // takes the trail with it: no track is left behind
                    Bolts.RemoveAt(i);
                }
            }
        }

        // =====================================================================================
        //  shield
        // =====================================================================================

        void UpdateShield(float dt)
        {
            if (ShieldUp)
            {
                if (Now - lastShieldHit > 1.5f) ShieldHp = Mathf.Min(shieldMax, ShieldHp + shieldRegen * dt);
                // the shield only lasts shieldDuration seconds each time it is raised
                if (State == GState.Play && Wave > 0) shieldLife -= dt;   // stays up until the first wave actually arrives
                if (shieldLife <= 0f && State == GState.Play)
                {
                    ShieldUp = false; shieldT = shieldDownTime; shieldShots = 0;      // cooldown starts
                    FX.Ring(AL.CoreX, AL.CoreY, shieldRadius, shieldRadius * 1.25f, 0.5f, 3f, 190f);
                    Sfx.Play(Sfx.Wall, 0.6f);
                }
            }
            else if (shieldT > 0f) shieldT = Mathf.Max(0f, shieldT - dt);          // cooling down
        }

        /// <summary>Every shot fired counts toward the next shield (once the cooldown is over).</summary>
        void RegisterShot()
        {
            if (ShieldUp || shieldT > 0f || State != GState.Play) return;
            shieldShots++;
            if (shieldShots >= shotsToShield) RaiseShield();
        }

        void RaiseShield()
        {
            ShieldUp = true; ShieldHp = shieldMax; shieldLife = shieldDuration; shieldShots = 0; shieldT = 0f;
            shieldFlash = 1f; lastShieldHit = Now;
            FX.Ring(AL.CoreX, AL.CoreY, 20f, shieldRadius, 0.6f, 4f, 190f);
            FX.Ring(AL.CoreX, AL.CoreY, 0f, shieldRadius * 1.3f, 0.5f, 0f, 190f, true);
            FX.PopText(AL.CoreX, AL.CoreY - shieldRadius - 14f, "SHIELD UP", 190f);
            Sfx.Play(Sfx.Spawn);
        }

        public float ShieldLifeFraction { get { return ShieldUp ? Mathf.Clamp01(shieldLife / Mathf.Max(0.01f, shieldDuration)) : 0f; } }

        public float ShieldDownFraction { get { return ShieldUp ? 0f : Mathf.Clamp01(shieldT / Mathf.Max(0.01f, shieldDownTime)); } }

        bool ShieldCooling { get { return !ShieldUp && shieldT > 0f; } }
        void DamageShield(float damage, float hx, float hy, float nx, float ny)
        {
            ShieldHp -= damage;
            lastShieldHit = Now; shieldFlash = 1f;
            float na = Mathf.Atan2(ny, nx);
            FX.Ring(hx, hy, 4f, 60f, 0.3f, 3f, 190f);
            FX.Burst(hx, hy, na, 0.9f, 120f, 480f, 14, 190f, 0.4f, 1, 2f, 3f);
            AddScreenShake(1f, 0.14f, na + Mathf.PI);
            Sfx.Play(Sfx.Wall, 0.7f);
            if (ShieldHp <= 0f)
            {
                ShieldHp = 0f; ShieldUp = false; shieldT = shieldDownTime; shieldShots = 0;
                FX.Ring(AL.CoreX, AL.CoreY, 0f, shieldRadius * 1.5f, 0.6f, 0f, 350f, true);
                FX.Ring(AL.CoreX, AL.CoreY, 10f, shieldRadius, 0.6f, 4f, 350f);
                AddScreenShake(3.5f, 0.24f, na + Mathf.PI);
                Flash = Mathf.Max(Flash, 0.4f); FlashHue = 350f;
                Sfx.Play(Sfx.Hurt);
            }
        }

        bool InterceptHostileAttack(float oldX, float oldY, float x, float y)
        {
            if (!ShieldUp || AL.Hyp(oldX - AL.CoreX, oldY - AL.CoreY) < shieldRadius ||
                AL.Hyp(x - AL.CoreX, y - AL.CoreY) >= shieldRadius) return false;
            Vector2 normal = new Vector2(x - AL.CoreX, y - AL.CoreY).normalized;
            if (normal == Vector2.zero) normal = new Vector2(oldX - AL.CoreX, oldY - AL.CoreY).normalized;
            DamageShield(10f, AL.CoreX + normal.x * shieldRadius, AL.CoreY + normal.y * shieldRadius, normal.x, normal.y);
            return true;
        }

        internal bool HitWithHostileBolt(float oldX, float oldY, float x, float y, float angle, WeaponDef weapon)
        {
            if (State != GState.Play || InterceptHostileAttack(oldX, oldY, x, y)) return true;
            if (HitSoldier(x, y)) return true;
            if (AL.Hyp(x - Player.x, y - Player.y) >= Player.r + 3f ||
                AL.ShotFraction(x, y, Player.x, Player.y) < 1f) return false;
            if (Player.inv <= 0f)
            {
                if (weapon.kind == WeaponKind.Stasis) Player.chill = 1.5f;
                Hurt(angle, weapon.damage);
            }
            return true;
        }

        /// <summary>Enemies that hit the shield from outside are pushed back and reflected.</summary>
        void ShieldCollide(Enemy e)
        {
            float dx = e.x - AL.CoreX, dy = e.y - AL.CoreY, d = AL.Hyp(dx, dy);
            if (d < 1e-3f) return;
            float minD = shieldRadius + e.r;
            if (ShieldUp && e.wasOutside && d < minD)
            {
                float nx = dx / d, ny = dy / d;
                e.x = AL.CoreX + nx * minD; e.y = AL.CoreY + ny * minD;
                float vn = e.vx * nx + e.vy * ny;
                if (vn < 0f) { e.vx -= 2f * vn * nx; e.vy -= 2f * vn * ny; }
                e.vx += nx * 260f; e.vy += ny * 260f;
                e.stun = 0.35f;
                DamageShield(e.leader ? 25f : (e.fast ? 8f : 12f),
                    AL.CoreX + nx * shieldRadius, AL.CoreY + ny * shieldRadius, nx, ny);
            }
            else if (d >= minD) e.wasOutside = true;
            else if (d < shieldRadius - e.r) e.wasOutside = false;
        }

        // =====================================================================================
        //  enemies
        // =====================================================================================

        /// <summary>Leaders join the waves from this round onward.</summary>
        public const int LeaderFirstWave = 4;
        static readonly WeaponDef SiegeShot = new WeaponDef
            { name = "Siege Shell", speed = 320f, lifetime = 1.45f, wallHits = 1, damage = 2 };
        static readonly WeaponDef Rocket = new WeaponDef
            { name = "Rocket", speed = 400f, lifetime = 1.25f, wallHits = 1 };
        static readonly WeaponDef Flame = new WeaponDef
            { name = "Flame", speed = 370f, lifetime = 0.40f, wallHits = 1 };
        static readonly WeaponDef ArcShot = new WeaponDef
            { name = "Arc Bolt", speed = 370f, lifetime = 1.55f, wallHits = 2 };
        static readonly WeaponDef BeamPulse = new WeaponDef
            { name = "Beam Pulse", speed = 1550f, lifetime = 0.30f, wallHits = 1 };
        static readonly WeaponDef FrostShot = new WeaponDef
            { name = "Frost Bolt", kind = WeaponKind.Stasis, speed = 390f, lifetime = 1.25f, wallHits = 1 };

        void UpdateEnemyWeapon(Enemy e, float dt)
        {
            if (State != GState.Play || e.stun > 0f)
            {
                e.shotWindup = 0f;
                return;
            }
            if (e.approach != FortressApproach.Core)
            {
                if (e.postHold <= 0f)
                {
                    e.attackCooldown = Mathf.Max(0f, e.attackCooldown - dt);
                    return;
                }
                e.postHold = Mathf.Max(0f, e.postHold - dt);
                if (e.postHold <= 0f) e.approach = FortressApproach.Core;
            }
            if (e.shotWindup > 0f)
            {
                e.shotWindup = Mathf.Max(0f, e.shotWindup - dt);
                if (e.shotWindup > 0f) return;
                e.attackCooldown = e.Arsenal == EnemyArsenal.SiegeGun || e.Arsenal == EnemyArsenal.MortarLauncher
                    ? 4f : e.leader ? 2.5f : 3.2f;
                e.approach = FortressApproach.Core;
                e.postHold = 0f;
                if (AL.ShotFraction(e.x, e.y, e.shotTarget.x, e.shotTarget.y) < 1f) return;
                Vector2 origin = e.WeaponMuzzle(e.shotTarget);
                float angle = Mathf.Atan2(e.shotTarget.y - origin.y, e.shotTarget.x - origin.x);
                FireEnemyAttack(e, origin, angle);
                FX.Ring(origin.x, origin.y, 2f, 24f, 0.18f, 2f, e.Hue);
                Sfx.Play(Sfx.Fire, 0.28f);
                return;
            }

            e.attackCooldown = Mathf.Max(0f, e.attackCooldown - dt);
            float range = e.Arsenal == EnemyArsenal.FlameTurret ? 150f : e.leader ? 420f : 340f;
            if (e.attackCooldown <= 0f && TryEnemyTarget(e, range, out Vector2 target))
            {
                e.shotTarget = target;
                e.shotWindup = e.WeaponWindup;
            }
        }

        void FireEnemyAttack(Enemy e, Vector2 origin, float angle)
        {
            switch (e.Arsenal)
            {
                case EnemyArsenal.SiegeGun:
                    SpawnBolt(origin, angle, SiegeShot, true, e.Hue);
                    break;
                case EnemyArsenal.RocketLauncher:
                    for (int i = -1; i <= 1; i++)
                        SpawnBolt(origin, angle + i * 0.10f, Rocket, true, e.Hue);
                    break;
                case EnemyArsenal.FlameTurret:
                    for (int i = -2; i <= 2; i++)
                        SpawnBolt(origin, angle + i * 0.16f, Flame, true, e.Hue);
                    break;
                case EnemyArsenal.ArcTower:
                    SpawnBolt(origin, angle, ArcShot, true, e.Hue);
                    break;
                case EnemyArsenal.BeamEmitter:
                    SpawnBolt(origin, angle, BeamPulse, true, e.Hue);
                    break;
                case EnemyArsenal.FrostTurret:
                    SpawnBolt(origin, angle, FrostShot, true, e.Hue);
                    break;
                case EnemyArsenal.MortarLauncher:
                    Vector2 target = e.shotTarget;
                    FX.Ring(target.x, target.y, 4f, Enemy.MortarRadius, 0.30f, 4f, e.Hue);
                    FX.Burst(target.x, target.y, 0f, Mathf.PI, 65f, 240f, 16, e.Hue, 0.30f, 1, 2.5f);
                    if (InterceptHostileAttack(origin.x, origin.y, target.x, target.y)) break;
                    HitSoldiersWithMortar(target);
                    if (AL.Hyp(Player.x - target.x, Player.y - target.y) < Enemy.MortarRadius + Player.r &&
                        AL.ShotFraction(target.x, target.y, Player.x, Player.y) == 1f &&
                        !InterceptHostileAttack(target.x, target.y, Player.x, Player.y) && Player.inv <= 0f)
                        Hurt(Mathf.Atan2(Player.y - target.y, Player.x - target.x), 1);
                    break;
            }
        }

        void SpawnWave()
        {
            bool firstOfRun = Wave == 0;
            Wave = firstOfRun ? startWave : Wave + 1; waveDelay = 1.6f; banner = 1.8f; waveRewarded = false;
            if (layoutWave != Wave) ApplyLayout(Wave, true);
            if (firstOfRun) { ShieldUp = true; ShieldHp = shieldMax; shieldLife = shieldDuration; shieldFlash = 1f; lastShieldHit = Now; }   // full shield as the first enemies arrive

            // regular enemies 
            int n = Mathf.Min((Wave < LeaderFirstWave ? 2 : 1) + Wave, 8);   // a few more grunts while there are no leaders
            FortressApproach firstFlank = FortressApproach.North;
            for (int i = 0; i < n; i++)
            {
                if (!TryPickSpawn(out Vector2 pos)) continue;
                bool fast = Wave >= 2 && Random.value < 0.3f;
                Enemy e = NewEnemy();
                e.Init(pos.x, pos.y, fast, AL.Rnd(0f, AL.TAU), ((fast ? 150f : 82f) + Wave * 5f) * enemySpeedScale, Wave - 1 + i);
                if (i == 0)
                {
                    firstFlank = pos.y <= AL.CoreY ? FortressApproach.North : FortressApproach.South;
                    e.approach = firstFlank;
                }
                else if (i == 1)
                    e.approach = firstFlank == FortressApproach.North ? FortressApproach.South : FortressApproach.North;
                Enemies.Add(e);
            }

            // leaders: a different kind every round, tougher every round
            int leaders = Wave < LeaderFirstWave ? 0 : Mathf.Min(3, 1 + (Wave - LeaderFirstWave) / 6);
            leaderLabel = "";
            for (int i = 0; i < leaders; i++)
            {
                int kind = (Wave - LeaderFirstWave + i) % Enemy.KindCount;
                if (!TryPickSpawn(out Vector2 pos)) continue;
                Enemy e = NewEnemy();
                e.InitLeader(pos.x, pos.y, kind, Wave, AL.Rnd(0f, AL.TAU));
                e.speed *= enemySpeedScale;
                Enemies.Add(e);
                leaderLabel += (i > 0 ? " + " : "") + Enemy.KindName(kind);
                leaderHue = e.Hue;
            }
            Sfx.Play(Sfx.Spawn);
        }

        Enemy NewEnemy()
        {
            var go = new GameObject("Enemy");
            go.transform.SetParent(enemiesRoot, false);
            return go.AddComponent<Enemy>();
        }

        bool ClearOfHud(Vector2 p, float margin) =>
            !IsHudExcluded(p) && !IsHudExcluded(p + new Vector2(margin, 0f)) && !IsHudExcluded(p - new Vector2(margin, 0f)) &&
            !IsHudExcluded(p + new Vector2(0f, margin)) && !IsHudExcluded(p - new Vector2(0f, margin));

        bool TryPickSpawn(out Vector2 position)
        {
            float x = 0f, y = 0f; int tries = 0; bool bad;
            do
            {
                x = AL.Rnd(70f, AL.W - 70f); y = AL.Rnd(70f, AL.H - 70f); tries++;
                Vector2 candidate = new Vector2(x, y);
                bad = IsHudExcluded(candidate) || AL.Hyp(x - AL.CoreX, y - AL.CoreY) < 430f || AL.Hyp(x - Player.x, y - Player.y) < 260f
                      || AL.InRect(x, y, 40f) >= 0 || !Nav.Reachable(x, y);
                for (int k = 0; !bad && k < Enemies.Count; k++)
                    if (!Enemies[k].dead && AL.Hyp(Enemies[k].x - x, Enemies[k].y - y) < 80f) bad = true;
            } while (tries < 80 && bad);
            bool found = !bad || Nav.RandomSpot(430f, out x, out y) || Nav.RandomSpot(0f, out x, out y);
            position = new Vector2(x, y);
            return found;
        }

        void UpdateEnemyDash(Enemy e, Vector2 heading, float dt)
        {
            if (e.dashPhase == 0)
            {
                e.attackCooldown = Mathf.Max(0f, e.attackCooldown - dt);
                if (e.attackCooldown > 0f || heading == Vector2.zero) return;
                e.dashDirection = heading.normalized;
                e.dashPhase = 1;
                e.dashT = Enemy.DashWindup;
                Sfx.Play(Sfx.Charge, 0.5f);
                return;
            }

            e.dashT = Mathf.Max(0f, e.dashT - dt);
            if (e.dashT > 0f) return;
            if (e.dashPhase == 1)
            {
                e.dashPhase = 2;
                e.dashT = Enemy.DashDuration;
                Sfx.Play(Sfx.Fire, 0.45f);
            }
            else
            {
                e.dashPhase = 0;
                e.attackCooldown = e.leader ? 3.2f : 4.6f;
            }
        }

        void UpdateEnemies(float dt)
        {
            int alive = 0;
            PlayerShip p = Player;

            for (int i = 0; i < Enemies.Count; i++)
            {
                Enemy e = Enemies[i];
                if (e.dead) continue;
                e.hitFlash = Mathf.Max(0f, e.hitFlash - dt);
                alive++;
                if (e.spawn < 1f)
                {
                    float was = e.spawn;
                    e.spawn = Mathf.Min(1f, e.spawn + dt / (e.leader ? 1.3f : 0.9f));
                    if (was < 0.02f) FX.Ring(e.x, e.y, e.leader ? 140f : 90f, 10f, 0.6f, e.leader ? 4f : 2f, e.Hue);
                    continue;
                }
                if (e.frozen > 0f) { e.frozen -= dt; e.vx = e.vy = 0f; e.shotWindup = 0f; continue; }

                bool charger = e.Arsenal == EnemyArsenal.SpikeLauncher;

                if (e.stun > 0f)
                {
                    e.stun -= dt;
                    float fr = Mathf.Exp(-3f * dt);
                    e.vx *= fr; e.vy *= fr;
                }
                else
                {
                    Vector2 heading = e.dashPhase == 0 ? EnemyHeading(e) : e.dashDirection;
                    if (charger && State == GState.Play) UpdateEnemyDash(e, heading, dt);
                    if (e.dashPhase == 2) heading = e.dashDirection;
                    float dx = heading.x, dy = heading.y;
                    float wob = Mathf.Sin(Now * 2.2f + e.phase) * (e.dashPhase == 2 ? 0f : 0.2f);
                    float ux = dx - dy * wob, uy = dy + dx * wob;
                    float ul = AL.Hyp(ux, uy);
                    if (ul < 1e-4f) ul = 1f;
                    float k3 = Mathf.Min(1f, dt * (e.dashPhase == 2 ? 12f : (e.dashPhase == 1 ? 8f : 3f)));
                    float spd = e.dashPhase == 2 ? e.DashSpeed : e.dashPhase == 1 ? 0f : e.speed;
                    if (e.shotWindup > 0f) spd *= 0.55f;
                    e.vx += (ux / ul * spd - e.vx) * k3;
                    e.vy += (uy / ul * spd - e.vy) * k3;
                }
                Vector2 previous = new Vector2(e.x, e.y);
                e.x += e.vx * dt; e.y += e.vy * dt;

                for (int j = 0; j < Enemies.Count; j++)
                {
                    Enemy o = Enemies[j];
                    if (o == e || o.dead) continue;
                    float ox = e.x - o.x, oy = e.y - o.y, od = AL.Hyp(ox, oy);
                    if (od < 1e-4f) od = 1f;
                    float mn = e.r + o.r + 4f;
                    if (od < mn)
                    {
                        // leaders shove the small fry aside instead of being pushed by them
                        float share = e.leader && !o.leader ? 0.15f : (!e.leader && o.leader ? 0.85f : 0.5f);
                        e.x += ox / od * (mn - od) * share; e.y += oy / od * (mn - od) * share;
                    }
                }
                ShieldCollide(e);
                ResolveActorMove(previous, ref e.x, ref e.y, e.r);

                // goal: the circle at the centre of the castle
                if (State == GState.Play && AL.InCore(e.x, e.y)) { Breach(e); return; }

                if (!charger) UpdateEnemyWeapon(e, dt);
                if (e.dashPhase == 2 && e.stun <= 0f && State == GState.Play)
                {
                    HitSoldiersWithDash(e);
                    if (p.inv <= 0f && AL.Hyp(e.x - p.x, e.y - p.y) < e.r + p.r - 2f)
                        Hurt(Mathf.Atan2(p.y - e.y, p.x - e.x), 1);
                }
            }
            Enemies.RemoveAll(en => en == null || en.dead);

            if (alive == 0 && State == GState.Play)
            {
                if (!waveRewarded && Wave > 0) { waveRewarded = true; WaveCleared(); }
                waveDelay -= dt;
                if (waveDelay <= 0f) SpawnWave();
            }
        }

        static Vector2 EnemyHeading(Enemy e)
        {
            if (e.approach != FortressApproach.Core)
            {
                Vector2 post = Nav.FiringPost(e.approach);
                if (e.postHold > 0f) return Vector2.zero;
                if (AL.Hyp(e.x - post.x, e.y - post.y) <= 14f)
                {
                    e.postHold = 1.6f;
                    return Vector2.zero;
                }
                if (Nav.Dir(e.x, e.y, e.approach, out float flankX, out float flankY))
                    return new Vector2(flankX, flankY);
                e.approach = FortressApproach.Core;
            }

            if (Nav.Dir(e.x, e.y, out float dx, out float dy)) return new Vector2(dx, dy);
            return new Vector2(AL.CoreX - e.x, AL.CoreY - e.y).normalized;
        }
        // =====================================================================================
        //  rounds: moving walls, colour themes, lives
        // =====================================================================================

        /// <summary>Rebuilds the obstacle walls into this wave's shape and recolours the arena.</summary>
        void ApplyLayout(int wave, bool announce)
        {
            layoutWave = wave;
            themeHue = Layouts.Hue(wave);
            layoutName = Layouts.Name(wave);
            Box[] boxes = Layouts.Get(wave);
            AL.SetObstacles(boxes);
            UpdateHudExclusions();

            // remove the previous shapes
            if (obstaclesRoot != null)
                for (int i = obstaclesRoot.childCount - 1; i >= 0; i--)
                {
                    GameObject old = obstaclesRoot.GetChild(i).gameObject;
                    old.SetActive(false);
                    Kill(old);
                }
            obstacleSrs.Clear();
            ReleaseObstacleSprites();

            for (int k = 0; k < boxes.Length && obstaclesRoot != null; k++)
            {
                Box box = boxes[k];
                var wall = new GameObject("Obstacle " + (k + 1));
                if (!Application.isPlaying) wall.hideFlags = HideFlags.DontSave;
                wall.transform.SetParent(obstaclesRoot, false);
                wall.transform.localPosition = AL.P(box.x + box.w * 0.5f, box.y + box.h * 0.5f);
                wall.AddComponent<BoxCollider2D>().size = new Vector2(box.w * AL.U, box.h * AL.U);
                if (announce && Application.isPlaying)
                    FX.Ring(box.x + box.w * 0.5f, box.y + box.h * 0.5f, 6f, Mathf.Max(box.w, box.h) * 0.8f + 20f, 0.5f, 2f, themeHue);
            }

            // walls that touch are painted together
            obstacleLamps.Clear();
            var groups = obstaclesRoot != null ? TouchingWalls(boxes) : new List<List<float[]>>();
            for (int k = 0; k < groups.Count; k++)
            {
                Sprite sprite = Gfx.MakeObstacle(groups[k], themeHue, out RampartPainter.Art art);
                obstacleSprites.Add(sprite);
                foreach (float[] lamp in art.Lamps) obstacleLamps.Add(new Vector2(lamp[0], lamp[1]));

                var visual = new GameObject("Obstacle Art " + (k + 1));
                if (!Application.isPlaying) visual.hideFlags = HideFlags.DontSave;
                visual.transform.SetParent(obstaclesRoot, false);
                visual.transform.localPosition = AL.P(art.Left + art.Width * 0.5f / RampartPainter.Scale,
                    art.Top + art.Height * 0.5f / RampartPainter.Scale);
                var renderer = visual.AddComponent<SpriteRenderer>();
                renderer.sprite = sprite; renderer.sharedMaterial = Gfx.Alpha; renderer.sortingOrder = 25;
                obstacleSrs.Add(renderer);
            }

            // theme: floor wash + tinted boundary walls
            if (floorTintSr != null) floorTintSr.color = AL.Hsl(themeHue, 1f, 0.55f, 0.035f);
            Color tint = Color.Lerp(Color.white, AL.Hsl(themeHue, 1f, 0.78f), 0.55f);
            for (int i = 0; i < boundaryBodies.Count; i++) if (boundaryBodies[i] != null) boundaryBodies[i].color = tint;

            if (announce && Application.isPlaying)
            {
                // old shots would be stuck inside the new walls; the player is nudged clear of them
                for (int i = 0; i < Bolts.Count; i++) if (Bolts[i] != null) Destroy(Bolts[i].gameObject);
                Bolts.Clear();
                ResolveActorMove(new Vector2(Player.x, Player.y), ref Player.x, ref Player.y, Player.r);
                layoutFade = 0f;
                for (int i = 0; i < obstacleSrs.Count; i++) { Color c = obstacleSrs[i].color; c.a = 0f; obstacleSrs[i].color = c; }
                AddScreenShake(2f, 0.25f);
                Sfx.Play(Sfx.Wall, 0.7f);
            }
            else layoutFade = 1f;

            if (Application.isPlaying) Nav.Build(IsHudExcluded);
        }

        static List<List<float[]>> TouchingWalls(Box[] boxes)
        {
            var groups = new List<List<float[]>>();
            foreach (Box box in boxes)
            {
                var merged = new List<float[]> { new[] { box.x, box.y, box.w, box.h } };
                for (int i = groups.Count - 1; i >= 0; i--)
                {
                    bool touches = groups[i].Exists(o => box.x <= o[0] + o[2] && o[0] <= box.x + box.w &&
                        box.y <= o[1] + o[3] && o[1] <= box.y + box.h);
                    if (!touches) continue;
                    merged.AddRange(groups[i]);
                    groups.RemoveAt(i);
                }
                groups.Add(merged);
            }
            return groups;
        }

        /// <summary>Every cleared wave restores one life, up to maxLives.</summary>
        void WaveCleared()
        {
            if (Player.hp < maxLives)
            {
                Player.hp++;
                FX.PopText(Player.x, Player.y - 52f, "+1 LIFE", 130f);
                FX.Ring(Player.x, Player.y, 10f, 120f, 0.5f, 3f, 130f);
                FX.Burst(Player.x, Player.y, 0f, Mathf.PI, 60f, 320f, 22, 130f, 0.6f, 1, 2f, 2.8f);
                Sfx.Play(Sfx.Spawn);
            }
            else FX.PopText(Player.x, Player.y - 52f, "WAVE CLEAR", 190f);
        }
        void Hurt(float angle, int damage)
        {
            PlayerShip p = Player;
            p.hp = Mathf.Max(0, p.hp - damage); p.inv = 1.5f;
            float a = angle;
            p.vx = Mathf.Cos(a) * 520f; p.vy = Mathf.Sin(a) * 520f;
            AddScreenShake(4f, 0.22f, a);
            Flash = 0.4f; FlashHue = 345f; Combo = 0; comboT = 0f;
            FX.Burst(p.x, p.y, a, 1.2f, 100f, 420f, 24, 350f, 0.6f, 1, 2.2f);
            FX.Ring(p.x, p.y, 4f, 100f, 0.35f, 3f, 350f);
            Sfx.Play(Sfx.Hurt);
            if (p.hp <= 0)
            {
                EndRun("HULL BREACH");
                FX.Ring(p.x, p.y, 0f, 320f, 0.7f, 0f, 190f, true);
                FX.Ring(p.x, p.y, 8f, 300f, 0.8f, 4f, 190f);
                FX.Burst(p.x, p.y, 0f, Mathf.PI, 80f, 700f, 80, 190f, 1.1f, 1, 2.6f);
                AddScreenShake(6f, 0.29f, a);
                Hitstop = 0.09f; Ts = 0.25f;
            }
        }

        /// <summary>An enemy reached the core circle: the run is lost.</summary>
        void Breach(Enemy e)
        {
            EndRun("CORE BREACHED");
            breached = true;
            FX.Ring(AL.CoreX, AL.CoreY, 0f, 360f, 0.8f, 0f, 350f, true);
            FX.Ring(AL.CoreX, AL.CoreY, 10f, 340f, 0.9f, 5f, 350f);
            FX.Ring(e.x, e.y, 4f, 160f, 0.5f, 3f, e.Hue);
            FX.Burst(AL.CoreX, AL.CoreY, 0f, Mathf.PI, 80f, 800f, 90, 350f, 1.2f, 1, 2.6f);
            FX.Burst(e.x, e.y, 0f, Mathf.PI, 60f, 500f, 40, e.Hue, 0.9f, 1, 2.4f);
            AddScreenShake(7f, 0.32f, Mathf.Atan2(AL.CoreY - e.y, AL.CoreX - e.x));
            Flash = 0.7f; FlashHue = 350f; Hitstop = 0.12f; Ts = 0.2f;
            Sfx.Play(Sfx.Hurt);
            Sfx.Play(Sfx.Kill);
        }

        void EndRun(string reason)
        {
            State = GState.Over; overT = 0f; overReason = reason;
            choosingGate = deploymentClick = false;
            St = FireState.Idle;
            for (int i = 0; i < Bolts.Count; i++) Destroy(Bolts[i].gameObject);
            Bolts.Clear();
        }
    }
}
