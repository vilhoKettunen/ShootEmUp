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

    /// <summary>(Optional) Spawner injection — override the prefab's movement asset.</summary>
    public void Init(SOMovementParameters parameters)
    {
        if (parameters != null) movementParameters = parameters;
        spawnOrigin = transform.position;
        initialized = movementParameters != null;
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

    /// <summary>Per-frame: advance the movement + off-screen recycle.</summary>
    private void Update()
    {
        Move();
        UpdateDespawn();
    }
}
