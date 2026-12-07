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

    /// <summary>Scene camera, cached once in Awake (§2.6). Used by the despawn rule.
    /// protected so a subclass that measures against the view (BossEnemy) can read the SAME
    /// cached reference instead of calling Camera.main again.</summary>
    protected Camera mainCamera;

    /// <summary>Sprite renderer for bounds + on-screen checks — cached once in Awake (§2.6).
    /// protected for the same reason: BossEnemy derives its patrol band from these bounds and
    /// must not re-Find the sprite on every pool Get.</summary>
    protected SpriteRenderer spriteRenderer;

    /// <summary>World-space Y below which this enemy is recycled to the pool — computed
    /// once per pool Get from the camera + sprite bounds, never per frame (§2.6).</summary>
    private float despawnY;

    /// <summary>Side-edge exit lines (X) for enemies whose patterns travel sideways
    /// (zigzag diagonals); also computed once per spawn (§2.6).</summary>
    private float exitMinX;
    private float exitMaxX;

    /// <summary>Seconds an enemy may sit visibly on screen WITHOUT MOVING before it is
    /// force-recycled (0 = never). Safety net only: with sane movement data every enemy reaches an
    /// exit edge, so this should never fire (§memory hygiene: nothing lives in play forever).</summary>
    [SerializeField] private float stuckRecycleSeconds = 14f;

    /// <summary>Counts visible-on-screen time for the stuck guard; reset on Init AND whenever the
    /// object makes progress toward an edge (see UpdateDespawn round 8).</summary>
    private float stuckTimer;

    /// <summary>Furthest-left / furthest-right X and lowest Y seen since this enemy was activated.
    /// The stuck guard compares against these: any outward movement resets its clock, so the timer
    /// measures MOTIONLESSNESS instead of lifetime (round 8: enemies vanished on a timer). Reset in
    /// Init() to the spawn position (§2.6 — plain floats, no lookups).</summary>
    private float furthestLeftX;
    private float furthestRightX;
    private float lowestY;

    /// <summary>True while this enemy's CENTER is inside the camera view — updated
    /// ONCE per frame here (the shared Update), so wave pacing can wait for enemies
    /// that have actually LEFT the screen without scanning the world per frame (§2.6).</summary>
    public bool IsOnScreen { get; private set; } = true;

    /// <summary>
    /// Initialize health from the serialized startHealth on object creation.
    /// This runs for BOTH pool-spawned enemies (Init() also sets it) and
    /// directly-instantiated enemies. Without this, health defaults to 0 and the
    /// enemy dies on the first hit.
    /// </summary>
    protected virtual void Awake()
    {
        health = startHealth;
        spriteRenderer = CameraHelper.FindSprite(gameObject); // once (§2.6)
        // FIXED 2026-12-07 round 6b: Camera.main may be null in Awake when the hub boots
        // before this scene's camera exists — re-resolve lazily (a rare Find, once per
        // spawn at most, never per frame §2.6) so the recycle gate can never silently die.
        if (mainCamera == null) mainCamera = Camera.main;
    }

    /// <summary>
    /// Shared frame tick for EVERY enemy (concrete subclasses no longer own Update —
    /// they override the virtual Move instead). Order matters: move, then update the
    /// on-screen flag, then the recycle rule. One Update in one place (§2.7).
    /// </summary>
    private void Update()
    {
        Move();

        if (mainCamera == null) mainCamera = Camera.main; // lazy once (§2.6)

        if (mainCamera != null)
        {
            IsOnScreen = CameraHelper.SpriteBoundsInCameraView(spriteRenderer, mainCamera);

            // FIXED 2026-12-07 round 7 ("enemies still do not despawn outside the play area"):
            // the recycle lines were computed ONCE in Init from whatever camera existed then.
            // If boot ran before the scene camera, or a fallback camera was used, those lines
            // never matched the REAL view and objects drifted forever. Recomputing here is pure
            // arithmetic on cached references (camera position/size + sprite bounds) — no Find,
            // no GetComponent (§2.6) — so the gate always tracks the actual visible rectangle.
            Vector3 camCenter = mainCamera.transform.position;
            float halfHeight = spriteRenderer != null ? spriteRenderer.bounds.extents.y : 0.5f;
            float halfWidth = spriteRenderer != null ? spriteRenderer.bounds.extents.x : 0.5f;
            despawnY = camCenter.y - mainCamera.orthographicSize - halfHeight;
            exitMinX = camCenter.x - mainCamera.orthographicSize * mainCamera.aspect - halfWidth;
            exitMaxX = camCenter.x + mainCamera.orthographicSize * mainCamera.aspect + halfWidth;
        }

        UpdateDespawn();
    }

    private CancellationTokenSource firingCts;

    /// <summary>Read access to the firing token for subclasses (BossEnemy's loops use its
    /// Token). C# lets a subclass declare a second private field of the same name —
    /// field shadowing — and then StopFiring() below could only cancel the base one, so
    /// the boss's loops would keep firing on a deactivated pooled instance. One owner,
    /// one cleanup (§2.7).</summary>
    protected CancellationTokenSource FiringTokenSource => firingCts;

    /// <summary>Create the firing token if not firing yet; returns null when it failed.</summary>
    protected CancellationTokenSource EnsureFiringToken()
    {
        if (firingCts != null) return null; // already firing
        firingCts = new CancellationTokenSource();
        return firingCts;
    }

    /// <summary>Cancel + dispose the token. Protected so BossEnemy's StopFiringLoops()
    /// stops the base loop too — one owner, one cleanup (§2.7).</summary>
    protected void StopFiring()
    {
        if (firingCts != null)
        {
            firingCts.Cancel();
            firingCts.Dispose();
            firingCts = null;
        }
    }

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
    /// FIXED 2026-12-07 round 8: dead/inactive enemies take NO damage at all. SpaceObject raises
    /// its collision hook from BOTH OnTriggerEnter2D and OnCollisionEnter2D, and several bullets can
    /// overlap one enemy in the same physics step — each of them used to subtract HP and call Die()
    /// again. The second Die() re-raised OnEnemyDied (score counted twice) and returned an object
    /// that was already queued, and the boss bar kept sliding past zero ("HP: -1") long after the
    /// kill — which is also why the boss fight never ended cleanly (§2.3 state decides, not order).
    /// </summary>
    public virtual void TakeDamage(int amount)
    {
        if (!IsActive || !IsAlive) return; // one kill per life: later hits land on nothing

        health -= amount;
        Debug.Log($"[Enemy] '{name}' took {amount} damage → HP: {health}");

        if (health > 0)
        {
            OnHealthChanged?.Invoke(health, startHealth);
        }

        if (health <= 0)
        {
            health = 0; // never report or display a negative HP (§2.7 presentation clamps at 0)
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

        // Recycle lines, computed once per spawn from camera + sprite bounds (§2.6).
        // Bottom: center below bottom edge − own height = fully out of view (the old
        // extra margin kept invisible enemies counting as "on screen" for pacing).
        // Sides: patterns that travel sideways (zigzag diagonals) exit left/right too.
        // The boss hovers inside its band and never crosses these lines.
        if (spriteRenderer == null) spriteRenderer = CameraHelper.FindSprite(gameObject); // once (§2.6)
        SpriteRenderer sr = spriteRenderer;
        float halfHeight = sr != null ? sr.bounds.extents.y : 0.5f;
        float halfWidth = sr != null ? sr.bounds.extents.x : 0.5f;
        if (mainCamera != null)
        {
            Vector3 center = mainCamera.transform.position;
            float halfViewHeight = mainCamera.orthographicSize;
            float halfViewWidth = mainCamera.orthographicSize * mainCamera.aspect;
            despawnY = center.y - halfViewHeight - halfHeight;
            exitMinX = center.x - halfViewWidth - halfWidth;
            exitMaxX = center.x + halfViewWidth + halfWidth;
        }
        else
        {
            // FIXED 2026-12-07 round 7: no usable camera must NEVER mean "never recycle".
            // The old MinValue/MaxValue pair disabled the gate entirely — exactly how enemies
            // ended up parked hundreds of units below the view, blocking wave pacing.
            despawnY = -30f;
            exitMinX = -40f;
            exitMaxX = 40f;
        }

        IsOnScreen = true; // just spawned above the top edge: treat as "still in play"
        stuckTimer = 0f;   // fresh spawn: the stuck-recycle clock starts now

        // Round 8: seed the progress extremes at the spawn position so the very first frames count
        // as motionless only if the object truly does not move. Without seeding, furthestLeftX would
        // start at 0 and an enemy spawning far right would "progress" instantly forever.
        Vector3 spawn = transform.position;
        furthestLeftX = spawn.x;
        furthestRightX = spawn.x;
        lowestY = spawn.y;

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
        if (weapon == null || weapon.BulletPrefab == null)
        {
            Debug.LogWarning("[Enemy] '" + name + "' has no weapon assigned — it will not fire.");
            return;
        }

        // EnsureFiringToken returns null when a token already exists: "already firing".
        CancellationTokenSource cts = EnsureFiringToken();
        if (cts == null) return;

        // .Coroutine() does not exist in this Unity version (separate assembly); the
        // shared AsyncRunner MonoBehaviour starts our plain-C# loop (§2.4/§2.5).
        AsyncRunner.Current?.Run(FireLoopAsync(cts.Token), cts.Token);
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
    /// Off-screen recycling rule, checked every frame by the shared Update above.
    /// An enemy has left the play area for good once its CENTER drops below the
    /// bottom edge minus its own half-height (fully outside the view) OR it drifts
    /// past a side edge: Deactivate + return to the pool. The old rule added a big
    /// extra margin below the camera, so recycled enemies kept counting as "on
    /// screen" long after they were invisible — wave pacing waits on THIS line now.
    /// This is NOT a death — no score, no drop, no explosion: memory hygiene only.
    /// The boss hovers inside its band and never crosses any edge, so it never
    /// self-recycles. A "stuck" enemy (its pattern loops forever inside the view —
    /// e.g. the Target hover) is force-recycled after stuckRecycleSeconds so a wave
    /// can never block pacing forever (§memory: nothing lives off-play indefinitely).
    /// </summary>
    protected void UpdateDespawn()
    {
        if (!IsActive || !IsAlive) return;

        Vector3 pos = transform.position;
        if (pos.y < despawnY || pos.x < exitMinX || pos.x > exitMaxX)
        {
            Deactivate();
            SingletonMono<ApplicationController>.CurrentSafe?.ObjectPool.Return(this);
            return;
        }

        // Progress bookkeeping: outward movement in either axis counts as progress (cached floats,
        // comparisons only — no lookups §2.6). FIXED 2026-12-07 round 8: the stuck clock used to run
        // on elapsed time alone, so an enemy that was still visibly flying got deleted 14s after
        // spawn ("enemies disappear on a timer, not by position"). It now counts only while the
        // object makes NO PROGRESS toward an edge, so fly-throughs, sine wiggles and zigzags are
        // never touched; only an object parked at its destination forever is recycled.
        bool progressed = pos.x < furthestLeftX || pos.x > furthestRightX || pos.y < lowestY;
        if (pos.x < furthestLeftX) furthestLeftX = pos.x;
        if (pos.x > furthestRightX) furthestRightX = pos.x;
        if (pos.y < lowestY) lowestY = pos.y;

        // Stuck guard: visible AND motionless for stuckRecycleSeconds. The Boss hovers inside its
        // band for the whole fight and is EXCLUDED — it must survive until killed, and boss-fight
        // pacing waits for its death on purpose (§2.7).
        if (stuckRecycleSeconds > 0f && IsOnScreen && !(this is BossEnemy))
        {
            stuckTimer = progressed ? 0f : stuckTimer + Time.deltaTime;
            if (stuckTimer >= stuckRecycleSeconds)
            {
                Debug.Log("[Enemy] '" + name + "' stayed on screen WITHOUT MOVING for " +
                    stuckRecycleSeconds + "s — recycling to keep wave pacing moving.");
                Deactivate();
                SingletonMono<ApplicationController>.CurrentSafe?.ObjectPool.Return(this);
            }
        }
    }

    /// <summary>Guarantees the firing loop is stopped if the GameObject is destroyed.</summary>
    protected virtual void OnDestroy()
    {
        StopFiring();
    }
}
