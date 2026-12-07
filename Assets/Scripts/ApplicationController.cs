using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// THE GAME STATE HUB (§2.7: game state belongs here, nowhere else).
///
/// Owns:
///   - the UI (instantiated from the UI prefab once at boot — §2.5 scene independence),
///   - the ObjectPool + its data asset (PoolSpaceObjects),
///   - the wave pipeline (EnemyWavePlayer + WaveManager, plain C# classes — §2.4),
///   - lives / bombs / score / pause state / game-over flow,
///   - ALL audio routing (it forwards player/enemy events to AudioController —
///     gameplay classes never touch audio themselves, §2.7),
///   - the bomb rule (a screen-clear RULE, not a GameObject).
///
/// Everything arrives through EVENTS (subscribed in Init/StartNewGame and
/// unsubscribed with exact symmetry in OnDestroy — §2.7 event discipline).
/// Nothing here depends on scene content: every object comes from Resources or
/// the pool (§2.5), so the game boots error-free from ANY scene.
/// </summary>
public class ApplicationController : SingletonMono<ApplicationController>
{
    // ---- Game rules as constants (ExtraLife/BombPickup read these) ----

    /// <summary>Rule: lives cap at 5 (spec). ExtraLife clamps against this.</summary>
    public const int MaxLives = 5;

    /// <summary>Rule: bombs cap at 5. BombPickup clamps against this.</summary>
    public const int MaxBombs = 5;

    private const int StartLives = 3;
    private const int StartBombs = 2;
    private const int PointsPerExtraLife = 10000; // +1 life per 10k points (capped)

    private const int BombDamageVsEnemy = 250;   // boss (800 HP) survives one bomb: fair
    private const float RespawnDelay = 1f;
    private const float RespawnInvulnerability = 1.5f;

    // ---- Subsystem references (resolved once — §2.6) ----

    /// <summary>The one pool for every SpaceObject in the game.</summary>
    public ObjectPool ObjectPool { get; private set; }

    /// <summary>The UI hub (created from the UI prefab at boot).</summary>
    public UIController Ui { get; private set; }

    /// <summary>The pooled player ship. Spawned/respawned through pool Get.</summary>
    public PlayerController Player { get; private set; }

    /// <summary>The pool config asset — read by UiViewDifficulty to build spawn weights.</summary>
    public SOPoolSpaceObjects PoolSpaceObjects => poolConfig;

    private SOPoolSpaceObjects poolConfig;

    /// <summary>The ship prefab asset (pool key for every ship spawn — §2.6).</summary>
    private GameObject playerPrefab;

    private EnemyWavePlayer wavePlayer;
    private WaveManager waveManager;
    private Camera mainCamera;

    // ---- Color identity conventions (PoolSpaceObjects.asset rows) ----

    /// <summary>Asset GUIDs of the two prefabs boot loads directly. They live under
    /// Assets/Prefabs/Resources/, which is NOT Unity's special Resources folder —
    /// Assets/Resources/ holds only PoolSpaceObjects.asset, so path-based loading was
    /// wrong and silently failed (see Init). GUIDs resolve from any folder (§2.5: no
    /// path assumptions); the values come from the .meta files of those prefabs.</summary>
    private const string PrefabUiGuid = "ef54091aace66dc47a8a79a7e0e8fec7";
    private const string PrefabPlayersShipGuid = "a2813b9ee8905db4783f2b043a434ff9";

