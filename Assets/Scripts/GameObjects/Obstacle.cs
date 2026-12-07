using UnityEngine;

/// <summary>
/// Indestructible hazards (asteroids, debris...).
///
/// Deliberately NOT IDamageable: bullets are SPENT on them (Bullet.OnCollision
/// returns the bullet when the other side is not damageable — both directions),
/// but the obstacle itself can never be damaged or destroyed. This class is the
/// proof that the interface approach (instead of a TakeDamage in the base class)
/// was the right call — SpaceObject stays clean of damage members.
///
/// Motion: the same MovementPatterns + SOMovementParameters machinery as the
/// enemies (Straight downward at obstacle speed, multiplied by WaveManager's
/// lap SpeedScale so later laps scroll faster). Contact with the player hurts —
/// ContactDamage is data; PlayerController reads it through the typed reference.
/// </summary>
public class Obstacle : SpaceObject
{
    [Header("Movement (prefab CARRIES its own movement SO)")]
    [SerializeField] private SOMovementParameters movementParameters;

    [Tooltip("Damage dealt to the player on contact.")]
    [SerializeField] private int contactDamage = 2;

    private Vector2 spawnOrigin;
    private float elapsed;
    private bool initialized;

    /// <summary>Scene camera cached once (§2.6) for the off-screen recycle rule.</summary>
    private Camera mainCamera;

    /// <summary>Sprite renderer for bounds + on-screen checks — cached once in Awake (§2.6).</summary>
    private SpriteRenderer spriteRenderer;

    /// <summary>World-space Y below which this obstacle scrolls back into the pool.</summary>
    private float despawnY;

    /// <summary>Side-edge exit lines (X); computed once per spawn like despawnY (§2.6).</summary>
    private float exitMinX;
    private float exitMaxX;

    /// <summary>True while the CENTER is inside the camera view (updated once per frame
    /// here, read by wave pacing — never scanned per frame from outside, §2.6).</summary>
    public bool IsOnScreen { get; private set; } = true;

    private void Awake()
    {
        spriteRenderer = CameraHelper.FindSprite(gameObject); // once (§2.6)
        // FIXED 2026-12-07 round 6b: Camera.main may be null in Awake when the hub boots
        // before this scene's camera exists — re-resolve lazily (a rare Find, once per
        // spawn at most, never per frame §2.6) so the recycle gate can never silently die.
        if (mainCamera == null) mainCamera = Camera.main;
    }

    /// <summary>Damage dealt to the player on contact.</summary>
    public int ContactDamage => contactDamage;

    /// <summary>Lap speed ramp (same property shape as Enemy — WaveManager sets it on spawn).</summary>
    public float SpeedScale { get; set; } = 1f;

    /// <summary>
    /// Obstacle death ritual: the base marks it dead, we recycle it to the pool
    /// like every pooled object (the bomb clears obstacles through Die() — they
    /// are not IDamageable, so destruction is the shared ritual, not damage).
    /// </summary>
    public override void Die()
    {
        base.Die();
        SingletonMono<ApplicationController>.CurrentSafe?.ObjectPool.Return(this);
    }

    /// <summary>Pool "Get" hook — re-arm movement state at the spawn position.</summary>
    public override void Init()
    {
        base.Init();
        elapsed = 0f;
        spawnOrigin = transform.position;
        initialized = movementParameters != null;

        // Recycle lines: center fully outside the view (bottom edge − own height, and
        // side edges − own half-width), computed once per spawn (§2.6). No extra
        // margin: an invisible obstacle must not keep blocking wave pacing.
        SpriteRenderer sr = spriteRenderer ?? CameraHelper.FindSprite(gameObject);
        float halfHeight = sr != null ? sr.bounds.extents.y : 1f;
        float halfWidth = sr != null ? sr.bounds.extents.x : 1f;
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
            // the MinValue pair disabled the gate and obstacles parked far below the view,
            // blocking boss-fight pacing (the stall log listed exactly these objects).
            despawnY = -30f;
            exitMinX = -40f;
            exitMaxX = 40f;
        }

        IsOnScreen = true; // just spawned above the top edge: still in play

        if (!initialized)
        {
            Debug.LogWarning("[Obstacle] '" + name + "' has no SOMovementParameters assigned — it will not scroll.");
        }
    }

    /// <summary>Pool "Return" hook — reset movement state.</summary>
    public override void ResetObject()
    {
        initialized = false;
        elapsed = 0f;
        base.ResetObject();
    }

    /// <summary>Scrolls the obstacle along its pattern (Straight down by default).</summary>
    protected virtual void Move()
    {
        if (!initialized || !IsActive) return;

        elapsed += Time.deltaTime * SpeedScale;
        transform.position = MovementPatterns.GetPosition(movementParameters, elapsed, spawnOrigin);
    }

    /// <summary>Per-frame: advance the scroll, track on-screen state, recycle off-screen.</summary>
    private void Update()
    {
        Move();

        if (mainCamera == null) mainCamera = Camera.main; // lazy once (§2.6)

        if (mainCamera != null)
        {
            IsOnScreen = CameraHelper.SpriteBoundsInCameraView(spriteRenderer, mainCamera);

            // FIXED 2026-12-07 round 7: recycle lines track the REAL view every frame — pure
            // arithmetic on cached references (no Find/GetComponent §2.6), so a camera that
            // appeared late or changed size can never leave objects un-recyclable.
            Vector3 camCenter = mainCamera.transform.position;
            float halfHeight = spriteRenderer != null ? spriteRenderer.bounds.extents.y : 1f;
            float halfWidth = spriteRenderer != null ? spriteRenderer.bounds.extents.x : 1f;
            despawnY = camCenter.y - mainCamera.orthographicSize - halfHeight;
            exitMinX = camCenter.x - mainCamera.orthographicSize * mainCamera.aspect - halfWidth;
            exitMaxX = camCenter.x + mainCamera.orthographicSize * mainCamera.aspect + halfWidth;
        }

        // Same memory-hygiene rule as Enemy.UpdateDespawn, owned locally (Obstacle is a
        // SpaceObject, not an Enemy — §2.7 keeps the classes independent). Fully out of
        // view (bottom or either side) → recycle; invisible obstacles must not block
        // wave pacing.
        Vector3 pos = transform.position;
        if (IsActive && IsAlive && (pos.y < despawnY || pos.x < exitMinX || pos.x > exitMaxX))
        {
            Deactivate();
            SingletonMono<ApplicationController>.CurrentSafe?.ObjectPool.Return(this);
        }
    }

    /// <summary>
    /// What it means for THIS obstacle to touch something: nothing to command —
    /// the player's own handler decides it got hit, and the bullet's own handler
    /// decides it was spent. Obstacles are passive (react to the other, act on
    /// yourself).
    /// </summary>
    protected override void OnCollision(SpaceObject other)
    {
        // Passive by design — see class summary.
    }
}
