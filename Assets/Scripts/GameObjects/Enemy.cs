using System;
using System.Threading;
using UnityEngine;

/// <summary>
/// Base class for all enemy types (the enemy ships + the Boss that extends
/// Enemy per the course spec).
///
/// Enemy = a SpaceObject that can be damaged (IDamageable), that can move on
/// its own (Move), and that can fire (a delayed Awaitable loop calling Shoot —
/// the SAME firing shape the player uses, configured per enemy type).
///
/// Firing + death:
///   - StartFiring() is an async loop (Awaitable + CancellationToken, teacher's
///     task-10 pattern) that waits `fireInterval` seconds, calls Shoot(), and
///     repeats while the enemy is alive. The token flows through every await so
///     Cancel() stops the WHOLE chain — a coroutine would keep running on a
///     deactivated object.
///   - Shoot() pulls a pooled Bullet, sets owner = this enemy + damage.
///   - TakeDamage() reduces health; at 0 HP the enemy calls Die().
///   - Die() sets IsAlive=false, raises OnEnemyDied (score/drops/effects are
///     ApplicationController's job — enemies never touch UI/audio/pool-state §2.7)
///     and RETURNS the enemy to the pool — pooled enemies are recycled, not Destroy'd.
///
/// The movement HOW is the defining difference between enemy types, so Move
/// is virtual: concrete enemies (EnemyVulture, EnemyFalcon, ...) implement
/// their own pattern.
/// </summary>
public class Enemy : SpaceObject, IDamageable
{
    [Header("Stats")]
    [Tooltip("Starting health (reset on each pool Init).")]
    [SerializeField] protected int startHealth = 30;

    [Tooltip("Score points awarded when killed (read by ApplicationController via ScoreValue).")]
    [SerializeField] private int scoreValue = 100;

    [Tooltip("Damage dealt to the player on contact.")]
    [SerializeField] private int contactDamage = 1;

    [Header("Firing")]
    [Tooltip("The weapon the enemy fires with (an SOWeaponSpecs asset — reuses the weapon system).")]
    [SerializeField] protected SOWeaponSpecs weapon;
    [Tooltip("Seconds between enemy shots.")]
    [SerializeField] protected float fireInterval = 1f;

    private int health;

    /// <summary>Scene camera, cached once in Awake (§2.6). Used by the despawn rule.</summary>
    private Camera mainCamera;

    /// <summary>World-space Y below which this enemy is recycled to the pool — computed
    /// once per pool Get from the camera + sprite bounds, never per frame (§2.6).</summary>
    private float despawnY;

    /// <summary>
    /// Initialize health from the serialized startHealth on object creation.
    /// This runs for BOTH pool-spawned enemies (Init() also sets it) and
    /// directly-instantiated enemies. Without this, health defaults to 0 and the
    /// enemy dies on the first hit.
    /// </summary>
    protected virtual void Awake()
    {
        health = startHealth;
        mainCamera = Camera.main; // once (§2.6)
    }

    private CancellationTokenSource firingCts;

    /// <summary>Current health. Read-only from outside — only this enemy changes it.</summary>
    public virtual int Health => health;

    /// <summary>Score points this enemy is worth (boss overrides with its own value).</summary>
    public virtual int ScoreValue => scoreValue;

    /// <summary>Damage dealt to the player on contact.</summary>
    public int ContactDamage => contactDamage;

    /// <summary>
    /// Lap speed ramp from WaveManager: movement code multiplies Time.deltaTime
    /// by this so later laps fly faster without touching any asset (§2.4 data flow).
    /// </summary>
    public float SpeedScale { get; set; } = 1f;

    /// <summary>True: killing this enemy always drops a pickup (EnemyDropper overrides).</summary>
    public virtual bool GuaranteesDrop => false;

    /// <summary>Raised on death with the enemy instance — ApplicationController scores + rolls drops.</summary>
    public event Action<Enemy> OnEnemyDied;

