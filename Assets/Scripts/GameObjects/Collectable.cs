using UnityEngine;

/// <summary>
/// ABSTRACT base for power-ups and drops that enemies/the world hand to the
/// player. Concrete collectables (weapon pickups, level-up pickups, later:
/// bombs) will extend this class — the base holds the common ritual (Collect +
/// Despawn) and the player-facing hook; each concrete type adds its own
/// payload.
///
/// Collect() is "test-only" for now: it logs a DETAILED message (type + what
/// it WOULD do) and returns itself to the pool — collectables are pooled. The
/// actual payload (weapon switch / level up) is a later feature.
///
/// Not IDamageable: you cannot shoot a power-up into pieces — you pick it up.
/// </summary>
public abstract class Collectable : SpaceObject
{
    [Header("Movement (prefab CARRIES its own movement SO — drops drift down)")]
    [SerializeField] private SOMovementParameters movementParameters;

    private Vector2 spawnOrigin;
    private float elapsed;
    private bool initialized;

    /// <summary>Camera + sprite cached once in Awake (§2.6) for the off-screen recycle rule.</summary>
    private Camera mainCamera;
    private SpriteRenderer spriteRenderer;

    /// <summary>World-space Y below which a missed drop scrolls back into the pool —
    /// computed once per spawn (§2.6).</summary>
    private float despawnY;

    /// <summary>Side-edge exit lines (X); computed once per spawn like despawnY (§2.6).</summary>
    private float exitMinX;
    private float exitMaxX;

    /// <summary>True while the CENTER is inside the camera view (updated once per frame
    /// here; wave pacing reads it without scanning, §2.6).</summary>
    public bool IsOnScreen { get; private set; } = true;

    private void Awake()
    {
        spriteRenderer = CameraHelper.FindSprite(gameObject); // once (§2.6)
        // FIXED 2026-12-07 round 6b: Camera.main may be null in Awake when the hub boots
        // before this scene's camera exists — re-resolve lazily (a rare Find, once per
        // spawn at most, never per frame §2.6) so the recycle gate can never silently die.
        if (mainCamera == null) mainCamera = Camera.main;
    }

    /// <summary>
    /// A short human-readable description of what this collectable
    /// WOULD do if implemented (e.g. "switch to SpreadGun", "level up weapon").
    /// Subclasses override to give a specific description. The base default
    /// is the type name — enough for the test log.
    /// </summary>
    public virtual string PayloadDescription => GetType().Name;

    /// <summary>
    /// The pickup ritual: log a DETAILED message (what this collectable is +
    /// what it WOULD do), then RETURN to the pool — collectables are recycled,
    /// NOT Destroy'd. Concrete subclasses add their real payload before calling
    /// base.Collect() when that arrives.
    /// </summary>
    public virtual void Collect()
    {
        Debug.Log("[Collectable] Collected: " + GetType().Name +
            " — payload (not implemented yet, test-only): " + PayloadDescription);

        // Dead objects don't collide anymore (SpaceObject guards), so end this
        // instance's play turn BEFORE the Return below deactivates it.
        Deactivate();

        // Recycle to the pool instead of Despawn.
        SingletonMono<ApplicationController>.CurrentSafe?.ObjectPool.Return(this);
    }

