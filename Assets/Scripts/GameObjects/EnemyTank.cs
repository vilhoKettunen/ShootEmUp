using UnityEngine;

/// <summary>
/// Enemy ship: a heavy TANK that plods straight down the screen (its
/// SOMovementParameters asset: Straight downward at a low speed) and takes a
/// lot of punishment before dying. Its difference from the other enemies is
/// DATA (high HP, high contact damage, slow movement SO) plus its own movement
/// asset — the class stays thin on purpose: all tuning lives in the
/// SOMovementParameters asset (data-driven), and the movement MATH lives in
/// the pure MovementPatterns class.
/// </summary>
public class EnemyTank : Enemy
{
    [Header("Movement (the prefab CARRIES its own movement SO)")]
    [SerializeField] private SOMovementParameters movementParameters;

    private Vector2 spawnOrigin;
    private float elapsed;
    private bool initialized;

    /// <summary>
    /// (Optional) Spawner injection — overrides the prefab's serialized
    /// movementParameters. Call AFTER pool Get if you want a different
    /// movement asset than the prefab's default.
    /// </summary>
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
            Debug.LogWarning("[EnemyTank] '" + name + "' has no SOMovementParameters assigned — it will not move.");
        }
    }

    /// <summary>Pool "Return" hook — reset movement state.</summary>
    public override void ResetObject()
    {
        initialized = false;
        elapsed = 0f;
        base.ResetObject();
    }

    /// <summary>Runs the shared pattern math (this enemy's flavor: slow Straight via its SO asset).</summary>
    protected override void Move()
    {
        if (!initialized || !IsActive) return;

        elapsed += Time.deltaTime * SpeedScale; // lap ramp scales movement speed
        transform.position = MovementPatterns.GetPosition(movementParameters, elapsed, spawnOrigin);
    }

    /// <summary>Per-frame: advance the movement.</summary>
    private void Update()
    {
        Move();
        UpdateDespawn();
    }
}