    /// <summary>Loads a prefab asset by GUID. Editor-only path: AssetDatabase works
    /// in the editor and is stripped from builds (UNITY_EDITOR), where assets must be
    /// shipped through a real Resources folder or addressables — documented here so
    /// the build step knows (§2.8). Returns null with a clear error if the GUID is
    /// gone, instead of failing later with a mystery.</summary>
    private static GameObject LoadPrefabByGuid(string guid)
    {
#if UNITY_EDITOR
        string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
        if (string.IsNullOrEmpty(path))
        {
            Debug.LogError("[ApplicationController] No asset with GUID " + guid + " — was it deleted?");
            return null;
        }
        return UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);
#else
        // Fallback for builds: only Assets/Resources/ is addressable by name there.
        // Boot passes the UI or PlayersShip GUID; map each to its load name so a
        // build still finds it once the prefab is moved into a real Resources folder.
        string loadName = guid == PrefabUiGuid ? "UI" : "PlayersShip";
        return Resources.Load<GameObject>(loadName);
#endif
    }

    private readonly Color32 bossColorID = new Color32(255, 215, 0, 255);         // gold
    private readonly Color32 explosionColorID = new Color32(255, 69, 0, 255);     // orangeRed
    private readonly Color32 pickupSparkColorID = new Color32(173, 255, 47, 255); // greenYellow
    /// <summary>Weapon-pickup pool key: RGBA of the MG pickup row in PoolSpaceObjects
    /// (0,229,0). The drop picks a RANDOM weapon-pickup prefab from that asset (§2.8
    /// data-driven); cyan was never registered as a pool row, which made every weapon
    /// drop log "No prefab registered for color".</summary>
    private readonly Color32 weaponPickupColorID = new Color32(0, 229, 0, 255);   // MG-pickup green (pool key)
    private readonly Color32 extraLifeColorID = new Color32(255, 105, 180, 255);  // hotPink
    private readonly Color32 bombPickupColorID = new Color32(255, 140, 0, 255);   // darkOrange

    // ---- Weapon shoot-pitch flavor (same clip, different pitch per weapon) ----

    private const float PitchMachineGun = 1.0f;
    private const float PitchLaser = 0.75f;
    private const float PitchSpread = 1.15f;

    // ---- Game state ----

    /// <summary>Total score across lives (score is NOT lost on death).</summary>
    public long TotalScore { get; private set; }

    /// <summary>Lives remaining (displayed by the HUD).</summary>
    public int Lives { get; private set; }

    /// <summary>Bomb charges remaining.</summary>
    public int Bombs { get; private set; }

    /// <summary>The lap counter from WaveManager (HUD "wave group" display).</summary>
    public int CurrentLap => waveManager?.CurrentLap ?? 0;

    /// <summary>Fallback camera for the spawn helpers when no scene camera existed at
    /// boot (§2.5 — the game must start error-free from ANY scene, even one without a
    /// MainTag camera). Created once and parented to this hub, never "found" per frame.</summary>
    private Camera FallbackCamera
    {
        get
        {
            if (fallbackCamera == null)
            {
                GameObject go = new GameObject("GameCamera");
                go.transform.SetParent(transform);
                fallbackCamera = go.AddComponent<Camera>();
                fallbackCamera.orthographic = true;
                // FIXED 2026-12-07 round 6: authored cameras run ortho size 15; a fallback at
                // 5 would compute spawn/despawn lines against a different view than the game.
                fallbackCamera.orthographicSize = 15f;
                fallbackCamera.clearFlags = CameraClearFlags.SolidColor;
                // Round 7: authored scene cameras now sit at z=-30 so the UI canvas (plane
                // distance 20 in front of its camera) lands at world z=-10, BEHIND the
                // gameplay plane z=0. A fallback camera must match, or spawn/despawn math and
                // sprite draw order differ between a scene with a camera and one without (§2.5).
                fallbackCamera.transform.position = new Vector3(0f, 0f, -30f);
            }
            return fallbackCamera;
        }
    }

    private Camera fallbackCamera;

    // NOTE 2026-12-01: the old `initialized` bool was removed here on purpose — see
    // Init(). isPlaying/isPaused stay because StartNewGame() resets them explicitly,
    // so no stale value can survive into a new run even with play-mode domain reload
    // DISABLED (EditorSettings.asset), where serialized instance fields persist.
    private bool isPlaying;
    private bool isPaused;
    private float scoreLifeThreshold = PointsPerExtraLife;
    /// <summary>Pool color keys of every WeaponPickup row in PoolSpaceObjects,
    /// collected once during Init (§2.6). The drop roll picks one at random.</summary>
    private readonly List<Color32> weaponPickupKeys = new List<Color32>();
    private readonly List<Enemy> subscribedEnemies = new List<Enemy>();
    private readonly List<BossEnemy> subscribedBosses = new List<BossEnemy>();
    private readonly List<PlayerController> playerEventSubscriptions = new List<PlayerController>();

    /// <summary>True while HandlePlayerDied is mid-ritual. Unity raises the collision hook from BOTH
    /// OnTriggerEnter2D and OnCollisionEnter2D, so one crash can report twice; this flag ignores the
    /// duplicate WITHOUT suppressing a genuine later death (round 10: gating on IsAlive instead left the
    /// ship permanently unkillable). Cleared at every exit of the ritual and by EndRun (§2.7 state).</summary>
    private bool deathInFlight;

    /// <summary>
    /// Boot hook: Unity calls this before the first scene's Awake, in EVERY
    /// build mode and from ANY scene (§2.5). CurrentSafe finds the hub if the
    /// scene already has one; Instance creates it otherwise (with DontDestroyOnLoad),
    /// then Init() wires everything.
    ///
    /// FIXED 2026-12-01 ("only the FIRST Play after a fresh Unity launch works"):
    /// boot used CurrentSafe ?? Instance, and BOTH refused to run whenever the
    /// singleton quit flag was set — so one stale flag meant "Boot skipped" and no
    /// UI at all on every repeat Play. SingletonMono's guard is now raise-site-safe
    /// (only OnApplicationQuit raises it; editor teardowns never do), but boot ALSO
    /// ignores the safe accessor entirely: OnInit is Unity telling us a fresh
    /// session just started, so Instance is the only correct question to ask here.
    /// The null branch survives purely for a real quit race in builds.
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void OnInit()
    {
        ApplicationController hub = Instance;
        if (hub == null)
        {
            Debug.LogWarning("[ApplicationController] Boot skipped: application is quitting.");
            return;
        }

        hub.Init(force: true); // boot always re-runs even with a stale serialized Ui (§round 6b)
    }

    /// <summary>Boot sweep: destroy every OTHER ApplicationController root (and its UI)
    /// that survived a Play-session transition as DontDestroyOnLoad. With play-mode domain
    /// reload disabled the singleton cache clears at session end, so each session gets a
    /// fresh hub — and any DDOL survivor of an older session keeps its instantiated UI
    /// canvas alive alongside → "two UIs competing in the scene", HUD rendered outside the
    /// view. Runs BEFORE this hub instantiates anything (§2.7: exactly one owner).
    /// FIXED 2026-12-07 round 6b (verifier): FindObjectsByType can hand out a wrapper whose
    /// native side is already destroyed during teardown — calling methods on it throws, and
    /// GetComponentInParent walks destroyed ancestors. Guard with the Unity == operator
    /// first (§2.3 type-based ownership, never tags).
    /// FIXED 2026-12-07 round 6b (self-caught while tracing Main.unity): Main authors an
    /// ApplicationController GameObject, and SingletonMono hands boot the FIRST live match —
    /// possibly that scene object with stale serialized fields, while a fresh DDOL hub from
    /// the previous session still rides along as `this`. The sweep must therefore never
    /// destroy the hub WE are initializing: identity is decided by the live singleton cache
    /// (SingletonMono.CurrentSafe), not by `this` alone.</summary>
    private void SweepStaleHubsAndUi()
    {
        ApplicationController bootHub = SingletonMono<ApplicationController>.CurrentSafe;
        ApplicationController[] hubs = FindObjectsByType<ApplicationController>();
        foreach (ApplicationController other in hubs)
        {
            if (other == null || other == this || other == bootHub) continue; // only foreign survivors
            Destroy(other.gameObject); // its UI, pool node and views ride along
        }

        // UI canvases instantiated by a destroyed hub are children of that hub, but an old
        // UI root could sit at scene top level too: destroy any UIController not owned by
        // THIS hub. Lifecycle event, never per frame (§2.6).
        UIController[] canvases = FindObjectsByType<UIController>();
        foreach (UIController canvas in canvases)
        {
            if (canvas == null || canvas == Ui) continue;
            // FIXED 2026-12-07 round 7: an old hub can survive DontDestroyOnLoad with its UI
            // canvas parented UNDER it, so "is this canvas mine?" by walking parents always
            // answered no and nothing was removed — two canvases kept competing. Ownership is
            // decided by the root transform: everything boot instantiates lives at scene top
            // level; a child of a hub belongs to that (foreign) hub.
            if (canvas.transform.parent != null) continue; // belongs to some other object
            Destroy(canvas.gameObject);
        }
    }

    /// <summary>After the sweep, guarantee exactly ONE UIController in the scene: ours.
    /// Catches an orphan canvas Unity left behind when its hub GameObject was torn down —
    /// such an orphan has NO parent, because its hub is gone.
    /// FIXED 2026-12-07 round 7 (verifier pass): this used to destroy EVERY UIController that
    /// was not ours, including canvases parented under a foreign hub — which contradicted the
    /// sweep above and also deleted a hand-placed UI prefab instance that a scene author left
    /// in. Ownership stays "top level = boot's canvas or an orphan"; a child of another object
    /// is that object's business (§2.7).</summary>
    private void EnsureSingleUiCanvas()
    {
        UIController[] canvases = FindObjectsByType<UIController>();
        foreach (UIController canvas in canvases)
        {
            if (canvas == null || canvas == Ui) continue;
            if (canvas.transform.parent != null) continue; // owned by whatever parents it
            Destroy(canvas.gameObject);
        }
    }

    /// <summary>
    /// One-time boot: UI + pool + player + audio + input, then show the main
    /// menu. Called once by OnInit (guarded against double-boot).
    /// </summary>
    public void Init(bool force = false)
    {
        // NOT a bool field guard: this hub lives as a plain scene GameObject, and
        // with play-mode DOMAIN RELOAD DISABLED (EditorSettings.asset) serialized
        // instance fields survive Play sessions — a leftover "already initialized"
        // would silently skip boot on the next Play (no UI past the menu, zero
        // errors). The real once-per-session guard is SingletonMono: Instance hands
        // out ONE live hub per session and OnInit fires exactly once per session.
        // FIXED 2026-12-07 round 6b (verifier): if a scene ever authors its own
        // ApplicationController GameObject, it wakes with a STALE Ui reference from the
        // last session and boot would skip itself — subscriptions dead, sweep skipped.
        // OnInit passes force:true: boot always re-runs; the guard only protects against
        // a manual double Init() call.
        if (!force && Ui != null) return; // boot already ran for this hub instance

        // FIXED 2026-12-07 round 6 ("two UIs competing in the scene"): with domain reload
        // disabled, SingletonMono clears its static cache when Play ENDS, so each session
        // gets a NEW hub — but a DontDestroyOnLoad hub from a PREVIOUS session survives the
        // transition and keeps its instantiated UI canvas alive. Two hubs → two canvases →
        // competing menus, HUDs rendered outside the view, doubled buttons. Boot sweeps the
        // survivors FIRST: only this session's hub may own UI (§2.7 — one owner).
        SweepStaleHubsAndUi();
        EnsureSingleUiCanvas();

        // Session hygiene for the play-mode setup of THIS project: domain reload is
        // DISABLED (EditorSettings.asset), so statics and Time.timeScale survive
        // between Play sessions. A previous session paused with timeScale 0 would
        // boot this one frozen — movement, Awaitable waits and despawns are all
        // scaled (§play-mode). Restoring here costs nothing in builds.
        Time.timeScale = 1f;

        // --- UI: instantiate the UI prefab (§2.8 — nothing hand-placed in scene).
        // FIXED 2026-12-07 ("No prefab registered for color RGBA(255,69,0…)" + no UI
        // on repeat Play): Resources.Load was looking up "UI"/"PlayersShip", but those
        // prefabs live in Assets/Prefabs/Resources/ — a NORMAL folder that Unity only
        // exposes by GUID. The asset reference resolves (GUIDs work anywhere), so
        // registration silently skipped every row whose prefab could not be loaded,
        // and the downstream symptom was exactly this missing-color spam. Load by
        // GUID now: correct regardless of folder layout (§2.5 — no path assumptions).
        GameObject uiPrefab = LoadPrefabByGuid(PrefabUiGuid);
        if (uiPrefab != null)
        {
            Ui = Instantiate(uiPrefab).GetComponent<UIController>();
            Ui.Init();

            // FIXED 2026-12-07 round 7 ("the HUD prefab looks right but the game shows it in
            // the bottom-left corner"): our canvas instantiates at world (0,0,0) — the same
            // spot as the gameplay plane. A Screen Space - Camera canvas is NOT drawn at its
            // own transform; Unity places it in front of the assigned camera at PlaneDistance.
            // With no camera assigned uGUI falls back to "the first enabled camera", which can
            // be any decorative camera — so the whole UI landed outside the visible play area.
            // Assigning Camera.main (a one-time Find, boot only §2.6) pins it to the gameplay
            // camera; PlaneDistance must be BIGGER than the distance from the camera to the
            // gameplay plane z=0, otherwise sprites at z=0 draw OVER the UI: with the scenes'
            // camera at z=-30, distance 20 would have parked the canvas at z=-10 — behind every
            // enemy and starfield. 35 puts it at z=5, in front of gameplay, like an overlay.
            Canvas uiCanvas = Ui.GetComponent<Canvas>();
            if (uiCanvas != null && uiCanvas.renderMode == RenderMode.ScreenSpaceCamera)
            {
                uiCanvas.planeDistance = UiPlaneDistance;
                BindUiCamera(); // assigns now if the scene camera already exists, else next frame
            }
        }
        else
        {
            Debug.LogError("[ApplicationController] 'UI' prefab not found in Resources — no UI will show.");
        }

        // --- EventSystem: buttons need one, and §2.5 forbids depending on a scene
        // object for FUNCTIONAL parts (map.unity has none). Boot creates it if the
        // current scene forgot one; existing scene EventSystems are left alone.
        // The New Input System package is installed, so its UI module is used —
        // legacy input would throw MissingComponentException on AddComponent.
        //
        // FIXED 2026-12-07 ("There are 2 event systems in the scene", spammed every
        // frame): this hub survives scene loads (SingletonMono marks it
        // DontDestroyOnLoad) and so do everything IT instantiates — UI included. On
        // a scene transition the OLD boot-created EventSystem rode along while the
        // NEW scene brought its own, and uGUI's EventSystem.Update logs once per
        // frame from then on. The fix is ownership: keep exactly ONE EventSystem
        // component alive at all times (the field remembers ours), and adopt any
        // foreign one instead of creating a second — see EnsureEventSystem().
        // Init calls it directly (boot happens before scene objects exist, so the
        // direct call creates ours); OnEnable defers its pass to the next frame so
        // the scene's own EventSystem is visible to FindObjectsByType by then. ---
        EnsureEventSystem();

        // --- Pool: load the data asset and register every row (§2.8 — data-driven) ---
        ObjectPool = new ObjectPool();
        // One Hierarchy node parks every pooled instance (active or recycled), so the
        // scene root stays clean and inactive clones cannot be enabled by accident.
        GameObject poolRoot = new GameObject("PooledObjects");
        poolRoot.transform.SetParent(transform);
        ObjectPool.Container = poolRoot.transform;
        poolConfig = Resources.Load<SOPoolSpaceObjects>("PoolSpaceObjects");
        if (poolConfig == null)
        {
            Debug.LogError("[ApplicationController] 'PoolSpaceObjects' asset not found in Resources. " +
                "Nothing will spawn — create it: Create → Game → Pool Space Objects.");
        }
        else
        {
            foreach (PoolEntry entry in poolConfig.PoolObjects)
            {
                if (entry.prefab == null)
                {
                    // Named error, not a silent skip: a null here means Unity could not
                    // load the prefab the asset points at, and every later lookup of
                    // this row's color would fail downstream with a generic message.
                    Debug.LogError("[ApplicationController] Pool row " + RowColorText(entry) +
                        " resolved to a NULL prefab — Unity failed to load it. " +
                        "Reimport the prefab (Right Click → Reimport) or restart Unity; lookups of this color fail until then.");
                    continue;
                }
                ObjectPool.Register(entry.prefab, entry.initialSize, entry.colorID);

                // Weapon-drop keys: rows whose prefab is a weapon pickup (§2.8).
                if (entry.prefab.GetComponent<WeaponPickup>() != null)
                {
                    weaponPickupKeys.Add(entry.colorID);
                }
            }
        }

        // --- Player prefab: pool key for every ship spawn (§2.6 resolved once) ---
        playerPrefab = LoadPrefabByGuid(PrefabPlayersShipGuid);
        if (playerPrefab == null)
        {
            Debug.LogError("[ApplicationController] 'PlayersShip' prefab not found in Resources — no ship will spawn.");
        }

        // --- Wave pipeline: plain-C# classes fed by the pool (§2.4) ---
        mainCamera = Camera.main; // once (§2.6)
        if (poolConfig != null) BuildWavePipeline(); // camera resolved inside (scene or fallback, §2.5)
        // --- Player events: subscribed per-instance in the spawn paths (the
        // ship is pooled, so each instance subscribes once when it enters play).

        // --- Input events (InputController owns the device, we own the state).
        // Instance creates the singleton GameObject here (§2.1 — the named hub);
        // Current would never auto-create, so boot must use Instance. ---
        InputController input = InputController.Instance;
        input.OnPausePressed += HandlePausePressed;
        input.OnBombPressed += HandleBombPressed;

        // --- Menu state: HUD hidden behind the menu, menu music on. Boot shows
        // the main menu through the UI API (§2.7 — the hub drives views). ---
        UiViewHud.Instance?.Hide();
        Ui?.ShowUiView<UiViewMainMenu>()?.Show();
        AudioController.Instance.PlayTrack("MenuIntro");
    }

    /// <summary>Human-readable identity of a pool row for boot diagnostics: the
    /// prefab's asset name when Unity resolved it, else its color key (a PoolEntry
    /// is a plain [Serializable] class — no name field of its own).</summary>
    private static string RowColorText(PoolEntry entry)
    {
        return entry.prefab != null ? "'" + entry.prefab.name + "'" : "color " + entry.colorID;
    }

    /// <summary>
    /// Re-derives the pool's registrations and our cached keys from the DATA ASSET —
    /// the single source of truth (§2.8) — instead of trusting boot-time object copies.
    /// FIXED 2026-12-07 (Start logged "Prefab 'PlayersShip' is NOT registered" and the
    /// wave task threw "needs … at least one spawn type"): pool keys are prefab GameObject
    /// INSTANCES. With play-mode domain reload disabled, an asset reimport between boot
    /// and Start swaps Unity's in-memory asset object, so our cached playerPrefab — and
    /// every row instance the difficulty view read — no longer matches what Register()
    /// put in the dictionary at boot. Reload the config, re-register rows whose instance
    /// is missing, then adopt the LIVE instances as our keys (§2.6: this runs once per
    /// Start, never per frame). Cheap: 24 rows, and only truly foreign ones instantiate.
    /// </summary>
    private void ReconcilePoolKeys()
    {
        if (ObjectPool == null) return;

        SOPoolSpaceObjects fresh = Resources.Load<SOPoolSpaceObjects>("PoolSpaceObjects");
        if (fresh == null) return; // keep whatever we had; Init already logged this
        poolConfig = fresh;

        // Re-derive the drop keys too: they were collected at boot from the OLD asset
        // copy, and a stale key would make every weapon drop log "No prefab registered".
        weaponPickupKeys.Clear();

        foreach (PoolEntry entry in poolConfig.PoolObjects)
        {
            if (entry.prefab == null) continue;

            // Register only rows that are genuinely foreign to the pool: a fresh
            // instance means the asset object was swapped since boot, so the old
            // registration is dead. Already-registered rows are a no-op here — the
            // duplicate warning in Register() would otherwise fire 24 times per Start.
            if (!ObjectPool.IsRegistered(entry.prefab))
            {
                ObjectPool.Register(entry.prefab, entry.initialSize, entry.colorID);
            }

            if (entry.prefab.GetComponent<WeaponPickup>() != null)
            {
                weaponPickupKeys.Add(entry.colorID); // same collection as Init (§2.8 data-driven)
            }

            if (playerPrefab != null && entry.prefab.name == playerPrefab.name)
            {
                playerPrefab = entry.prefab; // adopt the instance the pool actually holds
            }
        }
    }

    /// <summary>The EventSystem this hub made or adopted — the one it owns (§2.7:
    /// ApplicationController owns runtime infrastructure, not scenes).</summary>
    private UnityEngine.EventSystems.EventSystem ownedEventSystem;

    /// <summary>True while our deferred reconciliation pass is queued (or running).
    /// Prevents a second coroutine racing the first when OnEnable fires twice.</summary>
    private bool reconcileQueued;

    /// <summary>Frame number of the last completed reconciliation. The guard below
    /// exists because Unity 6 scene transitions fire OnDisable/OnEnable on DDOL
    /// objects TWICE per load — once for the departing scene, once for the incoming
    /// one (verified in this project by the play-test of 2026-12-07). Two deferred
    /// passes would run on two different frames; the second would create a fresh
    /// EventSystem right next to the scene's authored one → per-frame warning spam.
    /// Reconciling only once per frame makes the double enable harmless.</summary>
    private int lastReconcileFrame = -1;

    /// <summary>
    /// Runs on boot AND after every scene load (Unity enables the hub anew in each
    /// scene — twice per transition in Unity 6, see lastReconcileFrame). That is
    /// exactly when EventSystem ownership can change — our survivor was destroyed
    /// with the old scene, or the new scene shipped its own — so this is where
    /// EnsureEventSystem re-establishes "exactly one" (§2.6: lifecycle event, never
    /// per-frame polling).
    /// FIXED 2026-12-07 (the warning kept spamming even after adoption was added):
    /// OnEnable runs BEFORE the new scene's own EventSystem exists — Unity enables
    /// DontDestroyOnLoad objects first during scene activation. So at boot and on
    /// every transition we created ours while nothing foreign existed yet, then the
    /// scene's authored EventSystem woke up alongside it → "There are 2 event systems
    /// in the scene" once per frame (editor-only check in uGUI's EventSystem.Update).
    /// The ownership rule itself is right; only its timing was wrong. Start a
    /// deferred pass on the NEXT frame, when the whole new scene is awake and
    /// FindObjectsByType can honestly answer "who exists?".
    /// FIXED 2026-12-07 round 4 (still spamming IN-GAME): reconcile now runs ONLY while
    /// the menu shows. During a run there must be exactly ONE EventSystem and we own it;
    /// re-checking mid-run could adopt a scene object and orphan ours, leaving uGUI's
    /// static `current` pointing at a disabled corpse (dead buttons + spam). The pass
    /// still repairs a STALE owned reference mid-run: if the keeper died with some scene,
    /// adopt whatever exists now — never leave `current` on a corpse.
    /// </summary>
    private void OnEnable()
    {
        QueueEventSystemReconcile();
    }

    /// <summary>Queue ONE deferred ownership pass (queued flag + one-per-frame guard). Every path
    /// that can change EventSystem ownership goes through here: scene load, and a run starting or
    /// ending — Game Over hands the menu back to clicks, which is exactly when a second system left
    /// over from boot starts warning (§2.6 lifecycle event, never per-frame polling).</summary>
    private void QueueEventSystemReconcile()
    {
        if (reconcileQueued) return; // one pass at a time
        reconcileQueued = true;
        StartCoroutine(ReconcileEventSystemNextFrame());
    }

    /// <summary>One-shot reconciliation pass: wait a frame so every object of the
    /// freshly loaded scene (including its authored EventSystem) is awake, then
    /// enforce exactly-one — menu state only (see OnEnable round-4 note). Not a
    /// per-frame poll (§2.6 — it ends after one yield).</summary>
    private System.Collections.IEnumerator ReconcileEventSystemNextFrame()
    {
        yield return null;
        reconcileQueued = false;

        // Screen Space - Camera canvases need their camera pinned to the GAMEPLAY camera
        // (see Init round 7). One-time lazy bind, not a per-frame poll (§2.6): it ends after
        // this pass once Camera.main exists — boot can run before the scene camera wakes.
        BindUiCamera();

        // Skip if a pass already ran THIS frame (see lastReconcileFrame): the scene's
        // own EventSystem may have been adopted microseconds ago by the sibling pass.
        if (lastReconcileFrame == Time.frameCount) yield break;
        lastReconcileFrame = Time.frameCount;

        // FIXED 2026-12-07 round 8 ("There are 2 event systems in the scene" STILL spamming
        // during a run): Main.unity authors its own EventSystem and this hub lives in
        // DontDestroyOnLoad, so boot created OURS before that scene object woke up. The mid-run
        // branch only repaired a DEAD owned reference — ours was alive, so the authored one stayed
        // beside it forever and uGUI warned once per frame. Ownership is now settled on EVERY
        // pass: exactly one keeper survives no matter when it appeared (§2.7 — one owner).
        if (isPlaying)
        {
            // Mid-run: ours is THE keeper unless it died with a scene — then adopt the
            // single survivor and re-point uGUI's static current at it. No adoption of
            // fresh scene objects while ours is alive (§2.7: ownership stays here).
            if (ownedEventSystem == null)
            {
                UnityEngine.EventSystems.EventSystem[] live =
                    UnityEngine.EventSystems.EventSystem.FindObjectsByType<UnityEngine.EventSystems.EventSystem>();
                if (live.Length > 0)
                {
                    // FIXED 2026-12-07 round 6: adopt the scene-AUTHORED survivor when one
                    // exists (name "EventSystem"), never an arbitrary index — live[0] could
                    // be a leftover boot-created clone and leave the authored one destroyed.
                    int adopt = 0;
                    for (int i = 0; i < live.Length; i++)
                    {
                        if (live[i].gameObject.name == "EventSystem") { adopt = i; break; }
                    }
                    ownedEventSystem = live[adopt];
                    UnityEngine.EventSystems.EventSystem.current = ownedEventSystem;
                    for (int i = 0; i < live.Length; i++)
                    {
                        if (i == adopt) continue;
                        // Deactivate NOW → unregisters from uGUI's static list this frame;
                        // Destroy lands next frame (never during EventSystem.Update).
                        live[i].gameObject.SetActive(false);
                        UnityEngine.Object.Destroy(live[i].gameObject);
                    }
                }
            }

            // Round 8: ours alive but a SECOND system exists (the scene's authored one, which
            // woke up after boot) → the authored object wins and ours is removed. Same deferred
            // destruction rule as EnsureEventSystem; then re-gate so the survivor is active in
            // the menu/pause/game-over states.
            if (ownedEventSystem != null)
            {
                UnityEngine.EventSystems.EventSystem[] live =
                    UnityEngine.EventSystems.EventSystem.FindObjectsByType<UnityEngine.EventSystems.EventSystem>();
                int authored = -1;
                for (int i = 0; i < live.Length; i++)
                {
                    if (live[i].gameObject.name == "EventSystem" && live[i] != ownedEventSystem)
                    {
                        authored = i;
                        break;
                    }
                }
                if (authored >= 0)
                {
                    ownedEventSystem.gameObject.SetActive(false);
                    UnityEngine.Object.Destroy(ownedEventSystem.gameObject);
                    ownedEventSystem = live[authored];
                    SyncEventSystemStatics(ownedEventSystem);
                }
            }

            GateUiInputModule();
            yield break; // mid-run: nothing else to reconcile
        }

        // Menu state: enforce exactly one keeper — but ONLY while the menu is actually up.
        // FIXED 2026-12-07 round 5 (why the spam survived every earlier fix): with play-mode
        // DOMAIN RELOAD DISABLED, OnEnable also fires when Play merely ENDS. At that moment
        // everything still exists — our hub, its UI, and Main.unity's authored EventSystem —
        // so the shutdown-time pass adopted the scene object and Destroy'd OURS: the next
        // Play boot saw a dead owned reference, created a fresh one alongside the scene's →
        // "2 event systems" spam every frame of every session. A reconcile during teardown
        // must never mutate anything. The play-mode check compiles away in builds (§2.5 —
        // runtime behavior there is unchanged: boot + lifecycle passes only).
        #if UNITY_EDITOR
        if (!UnityEditor.EditorApplication.isPlaying) yield break; // Unity is tearing down: hands off
        #endif

        // FIXED 2026-12-07 round 6b: reconcile owns the keeper GameObject's active state,
        // so every pass ends with the gate applied — otherwise an adopted authored system
        // stays active during a run (clicks into a frozen game) or ours stays hidden in
        // the menu (dead buttons). GateUiInputModule reads isPlaying (§2.7: one owner).
        EnsureEventSystem();
        GateUiInputModule();
    }

    /// <summary>How far IN FRONT OF THE CAMERA the UI canvas is drawn (Screen Space - Camera).
    /// The scenes' cameras sit at z=-30, so 35 places the canvas at world z=+5 — in front of the
    /// gameplay plane z=0 where all sprites live. Measured from the camera, not from the origin:
    /// a smaller value (20) parked the canvas at z=-10 and enemies drew over the HUD (round 7,
    /// verifier pass).</summary>
    private const float UiPlaneDistance = 35f;

    /// <summary>Pins the UI canvas to the gameplay camera. A Screen Space - Camera canvas is
    /// drawn in front of ITS ASSIGNED camera at planeDistance — with no assignment uGUI falls
    /// back to "the first enabled camera", which may be any decorative camera, and that is how
    /// the HUD ended up outside the visible play area (round 7). Called from Init and from the
    /// deferred lifecycle pass: Camera.main can still be null at boot (§2.6 — one lazy Find per
    /// pass at most, never per frame; once assigned we never look again).</summary>
    private void BindUiCamera()
    {
        if (Ui == null) return;
        Canvas uiCanvas = Ui.GetComponent<Canvas>();
        if (uiCanvas == null || uiCanvas.renderMode != RenderMode.ScreenSpaceCamera) return;

        // The plane distance is a property of THIS camera's position, so it is re-asserted on
        // every pass — pure assignment, no lookup (§2.6).
        uiCanvas.planeDistance = UiPlaneDistance;
        if (uiCanvas.worldCamera != null) return; // already pinned: no repeated Find (§2.6)

        UnityEngine.Camera cam = UnityEngine.Camera.main;
        if (cam != null) uiCanvas.worldCamera = cam;
    }

    /// <summary>Fallback EventSystem name. FIXED 2026-12-07 round 6b: ours must NOT be named
    /// "EventSystem" — the keeper rule prefers any object with that name as the SCENE-AUTHORED
    /// one, and a boot-created clone sharing the name made the choice depend on
    /// FindObjectsByType order (the scene's own system could lose). The fallback is now named
    /// so it never wins against an authored keeper, yet stays findable.</summary>
    private const string FallbackEventSystemName = "Game EventSystem";

    /// <summary>
    /// Guarantees EXACTLY ONE EventSystem in the scene at all times (§2.5 — UI must
    /// work from any scene, including ones with no EventSystem authored in them).
    /// FIXED 2026-12-07 round 3 (the warning kept spamming even after adoption + the
    /// one-frame deferral): two real causes found together.
    ///   a) DestroyImmediate was called on the duplicate's GAMEOBJECT while uGUI's
    ///      EventSystem.Update loop was still walking its static active-list — the
    ///      second element of that frame's list became null and stayed there, so every
    ///      later Update pass reported "2 event systems" with only one real object.
    ///      Unity docs: never Destroy during Update/FixedUpdate — defer to the next
    ///      frame (DestroyDeferred).
    ///   b) The created EventSystem was a CHILD of the DontDestroyOnLoad hub, so it
    ///      rode through every scene transition while each incoming scene shipped its
    ///      OWN authored EventSystem — and Unity 6 fires OnEnable on DDOL objects twice
    ///      per load, racing uGUI's own static registration (current can point at an
    ///      object whose .enabled is false). The hub no longer parents it: a plain root
    ///      object lives in the CURRENT scene, dies with it, and the next scene keeps
    ///      its authored one — exactly one per scene by construction.
    /// Rules now: prefer the SCENE-AUTHORED EventSystem (name "EventSystem" in a loaded
    /// scene) as the keeper; ours wins only when no scene authored one. Every extra is
    /// destroyed DEFERRED, and current/currentInputModule are re-synced afterwards so
    /// uGUI's statics match the survivor even mid-Update.
    /// </summary>
    private void EnsureEventSystem()
    {
        UnityEngine.EventSystems.EventSystem[] found =
            UnityEngine.EventSystems.EventSystem.FindObjectsByType<UnityEngine.EventSystems.EventSystem>();

        // Ours alive + nobody else → done. (Do NOT early-return when ours is alive and
        // duplicates exist: the whole point of this pass is to remove those.)
        if (found.Length == 0)
        {
            if (ownedEventSystem != null) return; // stale reference only: nothing to reconcile

            GameObject es = new GameObject(FallbackEventSystemName);
            // NOT parented to the hub — see fix (b): it must die with its scene.
            ownedEventSystem = es.AddComponent<UnityEngine.EventSystems.EventSystem>();
            es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            SyncEventSystemStatics(ownedEventSystem);
            return;
        }

        int keep = 0;
        // FIXED 2026-12-07 round 6: the SCENE-AUTHORED keeper wins FIRST, always.
        // Main.unity and UITesting.unity each author an "EventSystem"; ours is fallback
        // for scenes that forgot one (map.unity). The old order checked ours first, so a
        // boot-created keeper could win over the scene's own — two live systems while the
        // duplicate was still queued for destruction → per-frame spam.
        // FIXED 2026-12-07 round 6b: ours is named "Game EventSystem" now, so this name
        // match can only hit an authored object — it no longer depends on search order.
        for (int i = 0; i < found.Length; i++)
        {
            if (found[i].gameObject.name == "EventSystem")
            {
                keep = i;
                break;
            }
        }
        if (ownedEventSystem != null)
        {
            // No scene-authored one → ours (if still present) is the keeper.
            bool authored = false;
            for (int i = 0; i < found.Length; i++)
            {
                if (found[i].gameObject.name == "EventSystem") { authored = true; break; }
            }
            if (!authored)
            {
                for (int i = 0; i < found.Length; i++)
                {
                    if (found[i] == ownedEventSystem) { keep = i; break; }
                }
            }
        }

        ownedEventSystem = found[keep];
        for (int i = 0; i < found.Length; i++)
        {
            if (i != keep)
            {
                // Deactivate NOW → uGUI unregisters from its static list this frame
                // (component.enabled=false does NOT unregister — verifier-verified);
                // Destroy lands NEXT frame: destroying during EventSystem.Update corrupts
                // that list → permanent "2 event systems" spam (fix a).
                found[i].gameObject.SetActive(false);
                UnityEngine.Object.Destroy(found[i].gameObject);
            }
        }
        SyncEventSystemStatics(ownedEventSystem);
    }

    /// <summary>Re-point uGUI's static current at the survivor. Unity 6 registers
    /// EventSystems in a static list during Awake/OnEnable; when duplicates vanish,
    /// `current` can keep pointing at a dead object and buttons stop responding until
    /// something re-registers (setting current is the documented ownership hand-over).
    /// Runs once per reconcile, never per frame (§2.6).</summary>
    private static void SyncEventSystemStatics(UnityEngine.EventSystems.EventSystem keeper)
    {
        UnityEngine.EventSystems.EventSystem.current = keeper;
    }

    /// <summary>One gate for the keeper EventSystem's GameObject: uGUI registers and
    /// unregisters EventSystems from OnEnable/OnDisable of the OBJECT, so SetActive is the
    /// ownership knob (component.enabled=false does NOT unregister — verifier-verified).
    /// FIXED 2026-12-07 round 5→6b across three verifier passes: gating on gameplay input
    /// inverted the purpose (pause/game-over set gameplay OFF → their buttons died);
    /// "!isPlaying" alone killed pause buttons too (pause keeps isPlaying true). Final rule:
    /// ACTIVE unless a run is actively playing un-paused — i.e. buttons work in the menu,
    /// while paused, and on game over; during a running wave nothing clickable exists
    /// (menu views are hidden), so stray clicks cannot reach gameplay (§2.7 one owner).</summary>
    private void GateUiInputModule()
    {
        // FIXED 2026-12-07 round 6 (the "2 event systems" spam that survived every fix):
        // Main.unity and UITesting.unity EACH author their own EventSystem, and this hub
        // lives in DontDestroyOnLoad — so boot created ours while the scene's one woke up
        // beside it, and reconcile kept both alive for a frame. The keeper rule is now
        // absolute: an authored object named "EventSystem" ALWAYS wins; ours is fallback
        // infrastructure for scenes that forgot one (map.unity), nothing more.
        if (ownedEventSystem == null) return;
        // Active whenever buttons may be on screen: menu, pause view, game-over view.
        ownedEventSystem.gameObject.SetActive(!(isPlaying && !isPaused));
    }

    /// <summary>
    /// Builds the plain-C# wave pipeline (player + manager) once, from cached
    /// dependencies. Normally called from Init; StartNewGame calls it again if boot
    /// ran before this scene's camera existed (RuntimeInitializeOnLoad happens
    /// BEFORE scene objects, so Camera.main can legitimately be null at boot).
    /// </summary>
    private void BuildWavePipeline()
    {
        // The scene camera if boot found one, else the hub's own fallback (§2.5).
        wavePlayer = new EnemyWavePlayer(ObjectPool, mainCamera ?? FallbackCamera, poolConfig);
        wavePlayer.OnSpawned += HandleSpawnedObject; // speed ramp + death subscriptions (§2.4 data flow)

        // Wave pacing bridge: the pool reports every Return (death / off-screen
        // recycle / pickup), the player forwards it as OnActiveObjectLeft so the
        // manager can wait for a wave to clear (§2.7: facts flow one way).
        ObjectPool.OnObjectReturned += PoolReturnBridge; // named handler: OnDestroy removes it (§2.7)

        // Optional authored sequence asset (Resources/WaveSequence). Empty list =
        // procedural waves from the difficulty settings — the normal path.
        SOWaveSequence sequenceAsset = Resources.Load<SOWaveSequence>("WaveSequence");
        waveManager = new WaveManager(wavePlayer, sequenceAsset, Environment.TickCount);
        waveManager.OnWaveStarted += HandleWaveStarted;
        waveManager.OnBossWaveStarted += HandleBossWaveStarted;
        waveManager.OnLapFinished += HandleLapFinished;

        Debug.Log("[ApplicationController] Wave pipeline built (camera + pool config ready).");
    }
    /// <summary>Symmetry: every subscription from Init leaves here (§2.7).</summary>
    protected override void OnDestroy()
    {
        base.OnDestroy();

        UnsubscribePlayerEvents(); // every ship instance we ever subscribed

        if (InputController.Current != null)
        {
            InputController.Current.OnPausePressed -= HandlePausePressed;
            InputController.Current.OnBombPressed -= HandleBombPressed;
        }

        if (waveManager != null)
        {
            waveManager.OnWaveStarted -= HandleWaveStarted;
            waveManager.OnBossWaveStarted -= HandleBossWaveStarted;
            waveManager.OnLapFinished -= HandleLapFinished;
            waveManager.StopWaves();
        }

        UnsubscribeAllEnemies();

        if (wavePlayer != null)
        {
            wavePlayer.OnSpawned -= HandleSpawnedObject; // symmetry (§2.7)
        }

        if (ObjectPool != null)
        {
            ObjectPool.OnObjectReturned -= PoolReturnBridge; // symmetry (§2.7)
        }
    }

    /// <summary>Named bridge handler so OnDestroy can unsubscribe it (§2.7).
    /// FIXED 2026-12-07 round 14: only a gameplay object leaving play is a pacing beat. The boss-fight
    /// stall clock RESETS whenever an object leaves play, and bullets/effects stream constantly — so any
    /// live bullet returning kept resetting it forever and the watchdog could never fire while one enemy
    /// sat parked in view (the reported "Boss-fight wait stalled 30s" warning is exactly that case).
    /// One beat per real departure (§2.7: the pool reports facts, the hub decides which ones matter).</summary>
    private void PoolReturnBridge(SpaceObject obj)
    {
        if (obj is Enemy || obj is Obstacle || obj is Collectable)
        {
            wavePlayer?.NotifyObjectLeft();
        }
    }

    // ------------------------------------------------------------------
    // Public game-flow API (called by the UI views — they never touch state)
    // ------------------------------------------------------------------

    /// <summary>
    /// Main-menu "New Game" entry: routes to difficulty select. The settings
    /// chosen there call StartNewGame(settings) — the menu itself owns no rules.
    /// </summary>
    public void StartNewGame()
    {
        UiViewDifficulty view = Ui?.ShowUiView<UiViewDifficulty>();
        view?.Show();
    }

    /// <summary>
    /// Starts an actual run with the chosen difficulty settings: reset state,
    /// HUD push, player spawn, waves on, gameplay input live.
    /// </summary>
    public void StartNewGame(WaveDifficultySettings settings)
    {
        if (isPlaying) return; // guard against double-start from a stuck menu

        // Boot may have missed this scene's camera (RuntimeInitializeOnLoad runs
        // BEFORE the scene's objects are created, so Camera.main was null then —
        // both the ship spawn and the wave pipeline were silently skipped).
        // Recover here: the scene is loaded by now. §2.6: resolved once, cached;
        // if the scene STILL has no camera, the hub's fallback takes over (§2.5).
        if (mainCamera == null) mainCamera = Camera.main ?? FallbackCamera;
        // FIXED 2026-12-07 round 8: the UI canvas is pinned to whatever Camera.main was when the
        // hub booted. If boot ran before this scene's camera existed, the canvas stayed bound to a
        // fallback camera and every view drew outside the visible play area even though mainCamera
        // recovered here. Re-bind on the start path too (one assignment, no lookup when already set
        // §2.6) so the HUD always rides the camera the run is actually played with.
        BindUiCamera();
        if (waveManager == null && ObjectPool != null && poolConfig != null)
        {
            BuildWavePipeline();
        }

        // Pool-key self-heal (§2.6: resolved once here, then stable for the run).
        // FIXED 2026-12-07 ("Prefab 'PlayersShip' is NOT registered" + "WaveGenerator
        // needs … at least one spawn type"): the pool keys everything by the prefab
        // GameObject INSTANCE. With play-mode domain reload disabled, an asset reimport
        // between boot and Start replaces Unity's in-memory asset object — the row we
        // registered at boot is then a different instance than our cached playerPrefab,
        // so Get() misses even though Register() ran. Re-derive both keys from the DATA
        // ASSET (the one source of truth) instead of trusting boot-time copies:
        // 1) reload the config asset, 2) re-register any row whose instance is not in
        //    the pool, 3) adopt the registered instance as our player key.
        ReconcilePoolKeys();

        // FIXED 2026-12-07 round 8: game over recycles the ship but leaves everything ELSE in play
        // (enemies, obstacles, pickups parked off-screen), and nothing re-cleaned them on the next
        // start. A new run then inherited stale active objects — visible or invisible depending on
        // where they were left, and each one held wave pacing hostage until it finally timed out.
        // "New game" now begins from an empty pool: the same tidy EndRun does (§2.7 one cleanup).
        ObjectPool?.ReturnAll();

        isPlaying = true;
        isPaused = false;
        deathInFlight = false; // round 10: a fresh run starts with no death ritual in progress
        wavesSurvived = 0;     // round 14: the Game Over readout counts THIS run's waves only
        TotalScore = 0;
        scoreLifeThreshold = PointsPerExtraLife;
        Lives = StartLives;
        Bombs = StartBombs;

        Ui?.ShowUiView<UiViewHud>();
        UiViewHud.Instance?.Show();
        PushHudState();

        SpawnPlayerFromPoolAtBottomCenter();

        AudioController.Instance.PlayTrack("Track1", 1f, 1f);

        if (waveManager != null && settings != null)
        {
            waveManager.StartWaves(settings, bossColorID);
            Debug.Log("[ApplicationController] Waves started: lap 1, " + waveManager.WavesPerLap + " waves before the boss.");
        }
        else
        {
            Debug.LogWarning("[ApplicationController] Waves NOT started (waveManager missing or no settings).");
        }

        InputController.Current?.SetGameplayInput(true); GateUiInputModule();
    }

    /// <summary>Pause-menu "Resume": unpause + gameplay input back on.
    /// FIXED 2026-12-07 round 14b: the run's HUD must come back with the game. Showing the pause menu hid
    /// every other view (UIController.ShowUiView hides the rest) and nothing restored them, so after Esc the
    /// HUD stayed invisible until Play was restarted — from either entry point (Esc key or the button).
    /// Show() is idempotent (§2.7 UIController owns visibility; this hub only names the live run's view).</summary>
    public void ResumeGame()
    {
        if (!isPlaying || !isPaused) return;
        isPaused = false;
        Time.timeScale = 1f;
        InputController.Current?.SetGameplayInput(true); GateUiInputModule(); // clicks flow again (§2.7)
        AudioController.PauseAudioListener(false);

        Ui?.ShowUiView<UiViewHud>()?.Show();
        UiViewHud.Instance?.SetBossBarVisible(wavePlayer != null && BossInPlay());
    }

    /// <summary>True while a boss is one of the objects still in play. Reads the pool registry the wave
    /// pipeline already owns — no scene Find (§2.5/§2.6), called once per resume, never per frame.</summary>
    private bool BossInPlay()
    {
        if (ObjectPool == null) return false;
        List<SpaceObject> active = ObjectPool.EnumerateActive();
        for (int i = 0; i < active.Count; i++)
        {
            if (active[i] is BossEnemy) return true;
        }
        return false;
    }

    /// <summary>Pause-menu "New game": back to difficulty select, run aborted.</summary>
    public void ReturnToMenu()
    {
        EndRun();

        UiViewDifficulty difficulty = Ui?.GetUiView<UiViewDifficulty>();
        difficulty?.Hide();
        UiViewGameOver gameOver = Ui?.GetUiView<UiViewGameOver>();
        gameOver?.Hide();

        Ui?.ShowUiView<UiViewMainMenu>()?.Show();
        AudioController.Instance.PlayTrack("MenuIntro", 1f, 1f);
    }

    /// <summary>Quit buttons. In the editor this only exits play mode.</summary>
    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    // ------------------------------------------------------------------
    // Pause / bomb (input events land here — game state, §2.7)
    // ------------------------------------------------------------------

    /// <summary>Escape key: toggle the pause view + timeScale + audio listener.</summary>
    private void HandlePausePressed()
    {
        if (!isPlaying) return;

        if (isPaused)
        {
            ResumeGame(); // restores the HUD too — see the round-14b note there (§2.7 one resume path)
            Ui?.GetUiView<UiViewPauseMenu>()?.Hide();
            return;
        }

        isPaused = true;
        // FIXED 2026-12-07 round 6b (verified): timeScale=0 freezes MOVEMENT, not the frame
        // loop — NextFrameAsync still wakes and Time.deltaTime reads 0, so Awaitable chains
        // idle until ResumeGame restores the scale. Wave caps now measure game time
        // (Time.time), so a pause never burns them; effects animate on real time.
        Time.timeScale = 0f; // enemies/bullets freeze; wave waits freeze with them
        InputController.Current?.SetGameplayInput(false); GateUiInputModule();
        AudioController.PauseAudioListener(true);

        Ui?.ShowUiView<UiViewPauseMenu>()?.Show();
    }

    /// <summary>
    /// Bomb key: spend one charge, clear the screen. The bomb is a RULE here —
    /// not a GameObject (§2.7). Player gets a short invulnerability window so
    /// flying debris cannot kill during the clear.
    /// </summary>
    private void HandleBombPressed()
    {
        if (!isPlaying || isPaused || Bombs <= 0) return;

        Bombs--;
        UiViewHud.Instance?.UpdateBombs(Bombs);
        AudioController.Instance.PlaySoundEffect("Laser_Shoot_1", 1f, 0.45f); // deep boom via pitch-down

        // Bomb grace: flying debris cannot kill during the screen-clear. Guarded like every
        // other Player dereference — a bomb key pressed while no ship is in play must not throw
        // (the check above only covers isPlaying/bombs, not whether a ship exists §2.7).
        if (Player != null)
        {
            Player.IsInvulnerable = true;
            if (invulnerabilityRoutine != null) StopCoroutine(invulnerabilityRoutine); // one window at a time
            invulnerabilityRoutine = StartCoroutine(ClearPlayerInvulnerabilityAfter(RespawnInvulnerability, Player));
        }

        foreach (SpaceObject obj in ObjectPool.EnumerateActive())
        {
            // The ship is already excluded by the gameplay-type filter below, but keep the
            // explicit skip: a bomb must never damage or recycle the player (§2.7 one rule).
            if (obj is PlayerController) continue;

            // Obstacle is deliberately NOT IDamageable (§2.3), so it needs its
            // own branch before the interface check — bullets only SPEND on it.
            if (obj is Obstacle obstacle && obstacle.IsAlive)
            {
                // Obstacles are deliberately NOT IDamageable (§2.3 — bullets only
                // SPEND on them), but the bomb RULE may still clear them: Die()
                // is the shared SpaceObject ritual, not a damage channel.
                obstacle.Die();
                ShowEffect(explosionColorID, obstacle.transform.position);
            }
            else if (obj is IDamageable damageable && obj.IsAlive)
            {
                damageable.TakeDamage(BombDamageVsEnemy);
                ShowEffect(explosionColorID, obj.transform.position);
            }
        }
    }

    // ------------------------------------------------------------------
    // Wave events → HUD / music / speed ramp
    // ------------------------------------------------------------------

    /// <summary>Rounds the player actually survived, counted HERE so Game Over can report it.
    /// FIXED 2026-12-07 round 14: the view used to print WaveManager.CurrentLap, and StopWaves() zeroes
    /// that property — which EndRun() now calls BEFORE ShowResult — so a run that killed the boss and then
    /// died reported "wave group 0". A completed lap is also not what the player saw: many waves happen
    /// inside one lap. The hub counts wave starts as they happen (§2.7: game state belongs to the hub,
    /// WaveManager stays UI-agnostic §2.4).</summary>
    private int wavesSurvived;

    public int WavesSurvived => wavesSurvived;

    /// <summary>WaveManager: a normal wave started. Play-test trail only — the HUD
    /// "Level:" readout belongs to the WEAPON LEVEL (spec: HUD shows weapon + its
    /// level), so the wave index must NOT write through UpdateLevel (verifier caught
    /// every wave start clobbering it). A dedicated wave label is a prefab change;
    /// until then the console trail carries the lap/wave info.</summary>
    private void HandleWaveStarted(int lap, int waveIndex)
    {
        wavesSurvived++; // counted on arrival: this is a wave the player got to fight
        Debug.Log("[ApplicationController] Lap " + lap + " wave " + (waveIndex + 1)); // play-test trail (§STEP 7)
    }

    /// <summary>WaveManager: the boss wave started — boss bar on, battle music. The boss IS a wave of the
    /// lap, so it counts too; the player fought it and (usually) beat it.</summary>
    private void HandleBossWaveStarted(int lap)
    {
        wavesSurvived++;
        UiViewHud.Instance?.SetBossBarVisible(true);
        AudioController.Instance.PlayTrack("BattleIntro", 1f, 1f);
    }

    /// <summary>WaveManager: a lap finished — nothing ends the game here; the
    /// endless loop keeps going faster (spec: continues harder after the boss).</summary>
    private void HandleLapFinished(int lap)
    {
        AudioController.Instance.PlayTrack("Track1", 1f, 2f);
    }

    // ------------------------------------------------------------------
    // Player events → audio / HUD / lives / respawn / game over
    // ------------------------------------------------------------------

    /// <summary>Shoot SFX routing: pitch flavor per weapon (§2.7 — audio here).</summary>
    private void HandleShotFired(string weaponName, UnityEngine.AudioClip clip)
    {
        float pitch = weaponName switch
        {
            "Laser" => PitchLaser,
            "Spread" => PitchSpread,
            _ => PitchMachineGun,
        };

        // String lookup through the FX playlist (§2.7: audio routing lives HERE;
        // the gameplay class only handed us name + clip). Null-safe: a missing
        // playlist entry logs inside AudioController instead of crashing.
        AudioController.Instance.PlaySoundEffect("Laser_Shoot_1", 0.7f, pitch);
    }

    /// <summary>Weapon/level change → HUD text.</summary>
    private void HandleWeaponChanged(string weaponName, int level)
    {
        UiViewHud.Instance?.UpdateWeapon(weaponName);
        UiViewHud.Instance?.UpdateLevel(level);
    }

    /// <summary>HP change → HUD health readout. Clamped (§2.7: the hub owns how game state is
    /// presented): TakeDamage can hand us a negative final value on the killing blow, and "HP: -1"
    /// on screen reads as a bug even though it is mathematically correct.</summary>
    private void HandleHealthChanged(int current, int max)
    {
        UiViewHud.Instance?.UpdateHealth(Mathf.Clamp(current, 0, max));
    }

    /// <summary>
    /// Death ritual: explosion + SFX, then lives check BEFORE decrement (the
    /// teacher's off-by-one fix): remaining lives → respawn after a delay; no
    /// lives left → game over. Weapon reset happens inside Player.Rebirth().
    /// The ship is POOLED (§2.5), so several instances exist and the hub subscribes to each one
    /// it puts in play: `sender` names the instance that actually reported this death, which is how
    /// the ritual tells "my live ship died" apart from "some other pooled ship died".
    /// </summary>
    private void HandlePlayerDied(object sender)
    {
        PlayerController thisShip = sender as PlayerController;
        if (thisShip == null) return; // not a ship report: nothing belongs to the hub

        // FIXED 2026-12-07 round 8 ("after HP goes to 0 nothing happens, I just can't pick up
        // upgrades anymore"): this used to bail out on !isPlaying. A death landing while the hub
        // was momentarily not playing — or a leftover subscription from a recycled ship firing
        // after EndRun — left a DEAD ship sitting in the world forever: invisible to the rules,
        // still colliding, and Collectable.OnCollision refuses to hand pickups to a dead ship.
        // The ship is now always accounted for; the run-flow branch below only runs mid-run.
        if (Player == null)
        {
            // No tracked ship, yet one reported a death: retire JUST the reporter so it cannot sit in play.
            // Unsubscribe by instance, not wholesale — during menu state other pooled ships may still be
            // subscribed legitimately (§2.7 symmetry: unsubscribe exactly what this event belongs to).
            UnsubscribePlayerEvents(thisShip);
            ObjectPool.Return(thisShip);
            return;
        }

        // Debounce. FIXED 2026-12-07 round 10: this used to be `if (!Player.IsAlive) return;`, which
        // SKIPPED exactly the death that left a stale dead ship behind — see the round-10 note below.
        // The flag measures "am I already inside a death ritual?" instead of "is the ship flagged dead",
        // so Unity's duplicate collision adapter for ONE crash is ignored while a genuine second death
        // (after a respawn) still runs.
        //
        // FIXED 2026-12-07 round 11 (verifier D4): the debounce must not leave the reporting ship in the
        // world. PlayerController.Die() deliberately does not retire itself — retirement is the hub's job
        // (§2.7) — so a death that arrives while this ritual is busy, or from an instance the hub no longer
        // tracks, would otherwise stay ACTIVE: flying, aimed at by enemies (PlayerController.CurrentPosition
        // is last-enable-wins) and painting the HUD with its own HP. That is exactly "each copy seems to
        // have its own lives and HP". Account for the reporting ship, then bail out of the ritual.
        if (deathInFlight || Player != thisShip)
        {
            // Duplicate or foreign report: retire the reporting ship only, never the tracked one.
            // FIXED 2026-12-07 round 14c (verifier finding 1): ALWAYS return here. The ritual retires the
            // tracked ship and sets Player = null, so falling through would read Player.transform.position on
            // a null reference — a NullReferenceException inside Unity's physics callback for every duplicate
            // report of the same crash. A FOREIGN ship (Player != thisShip) is retired because it is not the
            // hull we are respawning; OUR OWN duplicate (deathInFlight already true) is already queued by the
            // first pass, so Return here is rejected by the pool's queued guard and nothing is double-counted
            // (§2.7 one owner per fact, §2.3 state decides — not control flow).
            UnsubscribePlayerEvents(thisShip);
            ObjectPool.Return(thisShip);
            return;
        }

        deathInFlight = true;

        // Capture BEFORE the ship is retired: Return() deactivates it, and the explosion must still be
        // drawn where the crash happened. Player is non-null here — the guard above rejects every report
        // that does not belong to the tracked live ship.
        Vector3 position = Player.transform.position;

        // FIXED 2026-12-07 round 9 ("HP is 0 but I am not respawning and cannot pick up anything"):
        // the ship's OnPlayerDied event was subscribed ONLY through SubscribePlayerEvents, which the
        // pooled Get path never triggers — ObjectPool.Get calls Init(), not OnSpawned — so the boot
        // instance (subscribed at spawn) was the only ship that could ever report a death. Subscribing
        // here closes that hole; it is idempotent via the list guard, and Unsubscribe below clears it
        // again, so the next ship starts from an empty subscription list.
        SubscribePlayerEvents();

        // FIXED 2026-12-07 round 10 — why the ship could only ever die ONCE. PlayerController.TakeDamage
        // starts with `if (!IsAlive) return;` and Die() sets IsAlive = false, so after the first death every
        // later hit subtracted nothing (HP pinned at 0), Die() was never reached again, and OnPlayerDied
        // never fired. The old debounce here tested `!Player.IsAlive` and returned — skipping exactly the
        // death that left a stale dead ship behind. Round 10 revived the ship in place; round 11 replaced
        // that with retirement below, which clears the same state through the pool's Init() instead.
        //
        // FIXED 2026-12-07 round 11 ("the death now creates a new copy of the player without deleting the
        // old one, and each copy seems to have its own lives and HP"). Reviving in place left the dying ship
        // ACTIVE, so RespawnAfterDelay took a SECOND instance from the pool: two ships, each with its own
        // hitPoints — HP/weapon looked per-copy because they genuinely are per-instance fields. Lives is not
        // a ship property at all: it is game state owned by THIS hub (§2.7), and the HUD read whichever
        // instance raised an event last. The pool cannot protect against this either: Get() hands out what
        // it has and instantiates when the queue is empty, so "exactly one live ship" is the hub's promise.
        // Retire the dying ship FIRST (unsubscribe → Return), then respawn a fresh one. Return deactivates
        // and re-queues it, and Init() re-arms IsAlive/IsActive on the next Get — no stale dead state and
        // no duplicate can survive (§2.5 pooled objects are recycled, never destroyed).
        UnsubscribePlayerEvents();
        ObjectPool.Return(Player);
        Player = null; // exactly one ship reference: it is gone now, and every later use is guarded

        ShowEffect(explosionColorID, position);
        AudioController.Instance.PlaySoundEffect("Laser_Shoot_1", 1f, 0.5f);

        InputController.Current?.SetGameplayInput(false); GateUiInputModule();

        if (!isPlaying) { deathInFlight = false; return; } // no run to continue: the ship is dead and that is fine

        // FIXED 2026-12-07 round 14b — why "HP hits 0 and nothing respawns anymore". Several collisions can
        // raise TakeDamage inside ONE physics step, so this handler may run more than once for one crash. The
        // debounce above rejects every duplicate (deathInFlight is set at the start of the ritual and stays
        // set until RespawnAfterDelay respawns), so control reaches here exactly ONCE per crash: one crash
        // costs exactly one life and queues exactly one respawn (§2.7 the hub owns run state).
        if (Lives > 1)
        {
            Lives--;
            UiViewHud.Instance?.UpdateLives(Lives);
            StartCoroutine(RespawnAfterDelay());
            // The latch stays set while the respawn coroutine is pending; it clears there.
        }
        else
        {
            // No lives left: the run ends. The ship was already retired above (one retirement per
            // death, before this branch), so nothing here touches it — a second Return would be a
            // double-recycle of an instance that is already queued (§2.7 one owner per fact).
            Lives = 0;
            UiViewHud.Instance?.UpdateLives(0);
            deathInFlight = false; // ritual finished; EndRun/ReturnToMenu clear it too for a fresh run

            // Wave pacing needs the death event even when the run ends here, so notify directly:
            // HandleEnemyDied's own NotifyObjectLeft can bail on its debounce, and a missed beat would
            // hang the boss-fight wait (§2.7 one choke point per fact).
            wavePlayer?.NotifyObjectLeft();

            GameOver();
        }
    }

    /// <summary>ExtraLife pickup: +1 life capped at MaxLives (§2.7 counting here).</summary>
    private void HandleExtraLifeCollected()
    {
        if (Lives < MaxLives) Lives++;
        UiViewHud.Instance?.UpdateLives(Lives);
        AudioController.Instance.PlaySoundEffect("Laser_Shoot_1", 0.8f, 1.6f);
    }

    /// <summary>BombPickup: +1 bomb capped at MaxBombs.</summary>
    private void HandleBombCollected()
    {
        if (Bombs < MaxBombs) Bombs++;
        UiViewHud.Instance?.UpdateBombs(Bombs);
        AudioController.Instance.PlaySoundEffect("Laser_Shoot_1", 0.8f, 1.3f);
    }

    /// <summary>Respawn ritual: wait out the delay on UNSCALED time (works even
    /// if pause was hit during it), then pool Get + place + input back on.
    /// The live-ship guard makes a queued respawn inert once the run ended
    /// (game over / menu) during the delay — no ghost ship appears behind the
    /// Game Over view.</summary>
    private System.Collections.IEnumerator RespawnAfterDelay()
    {
        yield return new UnityEngine.WaitForSecondsRealtime(RespawnDelay);

        // The death ritual's latch belongs to whoever is respawning the ship: once this coroutine has
        // waited out the delay the ritual is over, so a later crash is handled again (§2.7). Cleared on
        // every exit path below as well.
        deathInFlight = false;

        if (!isPlaying) yield break; // menu/quit/game-over during the delay

        // FIXED 2026-12-07 round 11: never spawn a ship while one is already live. HandlePlayerDied
        // retires the dying ship before starting this coroutine, so normally Player is null here — but a
        // second queued respawn (or a death that arrived outside the run) must not add another instance.
        // "Exactly one live ship" is a hub invariant (§2.7), enforced at the spawn point too rather than
        // trusted from the caller.
        if (Player != null)
        {
            Debug.LogWarning("[ApplicationController] Respawn skipped — a ship is already live (" + Player.name +
                "). One live ship is owned by this controller (§2.7).");
            yield break;
        }

        SpawnPlayerFromPoolAtBottomCenter(fromRespawn: true);
        InputController.Current?.SetGameplayInput(!isPaused); GateUiInputModule();
    }

    /// <summary>
    /// Gets a ship from the pool and places it at the bottom-center of the
    /// camera view, fully armed. THE PLAYER IS POOLED like everything else:
    /// boot spawn, respawn, and post-EndRun restart all flow through Get —
    /// nothing is ever destroyed (§2.5 + pool lifecycle). Init() already ran
    /// inside Get; Rebirth resets HP/weapon/level (spec: death resets both).
    /// </summary>
    private void SpawnPlayerFromPoolAtBottomCenter(bool fromRespawn = false)
    {
        if (playerPrefab == null || mainCamera == null)
        {
            Debug.LogWarning("[ApplicationController] Player spawn skipped: PlayersShip or MainTag camera missing.");
            return;
        }

        // FIXED 2026-12-07 round 11 — the duplicate-ship guard, at the ONE place ships are created.
        // A pool happily hands out a second instance whenever its queue is empty, so nothing below the
        // hub prevents two live ships; the hub owns that promise (§2.7). Retire whatever ship is live
        // BEFORE taking a new one: unsubscribe first (Return raises OnObjectReturned and ResetObject may
        // raise events this class listens to), then Return, then clear the reference. This also makes a
        // stale dead ship impossible — Get's Init() re-arms IsAlive/IsActive on whatever it dequeues.
        if (Player != null)
        {
            UnsubscribePlayerEvents();
            ObjectPool.Return(Player);
            Player = null;
        }

        // Round 11 (verifier D1): sweep on BOTH spawn paths, not just the respawn one. StartNewGame's own
        // ReturnAll() runs earlier and only sees instances that are ACTIVE, so a ship retired by hand — or
        // one abandoned mid-death, or a survivor of a previous Play session (domain reload is off) — is
        // invisible to it and would keep flying alongside the new ship. "Exactly one live ship" is one rule
        // with one enforcement point (§2.7); the type check replaces tags (§2.3) and this lookup happens on
        // a rare event, never per frame (§2.6).
        PlayerController orphan = FindLiveShip();
        if (orphan != null)
        {
            Debug.LogWarning("[ApplicationController] Spawn found a live ship outside the hub (" +
                orphan.name + ") — retiring it so only one ship is in play (§2.7).");
            ObjectPool.Return(orphan);
        }

        PlayerController spawned = ObjectPool.Get<PlayerController>(playerPrefab);
        if (spawned == null)
        {
            // One repair attempt before reporting (§2.6: this runs on the failure path,
            // never per frame): pool keys are prefab INSTANCES, so a mid-session asset
            // reimport can leave our cached key pointing at a stale copy. Re-derive the
            // keys from the data asset and try once more — only then report honestly.
            ReconcilePoolKeys();
            spawned = ObjectPool.Get<PlayerController>(playerPrefab);
        }

        if (spawned == null)
        {
            Debug.LogError("[ApplicationController] Player spawn failed — PlayersShip is not registered in PoolSpaceObjects.");
            return;
        }

        Player = spawned;
        SubscribePlayerEvents();

        // Player start: near the BOTTOM of the view, on the gameplay plane z=0.
        // ViewportToGameplayPlane uses viewport depth -cam.z so the point lands ON
        // the camera plane (the old z=0 read sat behind an ortho camera at z=-30 and
        // projected far below the visible bottom — same class of bug as
        // the boss hover; see CameraHelper.GetWorldTopY).
        Vector3 bottom = CameraHelper.ViewportToGameplayPlane(mainCamera, new Vector3(0.5f, 0.1f, 0f));
        Player.transform.position = bottom;

        Player.Activate(); // Get already ran Init(); explicit for clarity on the respawn path
        Player.Rebirth(); // re-arms IsAlive + HP + weapon reset (spec: death resets weapon/power)

        Debug.Log("[ApplicationController] Player spawned at " + bottom); // play-test trail (§STEP 7)

        // Grace window ONLY on the respawn path — the boot spawn must NOT start
        // invulnerable, or the first seconds of a run would be cheat mode.
        if (fromRespawn)
        {
            Player.IsInvulnerable = true;

            // FIXED 2026-12-07 round 11 (verifier D6/D7): keep ONE blink coroutine. Bomb presses also open
            // a grace window, and stacking coroutines let an earlier one clear the flag while a later
            // window is still owed — plus each coroutine cached a SpriteRenderer, so a ship that had already
            // been recycled could get its sprite re-enabled by a coroutine belonging to someone else. The
            // handle makes "the current grace window" a single owner (§2.7).
            if (invulnerabilityRoutine != null) StopCoroutine(invulnerabilityRoutine);
            invulnerabilityRoutine = StartCoroutine(ClearPlayerInvulnerabilityAfter(RespawnInvulnerability, Player));
        }

        PushHudState();
    }

    /// <summary>The live grace-window coroutine, or null. One at a time (see the round-11 note above).</summary>
    private Coroutine invulnerabilityRoutine;

    /// <summary>Counts the grace window down on UNSCALED time (works while paused).
    /// Also blinks the ship during the window — visual feedback for "you cannot
    /// be hurt right now" (spec: blinking respawn); sprite toggling is visual
    /// only, not audio/UI/state, so it stays inside the player's own concern.
    /// `ship` is captured with the renderer: writes happen ONLY while that exact instance is still the
    /// live ship, so a recycled copy can never be painted by an obsolete window (§2.7 ownership).</summary>
    private System.Collections.IEnumerator ClearPlayerInvulnerabilityAfter(float seconds, PlayerController ship)
    {
        SpriteRenderer shipSprite = CameraHelper.FindSprite(ship != null ? ship.gameObject : null);

        // Cached once here (§2.6): a per-frame GetComponent would be the classic
        // reference-fetch smell; WaitForSecondsRealtime yields do not re-fetch.
        float elapsed = 0f;
        const float BlinkInterval = 0.12f;
        bool visible = true;

        while (elapsed < seconds)
        {
            yield return new UnityEngine.WaitForSecondsRealtime(BlinkInterval);
            elapsed += BlinkInterval;

            if (ship == null || Player != ship) yield break; // this window is obsolete: another ship owns play
            visible = !visible;
            if (shipSprite != null && ship.IsInvulnerable) shipSprite.enabled = visible;
        }

        if (ship != null && Player == ship)
        {
            ship.IsInvulnerable = false;
            if (shipSprite != null) shipSprite.enabled = true;
        }

        invulnerabilityRoutine = null; // this window is done; the next one may start fresh
    }

    /// <summary>Game over: waves off, view shows final score + lap reached.</summary>
    private void GameOver()
    {
        // FIXED 2026-12-07 round 12 (verifier D4): game over and menu return now share ONE cleanup body.
        // Game Over used to stop the waves but leave enemies, obstacles and pickups ACTIVE with live
        // subscriptions until the player clicked Main Menu — and because play-mode domain reload is off,
        // stopping Play instead left that whole world sitting there for the next session. One rule, one
        // path (§2.7): EndRun owns "the run is over, tidy the world"; GameOver only adds the presentation.
        EndRun();

        UiViewGameOver view = Ui?.ShowUiView<UiViewGameOver>();
        // Report the waves the player actually fought, not WaveManager.CurrentLap: EndRun() above already
        // called StopWaves(), which zeroes CurrentLap (round 14 — "wave group 0" after a long run).
        view?.ShowResult(TotalScore, wavesSurvived);
        view?.Show();

        AudioController.Instance.PlayTrack("Jing3", 1f, 1f);

        // Round 8: the run just ended, so gameplay input is off and the menu buttons must work
        // again — settle EventSystem ownership NOW instead of waiting for a scene load. The pass
        // runs next frame (deferred destruction rule) and re-applies GateUiInputModule itself.
        QueueEventSystemReconcile();
    }

    /// <summary>End the run (game over or menu return): waves stopped, pool tidied, subscriptions closed,
    /// time restored. THE single cleanup path — see the round-12 note in GameOver (§2.7).</summary>
    private void EndRun()
    {
        isPlaying = false;
        isPaused = false;
        Time.timeScale = 1f;
        AudioController.PauseAudioListener(false);

        waveManager?.StopWaves();
        UnsubscribeAllEnemies();
        UiViewHud.Instance?.SetBossBarVisible(false);

        ObjectPool?.ReturnAll();
        // The ship is NOT wave content: keep it tracked for bomb clears, but the
        // gameplay-type filter in EnemyWavePlayer never counts it toward "wave cleared".
        InputController.Current?.SetGameplayInput(false); GateUiInputModule();

        // The ship is pooled too: ReturnAll recycled it, so the hub drops its
        // reference and the next StartNewGame gets a fresh instance from Get.
        UnsubscribePlayerEvents();
        Player = null;
        deathInFlight = false; // a new run must be able to die again (§2.7 one cleanup path)
    }

    // ------------------------------------------------------------------
    // Enemy death: score + drops (the world's payouts live here, §2.7)
    // ------------------------------------------------------------------

    /// <summary>
    /// A spawned object entered play (called by the wave pipeline through the
    /// pool path): subscribe its death/health events ONCE per instance and apply
    /// the current lap speed ramp (§2.4: WaveManager's data flows to enemies here).
    /// </summary>
    private void HandleSpawnedObject(SpaceObject obj)
    {
        // Wave pacing: any pooled object that ENTERS play is tracked; every path out
        // of play (death, off-screen recycle, pickup) raises OnActiveObjectLeft through
        // the pool's Return — one choke point, no per-object bookkeeping (§2.7).
        // Effects are NOT gameplay content: an explosion outlives its wave and must
        // never hold the next wave hostage.
        if (obj != null && obj.gameObject.activeInHierarchy && !(obj is Effect))
        {
            ObjectPool.TrackInstance(obj);
        }

        if (obj is Enemy enemy)
        {
            if (!subscribedEnemies.Contains(enemy))
            {
                enemy.OnEnemyDied += HandleEnemyDied;
                subscribedEnemies.Add(enemy);
            }

            if (enemy is BossEnemy boss && !subscribedBosses.Contains(boss))
            {
                subscribedBosses.Add(boss); // each pooled boss instance subscribes exactly once (§2.7 symmetry)
                boss.OnHealthChanged += HandleBossHealth; // the boss bar reads this
            }

            enemy.SpeedScale = waveManager?.SpeedScale ?? 1f;
        }
        else if (obj is Obstacle obstacle)
        {
            obstacle.SpeedScale = waveManager?.SpeedScale ?? 1f;
        }
    }

    /// <summary>
    /// Enemy payout: score + the drop roll. Rolls (§2.7 — drops are world rules,
    /// not enemy behavior): Dropper ALWAYS drops a weapon pickup; otherwise 15%
    /// weapon / 5% ExtraLife / 8% BombPickup. Drops drift straight down via the
    /// pooled prefab's own movement SO.
    /// </summary>
    private void HandleEnemyDied(Enemy enemy)
    {
        // Wave pacing: this object has left play (killed) — wake the clear-wait.
        // ALWAYS first: HandleEnemyDied can bail early via the debounce below, and a
        // missed beat here would hang the boss-fight wait forever (§2.7).
        wavePlayer?.NotifyObjectLeft();

        // DEBOUNCE: the same overlap can fire both collision adapters (trigger + contact), and several
        // bullets can overlap one enemy inside a single physics step, so one kill may raise OnEnemyDied
        // more than once. FIXED 2026-12-07 round 12 (verifier D1): the unsubscribe must happen BEFORE any
        // side effect, not after them — otherwise the second pass arrives while the subscription still
        // exists and scores twice, explodes twice, rolls a second drop, and the milestone loop below then
        // hands out extra lives for phantom points. Claim the kill first; pay it out second (§2.7 one
        // payout per fact; identity by reference, never tags §2.3).
        if (!subscribedEnemies.Contains(enemy)) return;

        enemy.OnEnemyDied -= HandleEnemyDied;
        subscribedEnemies.Remove(enemy);

        if (enemy is BossEnemy boss)
        {
            boss.OnHealthChanged -= HandleBossHealth;
            subscribedBosses.Remove(boss); // re-allowed on the next spawn (pool reuse)
            UiViewHud.Instance?.SetBossBarVisible(false);
        }

        TotalScore += enemy.ScoreValue;
        UiViewHud.Instance?.UpdateScore(TotalScore);

        ShowEffect(explosionColorID, enemy.transform.position);
        AudioController.Instance.PlaySoundEffect("Laser_Shoot_1", 0.9f, bossLike(enemy) ? 0.55f : 0.7f);

        RollDrop(enemy);

        // Score milestone: +1 life per PointsPerExtraLife points (capped at MaxLives).
        while (TotalScore >= scoreLifeThreshold && Lives < MaxLives)
        {
            Lives++;
            UiViewHud.Instance?.UpdateLives(Lives);
            scoreLifeThreshold += PointsPerExtraLife;
        }
    }

    /// <summary>Big enemies get the deep explosion pitch (Tank + Boss).</summary>
    /// <summary>Deep explosion pitch for the boss only — decided by TYPE, not by a score
    /// threshold. A numeric proxy behaves like a tag: Tank scores exactly 300 and would
    /// otherwise get the boss boom (§2.3 spirit: identity comes from types).</summary>
    private static bool bossLike(Enemy enemy) => enemy is BossEnemy;

    /// <summary>The drop roll: guaranteed for Dropper, otherwise weighted rolls.</summary>
    private void RollDrop(Enemy enemy)
    {
        float roll = UnityEngine.Random.value;

        if (enemy.GuaranteesDrop || roll < 0.15f)
        {
            SpawnWeaponPickup(enemy.transform.position);
            return;
        }
        if (roll < 0.20f)
        {
            SpawnDrop(extraLifeColorID, enemy.transform.position);
            return;
        }
        if (roll < 0.28f)
        {
            SpawnDrop(bombPickupColorID, enemy.transform.position);
        }
    }

    /// <summary>Fetch a pickup by its pool color and place it at the kill point.</summary>
    private void SpawnDrop(Color32 pickupColorID, Vector3 position)
    {
        Collectable drop = ObjectPool.GetSpaceObjectOfColor<Collectable>(pickupColorID);
        if (drop == null) return; // row missing from PoolSpaceObjects — logged by the pool

        // ObjectPool.Get already ran Init — re-arm the drift origin AFTER
        // placement so Collectable's captured spawnOrigin is this death point.
        drop.transform.position = position;
        drop.Init();
        ShowEffect(pickupSparkColorID, position);
    }

    /// <summary>Weapon-drop: pick a RANDOM weapon-pickup prefab from the pool asset —
    /// every row whose prefab is a WeaponPickup (MG/Laser/Orbital/Plasma/Spread) — and
    /// spawn THAT one by its color key. Which weapons exist stays data in
    /// PoolSpaceObjects.asset, not code (§2.8); adding a weapon later needs no change
    /// here. The list is built once at boot from the loaded asset (§2.6).</summary>
    private void SpawnWeaponPickup(Vector3 position)
    {
        if (weaponPickupKeys.Count == 0) return; // no WeaponPickup rows registered

        Color32 key = weaponPickupKeys[UnityEngine.Random.Range(0, weaponPickupKeys.Count)];
        SpawnDrop(key, position);
    }

    /// <summary>Boss bar update: fraction of start HP (§2.7 HUD push from here).</summary>
    private void HandleBossHealth(int current, int max)
    {
        UiViewHud.Instance?.UpdateBossHealth(max > 0 ? (float)current / max : 0f);
    }

    /// <summary>Show a pooled effect at a world position (teacher's ShowEffect shape),
    /// recycled back to the pool when its animation finishes. If the effect is still
    /// running when the run ends (ReturnAll deactivates it mid-animation), its
    /// completion callback never fires — so this also returns it directly, guarded
    /// by IsActive so the two paths can never double-return.</summary>
    private void ShowEffect(Color32 effectColorID, Vector3 position)
    {
        Effect fx = ObjectPool.GetSpaceObjectOfColor<Effect>(effectColorID);
        if (fx == null) return;

        fx.transform.position = position;
        // The pooled explosion sprite sits on the CHILD "AnimatorFrames" node; the
        // root renderer is a placeholder. Show the subtree that actually draws
        // (enabled-only lookup, same rule as CameraHelper.FindSprite).
        SpriteRenderer fxSprite = CameraHelper.FindSprite(fx.gameObject);
        if (fxSprite != null) fxSprite.enabled = true;
        if (fx.SpriteAnimator != null)
        {
            fx.SpriteAnimator.Play(false, null, () => { if (fx.IsActive) ObjectPool.Return(fx); });
        }
    }

    // ------------------------------------------------------------------
    // Player event subscription helpers (boot instance vs pooled respawns)
    // ------------------------------------------------------------------

    /// <summary>Find an ACTIVE ship that this hub is not tracking. Runs only on the spawn paths, never
    /// per frame (§2.6 — a lazy lookup on a rare event). The type check replaces tags (§2.3); the pool's
    /// active snapshot is the authoritative "who is in play" list (§2.7).</summary>
    private PlayerController FindLiveShip()
    {
        if (ObjectPool == null) return null;

        List<SpaceObject> active = ObjectPool.EnumerateActive();
        for (int i = 0; i < active.Count; i++)
        {
            if (active[i] is PlayerController ship && ship != Player) return ship;
        }
        return null;
    }

    /// <summary>Subscribe the CURRENT live ship instance (§2.7 symmetry).</summary>
    private void SubscribePlayerEvents()
    {
        if (Player == null || playerEventSubscriptions.Contains(Player)) return;

        Player.OnShotFired += HandleShotFired;
        Player.OnWeaponChanged += HandleWeaponChanged;
        Player.OnHealthChanged += HandleHealthChanged;
        Player.OnPlayerDied += HandlePlayerDied;
        Player.OnExtraLifeCollected += HandleExtraLifeCollected;
        Player.OnBombCollected += HandleBombCollected;
        playerEventSubscriptions.Add(Player);
    }

    /// <summary>Unsubscribe ONE ship instance (identity by reference, never by tags §2.3). Used when a
    /// single pooled ship retires while others may still be legitimately subscribed.</summary>
    private void UnsubscribePlayerEvents(PlayerController ship)
    {
        if (ship == null || !playerEventSubscriptions.Contains(ship)) return;

        ship.OnShotFired -= HandleShotFired;
        ship.OnWeaponChanged -= HandleWeaponChanged;
        ship.OnHealthChanged -= HandleHealthChanged;
        ship.OnPlayerDied -= HandlePlayerDied;
        ship.OnExtraLifeCollected -= HandleExtraLifeCollected;
        ship.OnBombCollected -= HandleBombCollected;
        playerEventSubscriptions.Remove(ship);
    }

    /// <summary>Unsubscribe every ship instance we ever subscribed.</summary>
    private void UnsubscribePlayerEvents()
    {
        foreach (PlayerController ship in playerEventSubscriptions)
        {
            if (ship == null) continue;
            ship.OnShotFired -= HandleShotFired;
            ship.OnWeaponChanged -= HandleWeaponChanged;
            ship.OnHealthChanged -= HandleHealthChanged;
            ship.OnPlayerDied -= HandlePlayerDied;
            ship.OnExtraLifeCollected -= HandleExtraLifeCollected;
            ship.OnBombCollected -= HandleBombCollected;
        }
        playerEventSubscriptions.Clear();
    }

    /// <summary>Detach every enemy death + boss health subscription (menu return / quit).</summary>
    private void UnsubscribeAllEnemies()
    {
        foreach (Enemy enemy in subscribedEnemies)
        {
            if (enemy == null) continue;
            enemy.OnEnemyDied -= HandleEnemyDied;
        }
        subscribedEnemies.Clear();

        foreach (BossEnemy boss in subscribedBosses)
        {
            if (boss == null) continue;
            boss.OnHealthChanged -= HandleBossHealth;
        }
        subscribedBosses.Clear();
    }

    /// <summary>Push the whole HUD state in one call (start/respawn paths).</summary>
    private void PushHudState()
    {
        UiViewHud.Instance?.UpdateScore(TotalScore);
        UiViewHud.Instance?.UpdateLives(Lives);
        UiViewHud.Instance?.UpdateBombs(Bombs);
        if (Player != null)
        {
            // Round 8: show the CURRENT HP, clamped to a legal range — never MaxHitPoints, which
            // painted "HP: 50" over a ship that had already taken damage. The clamp also covers a
            // dead pooled instance's leftover negative value (domain reload is off, so fields
            // persist between Play sessions). Health is game state and this hub owns it (§2.7).
            UiViewHud.Instance?.UpdateHealth(Mathf.Clamp(Player.CurrentHitPoints, 0, Player.MaxHitPoints));
        }
    }
}
