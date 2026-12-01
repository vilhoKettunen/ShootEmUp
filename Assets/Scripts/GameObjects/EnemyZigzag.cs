using UnityEngine;

/// <summary>
/// Enemy ship: a ZIGZAG runner that flies DIAGONALLY down (its movement SO:
/// Straight with a diagonal direction, e.g. (0.6,-1)) and fires SIDEWAYS —
/// toward whichever screen edge it is closest to. That aim override is the only
/// structural difference from the base Enemy; everything else (HP, score, fire
/// interval) lives in the prefab's data (§2.8 philosophy).
/// </summary>
public class EnemyZigzag : Enemy
{
    [Header("Movement (the prefab CARRIES its own movement SO)")]
    [SerializeField] private SOMovementParameters movementParameters;

    private Vector2 spawnOrigin;
    private float elapsed;
    private bool initialized;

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
            Debug.LogWarning("[EnemyZigzag] '" + name + "' has no SOMovementParameters assigned — it will not move.");
        }
    }

    /// <summary>Pool "Return" hook — reset movement state.</summary>
    public override void ResetObject()
    {
        initialized = false;
        elapsed = 0f;
        base.ResetObject();
    }

    /// <summary>Runs the shared pattern math (this enemy's flavor: diagonal Straight).</summary>
    protected override void Move()
    {
        if (!initialized || !IsActive) return;

        elapsed += Time.deltaTime * SpeedScale; // lap ramp scales movement speed
        transform.position = MovementPatterns.GetPosition(movementParameters, elapsed, spawnOrigin);
    }

    /// <summary>Aim sideways: toward the nearest screen edge (the zigzag's signature).</summary>
    protected override Vector2 GetAimDirection()
    {
        if (CameraHelper.TryMainCamera(out Camera cam))
        {
            Vector3 viewport = cam.WorldToViewportPoint(transform.position);
            return viewport.x < 0.5f ? Vector2.left : Vector2.right;
        }
        return Vector2.down; // safe fallback with no camera
    }

    /// <summary>Per-frame: advance the movement.</summary>
    private void Update()
    {
        Move();
        UpdateDespawn();
    }
}