    /// <summary>Raised whenever health changes: (current, max). Boss overrides to announce it too.</summary>
    public event Action<int, int> OnHealthChanged;

    /// <summary>
    /// Raise hook for OnHealthChanged. C# forbids invoking an event declared in
    /// another type, so a subclass that announces extra health changes (BossEnemy's
    /// phase switch) calls this protected method instead — the Template-Method way.
    /// </summary>
    protected void NotifyHealthChanged()
    {
        OnHealthChanged?.Invoke(Health, startHealth);
    }

    /// <summary>
    /// Applies damage. At 0 HP the enemy dies — Die() (virtual, the shared
    /// death ritual) which for a pooled enemy means Return-to-pool.
    /// </summary>
    public virtual void TakeDamage(int amount)
    {
        health -= amount;
        Debug.Log($"[Enemy] '{name}' took {amount} damage → HP: {health}");

        if (IsAlive && health > 0)
        {
            OnHealthChanged?.Invoke(health, startHealth);
        }

        if (health <= 0)
        {
            Die();
        }
    }

    /// <summary>
    /// The enemy's death ritual: stop firing, mark dead, announce the event, and
    /// RETURN to the pool — pooled objects are recycled, NOT Destroy'd. Listeners
    /// (ApplicationController) run BEFORE Return so they see a live object.
    /// </summary>
    public override void Die()
    {
        StopFiring();
        base.Die(); // sets IsAlive = false + logs
        OnEnemyDied?.Invoke(this);
        SingletonMono<ApplicationController>.CurrentSafe?.ObjectPool.Return(this);
    }

    /// <summary>
    /// Pool "Get" hook — make this enemy ready for use.
    /// Resets health to startHealth, and (re)starts the firing loop.
    /// </summary>
    public override void Init()
    {
        base.Init();
        health = startHealth;

        // Despawn line: camera bottom edge minus a margin scaled to the sprite, so an
        // enemy that finishes its movement (or drifts past the screen) is recycled
        // instead of pooling clones forever. Computed once per spawn (§2.6). The boss
        // overrides UpdateDespawn and never reaches this line.
        SpriteRenderer sr = CameraHelper.FindSprite(gameObject);
        despawnY = mainCamera != null
            ? mainCamera.ViewportToWorldPoint(new Vector3(0.5f, 0f, 1f)).y - CameraHelper.GetDespawnMarginBelow(mainCamera) - (sr != null ? sr.bounds.size.y : 1f)
            : float.MinValue;

        StopFiring();
        StartFiring();
    }

    /// <summary>
    /// Pool "Return" hook — stop + reset per-object state. The firing loop must
    /// be cancelled BEFORE the object is deactivated (a running async chain on a
    /// deactivated object is a classic Unity leak).
    /// </summary>
    public override void ResetObject()
    {
        StopFiring();
        health = startHealth;
        base.ResetObject();
    }

    /// <summary>
    /// Start the delayed firing loop. Public so spawn paths can call it after
    /// Instantiate. Awaitable + CancellationToken (teacher's task-10 shape):
    /// fires once every `fireInterval` seconds, self-terminates on death.
    /// </summary>
    public virtual void StartFiring()
    {
        if (firingCts != null) return; // already firing
        if (weapon == null || weapon.BulletPrefab == null)
        {
            Debug.LogWarning("[Enemy] '" + name + "' has no weapon assigned — it will not fire.");
            return;
        }

        firingCts = new CancellationTokenSource();
        // .Coroutine() does not exist in this Unity version (separate assembly); the
        // shared AsyncRunner MonoBehaviour starts our plain-C# loop (§2.4/§2.5).
        AsyncRunner.Current?.Run(FireLoopAsync(firingCts.Token), firingCts.Token);
    }

    /// <summary>Stops the firing loop and clears the token source.</summary>
    private void StopFiring()
    {
        if (firingCts != null)
        {
            firingCts.Cancel();
            firingCts.Dispose();
            firingCts = null;
        }
    }

