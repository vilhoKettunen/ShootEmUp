using UnityEngine;

/// <summary>
/// Enemy ship: a DROPPER that flies down to a hover point (movement SO: Target)
/// and NEVER fires (no weapon asset — the base StartFiring logs-and-skips). Its
/// whole job is the payload: it ALWAYS drops a pickup when killed (the drop roll
/// in ApplicationController checks GuaranteesDrop before the random rolls).
/// </summary>
public class EnemyDropper : Enemy
{
    [Header("Movement (the prefab CARRIES its own movement SO)")]
    [SerializeField] private SOMovementParameters movementParameters;

    private Vector2 spawnOrigin;
    private float elapsed;
    private bool initialized;

    /// <summary>True: killing this enemy always drops a pickup (ApplicationController reads it).</summary>
    public override bool GuaranteesDrop => true;

    /// <summary>(Optional) Spawner injection — override the prefab's movement asset, then run the
    /// REAL init. FIXED 2026-12-07 round 8b (verifier D2): this overload used to copy only the
    /// movement fields and skip base.Init(), so a caller would get an enemy with stale HP, no
    /// IsActive/IsAlive re-arm (SpaceObject.Init does that), no firing loop and stale stuck-guard
    /// extremes. An overload must never half-initialize (§2.7: one init path per object).</summary>
    public void Init(SOMovementParameters parameters)
    {
        if (parameters != null) movementParameters = parameters;
        Init();
    }

    /// <summary>Pool "Get" hook — re-arm movement state.</summary>
    public override void Init()
    {
        base.Init();
        elapsed = 0f;
        spawnOrigin = transform.position;
        initialized = movementParameters != null;
        if (!initialized)
        {
            Debug.LogWarning("[EnemyDropper] '" + name + "' has no SOMovementParameters assigned — it will not move.");
        }
    }

    /// <summary>Pool "Return" hook — reset movement state.</summary>
    public override void ResetObject()
    {
        initialized = false;
        elapsed = 0f;
        base.ResetObject();
    }

    /// <summary>Runs the shared pattern math (this enemy's flavor: Target hover).</summary>
    protected override void Move()
    {
        if (!initialized || !IsActive) return;

        elapsed += Time.deltaTime * SpeedScale; // lap ramp scales movement speed
        transform.position = MovementPatterns.GetPosition(movementParameters, elapsed, spawnOrigin);
    }
}