    /// <summary>Pool "Get" hook — re-show the collectable.</summary>
    public override void Init()
    {
        base.Init();
        SpriteRenderer visible = GetComponent<SpriteRenderer>();
        if (visible != null) visible.enabled = true;

        // Remember where this instance spawned so Move() can compute absolute
        // positions from its movement SO (§2.8: the prefab carries the SO).
        spawnOrigin = transform.position;
        elapsed = 0f;
        initialized = true;

        // Recycle line for a MISSED drop: center fully outside the view (bottom edge
        // − own height, plus side edges), once per spawn (§2.6) — pickups are pooled
        // too, so one that drifts past the player must return to the queue instead of
        // falling forever or hovering off-screen blocking wave pacing.
        SpriteRenderer sr = spriteRenderer ?? CameraHelper.FindSprite(gameObject);
        float halfHeight = sr != null ? sr.bounds.extents.y : 0.5f;
        float halfWidth = sr != null ? sr.bounds.extents.x : 0.5f;
        if (mainCamera != null)
        {
            Vector3 center = mainCamera.transform.position;
            despawnY = center.y - mainCamera.orthographicSize - halfHeight;
            exitMinX = center.x - mainCamera.orthographicSize * mainCamera.aspect - halfWidth;
            exitMaxX = center.x + mainCamera.orthographicSize * mainCamera.aspect + halfWidth;
        }
        else
        {
            // FIXED 2026-12-07 round 7: no usable camera must NEVER mean "never recycle" —
            // the MinValue pair disabled the gate, which is how WeaponPickup_* objects parked
            // far below the view and stalled the boss-fight pacing wait.
            despawnY = -30f;
            exitMinX = -40f;
            exitMaxX = 40f;
        }
        IsOnScreen = true; // spawned on screen: still in play until it actually leaves
    }

    /// <summary>
    /// Pool "Return" hook — reset the sprite to its default visible state so a
    /// pooled instance is in a known state while in the queue (in case a
    /// subclass had re-enabled it).
    /// </summary>
    public override void ResetObject()
    {
        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        if (sr != null) sr.enabled = true; // reset to default state
        initialized = false;               // origin must re-arm on next Get
        base.ResetObject();
    }

    /// <summary>
    /// Drift motion for every collectable: straight down / sine sway from the
    /// prefab's movement SO. WeaponPickup does NOT override this — a drop that
    /// drifts down while the player chases it is good feel, and one shared
    /// implementation keeps all pickup types consistent (§2.7 base owns drift).
    /// </summary>
    protected virtual void Move()
    {
        if (!initialized || movementParameters == null) return;

        elapsed += Time.deltaTime;
        transform.position = MovementPatterns.GetPosition(
            movementParameters, elapsed, spawnOrigin);
    }

    /// <summary>
    /// What it means for THIS collectable to touch something: if it is the
    /// PLAYER, (1) the player logs what it gained (player.Collect — the player
    /// owns the "what do I gain" logic), and (2) this collectable returns
    /// itself to the pool (this.Collect — the collectable owns its own
    /// lifecycle + detailed log).
    /// The PLAYER does NOT also call Collectable.Collect (that would
    /// double-Return).
    /// </summary>
    protected override void OnCollision(SpaceObject other)
    {
        if (other is PlayerController player && IsAlive)
        {
            player.Collect(this); // the gain only lands on a living ship — a dead
            this.Collect();       // ship must not bank pickups during its respawn wait
        }
    }

    private void Update()
    {
        Move(); // frame tick → the virtual drift above

        if (mainCamera == null) mainCamera = Camera.main; // lazy once (§2.6)

        if (mainCamera != null)
        {
            IsOnScreen = CameraHelper.SpriteBoundsInCameraView(spriteRenderer, mainCamera);

            // FIXED 2026-12-07 round 7: recycle lines track the REAL view every frame — pure
            // arithmetic on cached references (no Find/GetComponent per frame), so a late or
            // resized camera can never leave drops un-recyclable.
            Vector3 camCenter = mainCamera.transform.position;
            float halfHeight = spriteRenderer != null ? spriteRenderer.bounds.extents.y : 0.5f;
            float halfWidth = spriteRenderer != null ? spriteRenderer.bounds.extents.x : 0.5f;
            despawnY = camCenter.y - mainCamera.orthographicSize - halfHeight;
            exitMinX = camCenter.x - mainCamera.orthographicSize * mainCamera.aspect - halfWidth;
            exitMaxX = camCenter.x + mainCamera.orthographicSize * mainCamera.aspect + halfWidth;
        }

        // A drop that drifted fully past the bottom or a side of the screen is over:
        // recycle it to the pool like everything else — no pickup was taken, nothing scored.
        Vector3 pos = transform.position;
        if (IsActive && IsAlive && (pos.y < despawnY || pos.x < exitMinX || pos.x > exitMaxX))
        {
            Deactivate();
            SingletonMono<ApplicationController>.CurrentSafe?.ObjectPool.Return(this);
        }
    }
}