    /// <summary>
    /// The firing loop: wait `fireInterval`, shoot, repeat while the enemy is
    /// still alive + active. Cancellation throws OperationCanceledException out
    /// of every await — caught here as the expected exit path.
    /// </summary>
    private async Awaitable FireLoopAsync(CancellationToken token)
    {
        try
        {
            // Small initial delay so the first shot isn't instant on spawn.
            await Awaitable.WaitForSecondsAsync(fireInterval, token);

            while (IsAlive && IsActive && !token.IsCancellationRequested)
            {
                Shoot();
                await Awaitable.WaitForSecondsAsync(fireInterval, token);
            }
        }
        catch (OperationCanceledException)
        {
            // Expected when the enemy dies / returns to pool.
        }
    }

    /// <summary>
    /// Fire ONE bullet from the pool, owned by THIS enemy.
    /// The SAME Bullet class the player uses — the OWNER is what makes it an
    /// "enemy bullet".
    /// </summary>
    public virtual void Shoot()
    {
        if (weapon == null || weapon.BulletPrefab == null) return;

        // The pool keys on the GameObject prefab and resolves the ROOT Bullet component internally.
        Bullet b = SingletonMono<ApplicationController>.CurrentSafe?.ObjectPool.Get<Bullet>(weapon.BulletPrefab);
        if (b == null) return;

        // Spawn slightly offset from the enemy along the aim direction
        // (bullets fly down for enemy shots by default).
        Vector2 aim = GetAimDirection();
        Vector3 spawnPos = transform.position + (Vector3)(aim.normalized * 0.5f);
        b.transform.position = spawnPos;
        b.SetOwnerAndDamage(this, weapon.GetDamageForLevel(1)); // owner = this enemy
    }

    /// <summary>
    /// Movement hook. The base implementation is a no-op — concrete enemies
    /// implement their own pattern (via MovementPatterns + their own
    /// SOMovementParameters asset), and the boss will override decisively.
    /// </summary>
    protected virtual void Move()
    {
    }

    /// <summary>
    /// Direction this enemy aims its shots. Virtual so the boss (and any
    /// special enemy) can override; the default aims straight down.
    /// </summary>
    protected virtual Vector2 GetAimDirection()
    {
        return Vector2.down;
    }

    /// <summary>
    /// Firing hook (kept for backward compat). The REAL firing loop is
    /// StartFiring/StopFiring. Subclasses that need a one-shot Fire can still
    /// override this.
    /// </summary>
    public virtual void Fire()
    {
        Shoot();
    }

    /// <summary>
    /// What it means for THIS enemy to touch something.
    /// A BULLET hitting the enemy: the bullet handles its own side (it damages
    /// us through our public API and returns itself to the pool) — so the
    /// enemy just lets it be. Touching the PLAYER: the player handles its own
    /// hit response (react to the other, act on yourself).
    /// </summary>
    protected override void OnCollision(SpaceObject other)
    {
        // Intentionally empty: collision effects flow through each
        // object's own handler (react to the other, act on yourself).
    }

    /// <summary>
    /// Off-screen recycling rule, checked every frame by the concrete enemies'
    /// Update (they all call Move; this rides along). An enemy BELOW its despawn
    /// line has left the play area for good: it Deactivates + returns to the pool.
    /// This is NOT a death — no score, no drop, no explosion: memory hygiene only.
    /// Boss overrides UpdateDespawn (it hovers on screen) so it never self-recycles.
    /// </summary>
    protected void UpdateDespawn()
    {
        if (!IsActive || !IsAlive) return;
        if (transform.position.y < despawnY)
        {
            Deactivate();
            SingletonMono<ApplicationController>.CurrentSafe?.ObjectPool.Return(this);
        }
    }

    /// <summary>Guarantees the firing loop is stopped if the GameObject is destroyed.</summary>
    protected virtual void OnDestroy()
    {
        StopFiring();
    }
}
