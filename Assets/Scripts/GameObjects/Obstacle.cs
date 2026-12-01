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

    /// <summary>World-space Y below which this obstacle scrolls back into the pool.</summary>
    private float despawnY;

    private void Awake()
    {
        mainCamera = Camera.main; // once (§2.6)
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

        // Recycle line: bottom edge + sprite-height margin, computed once per spawn (§2.6).
        SpriteRenderer sr = CameraHelper.FindSprite(gameObject);
        despawnY = mainCamera != null
            ? mainCamera.ViewportToWorldPoint(new Vector3(0.5f, 0f, 1f)).y - (sr != null ? sr.bounds.size.y : 2f)
            : float.MinValue;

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

    /// <summary>Per-frame: advance the scroll + off-screen recycle.</summary>
    private void Update()
    {
        Move();

        // Same memory-hygiene rule as Enemy.UpdateDespawn, owned locally (Obstacle is a
        // SpaceObject, not an Enemy — §2.7 keeps the classes independent).
        if (IsActive && IsAlive && transform.position.y < despawnY)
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
