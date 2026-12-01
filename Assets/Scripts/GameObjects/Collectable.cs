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
        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        if (sr != null) sr.enabled = true;

        // Remember where this instance spawned so Move() can compute absolute
        // positions from its movement SO (§2.8: the prefab carries the SO).
        spawnOrigin = transform.position;
        elapsed = 0f;
        initialized = true;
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
    }
}
