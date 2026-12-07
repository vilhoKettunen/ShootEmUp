using UnityEngine;

/// <summary>
/// Base class for every object in the game world (player, enemies, bullets,
/// obstacles, collectables).
///
/// The base class owns only what is COMMON to all space objects:
///   1. The active/inactive game state (IsActive, Activate, Deactivate).
///   2. The despawn ritual (Deactivate + Destroy) — one place, no duplication.
///   3. The collision plumbing: the Unity OnTriggerEnter2D adapter + its physics-
///      contact twin OnCollisionEnter2D, the shared "both objects must be active"
///      guard, and the virtual OnCollision hook
///      where each subclass decides what a collision means FOR ITSELF.
///   4. The POOL lifecycle hooks: Init() + ResetObject() — called by
///      ObjectPool on Get/Return, so the pool never reaches into subclass state.
///   5. The shared death state + ritual: IsAlive + virtual Die().
///
/// What is deliberately NOT here (don't put in the base what derived classes
/// don't need): health, damage, firing, movement. Damage is a CAPABILITY,
/// not a category — the classes that can be damaged implement IDamageable
/// (a type, not a tag).
///
/// Core collision principle applied everywhere: "react to the other, act on
/// yourself" — a collision handler inspects the OTHER object's type and
/// applies the effect to itself / through its own public API.
/// </summary>
public abstract class SpaceObject : MonoBehaviour
{
    /// <summary>
    /// Game state: is this object alive/participating? Read by the game,
    /// changed through Activate()/Deactivate() — and by pooled respawn paths
    /// (protected setter keeps ownership inside SpaceObject subclasses).
    /// NOT the same as GameObject.activeSelf (an object may exist in the scene
    /// while inactive).
    /// </summary>
    public bool IsActive { get; protected set; } = true;

    /// <summary>
    /// Is this object still ALIVE (not dead)? Distinct from IsActive:
    /// IsActive = "in play / allowed to react", IsAlive = "not dead".
    /// Set false by Die(); a pooled recycled object is inactive-but-alive.
    /// Protected setter so respawn rituals (PlayerController.Rebirth) can
    /// re-arm the state without reaching through public API.
    /// </summary>
    public bool IsAlive { get; protected set; } = true;

    /// <summary>
    /// Marks the object active. Called by spawners and by the object itself.
    /// Subclasses may add their own activation behavior.
    /// </summary>
    public virtual void Activate()
    {
        IsActive = true;
    }

    /// <summary>
    /// Marks the object inactive: it stops moving, stops reacting to collisions.
    /// Subclasses may add their own deactivation behavior.
    /// </summary>
    public virtual void Deactivate()
    {
        IsActive = false;
    }

    /// <summary>
    /// The object's removal ritual: deactivate first (so it can no longer react),
    /// then remove it from the scene. Subclasses may extend the ritual later
    /// (death effects, drops, scoring) without duplicating the core.
    /// </summary>
    public virtual void Despawn()
    {
        Deactivate();
        Object.Destroy(gameObject);
    }

    // ---- The pool's two lifecycle hooks ----

    /// <summary>
    /// Pool "Get" hook: make this object ready-for-use and active again.
    /// Default re-arms the shared state — IsActive AND IsAlive — and re-enables
    /// every SpriteRenderer in the subtree: pooled instances can be returned while
    /// a death (Die() → IsAlive=false) or a visual coroutine left them switched
    /// off, and "ready-for-use" means alive + visible again. Without the IsAlive
    /// re-arm a RECYCLED instance comes back permanently dead-flagged: immune to
    /// damage, movement/recycle gates frozen (verified 2026-12-07 — lap-2 reuse of
    /// stuck-recycled enemies would have broken bombs AND the boss-fight wait).
    /// One base rule covers ship, enemies, pickups and effects, so no subclass has
    /// to remember it (§2.7 the pool lifecycle owns this). Called by ObjectPool.Get,
    /// never by game code directly.
    /// </summary>
    public virtual void Init()
    {
        IsActive = true;
        IsAlive = true; // Die() flipped it false on the previous life — re-arm here

        SpriteRenderer[] renderers = GetComponentsInChildren<SpriteRenderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null) renderers[i].enabled = true;
        }
    }

    /// <summary>
    /// Pool "Return" hook: stop + reset per-object behaviour BEFORE the pool
    /// deactivates it (stop firing loops, reset timers/elapsed, clear one-shot
    /// state). Called by ObjectPool.Return, never by game code directly.
    /// </summary>
    public virtual void ResetObject()
    {
        // default: no object-specific reset
    }

    /// <summary>
    /// The shared death ritual: mark dead, then (default) nothing — subclasses
    /// override to add their own death behaviour (recycle to pool for pooled
    /// objects, log + stop for the player, etc.).
    /// Virtual so Player/Enemy can add death effects, drops, scoring, respawn.
    /// </summary>
    public virtual void Die()
    {
        IsAlive = false;
        Debug.Log("[SpaceObject] " + name + " died.");
    }

    /// <summary>
    /// Collision hook. Subclasses override to decide what it means for THEM to
    /// touch the other object. Protected: collision is event-driven, external
    /// code must not invoke collision logic directly.
    /// </summary>
    protected virtual void OnCollision(SpaceObject other)
    {
    }

    /// <summary>
    /// Unity trigger adapter (the ONLY place a Unity message touches this class).
    /// Applies the shared guards — neither object reacts unless BOTH are active
    /// AND alive — then hands over to the virtual hook. One GetComponent per
    /// event, never per frame.
    ///
    /// OnTriggerEnter2D fires only while BOTH colliders are triggers; if one side
    /// is solid (a non-trigger collider), Unity reports a physics contact instead
    /// and this adapter would never run — so the same routing also covers
    /// OnCollisionEnter2D. The hook itself stays trigger-agnostic (§2.7).
    /// </summary>
    private void OnTriggerEnter2D(Collider2D other)
    {
        SpaceObject otherObject = other.GetComponent<SpaceObject>();
        if (otherObject == null) return;
        if (!IsActive || !otherObject.IsActive) return;
        if (!IsAlive || !otherObject.IsAlive) return; // dead objects don't collide

        OnCollision(otherObject);
    }

    /// <summary>Physics-contact twin of the trigger adapter above: identical guards,
    /// identical hand-over. A solid obstacle vs a trigger ship still reaches its
    /// OnCollision hook either way.</summary>
    private void OnCollisionEnter2D(Collision2D collision)
    {
        SpaceObject otherObject = collision.collider.GetComponent<SpaceObject>();
        if (otherObject == null) return;
        if (!IsActive || !otherObject.IsActive) return;
        if (!IsAlive || !otherObject.IsAlive) return; // dead objects don't collide

        OnCollision(otherObject);
    }
}
