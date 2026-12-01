using System;
using System.Threading;
using UnityEngine;

/// <summary>
/// THE boss enemy — the spec-mandated extension of Enemy ("different enough to
/// justify a BossEnemy class"). The base Enemy fires ONE bullet straight down on
/// a fixed interval and moves in one pattern; the boss needs MULTI-PATTERN,
/// PHASED behavior, so three things are overridden (the review talking points):
///
///   Move()        — Target entry to its hover point, then a Sine traverse across
///                   the top of the screen. Phase 2 raises amplitude + frequency.
///   StartFiring() — two concurrent Awaitable loops with a CancellationToken
///                   (teacher's task-10 firing shape): phase 1 = fan volley of 5
///                   @1.5s + aimed shot @2.5s; phase 2 = same at ×1.5 rate PLUS a
///                   radial burst of 8 bullets @3s.
///   TakeDamage()  — switches to phase 2 at ≤ half HP and announces Health so the
///                   HUD boss bar tracks it.
///
/// All numbers live in serialized fields (prefab data §2.8); pooled like every
/// enemy: Init() restores full HP + phase 1, so the same instance serves every lap.
/// </summary>
public class BossEnemy : Enemy
{
    [Header("Boss movement")]
    [Tooltip("Entry move from spawn to the hover point (pattern Target).")]
    [SerializeField] private SOMovementParameters entryMovement;
    [Tooltip("Horizontal Sine traverse after arriving (amplitude/frequency = phase 1).")]
    [SerializeField] private SOMovementParameters traverseMovement;

    [Header("Boss firing — phase 1")]
    [Tooltip("Weapon for the fan volley (bullets fan around the aim direction).")]
    [SerializeField] private SOWeaponSpecs volleyWeapon;
    [Tooltip("Weapon for the aimed shot at the player.")]
    [SerializeField] private SOWeaponSpecs aimedWeapon;
    [Tooltip("Seconds between fan volleys (phase 1).")]
    [SerializeField] private float volleyInterval = 1.5f;
    [Tooltip("Seconds between aimed shots (phase 1).")]
    [SerializeField] private float aimedInterval = 2.5f;
    [Tooltip("How many bullets in the fan volley.")]
    [SerializeField] private int volleyCount = 5;
    [Tooltip("Total fan spread in degrees across the volley.")]
    [SerializeField] private float volleySpreadDegrees = 40f;

    [Header("Boss firing — phase 2 (at half HP)")]
    [Tooltip("Weapon for the radial burst.")]
    [SerializeField] private SOWeaponSpecs radialWeapon;
    [Tooltip("Seconds between radial bursts (phase 2 only).")]
    [SerializeField] private float radialInterval = 3f;
    [Tooltip("Bullets in the radial burst (evenly angled).")]
    [SerializeField] private int radialCount = 8;
    [Tooltip("Phase-2 fire-rate multiplier on volley/aimed intervals.")]
    [SerializeField] private float phaseTwoRateScale = 1.5f;

    /// <summary>True after the boss crossed its half-HP threshold.</summary>
    public bool InPhaseTwo { get; private set; }

    private Vector2 spawnOrigin;
    private Vector2 hoverPoint;
    private float entryDuration;   // seconds the Target entry takes (so we know when it is done)
    private float elapsed;
    private bool initialized;

    /// <summary>startHealth cached here for the phase threshold + boss-bar max.</summary>
    private int startHealthValue;

    private CancellationTokenSource firingCts;
    protected override void Awake()
    {
        base.Awake(); // seeds health from startHealth
        startHealthValue = startHealth; // protected field in Enemy (§2.3 type access, no reflection)
    }

    /// <summary>Pool "Get" hook — full HP, phase 1, fresh entry move, firing restarted.</summary>
    public override void Init()
    {
        base.Init(); // resets HP + would start base firing (weapon null → logs-and-skips)
        InPhaseTwo = false;
        elapsed = 0f;
        spawnOrigin = transform.position;

        if (entryMovement != null)
        {
            hoverPoint = spawnOrigin + entryMovement.TargetOffset;
            float distance = entryMovement.TargetOffset.magnitude;
            entryDuration = entryMovement.Speed > 0f ? distance / entryMovement.Speed : 0f;
            initialized = true;
        }
        else
        {
            Debug.LogWarning("[BossEnemy] '" + name + "' has no entry movement assigned — it will hover at spawn.");
        }

        StartFiring();
    }

    /// <summary>Pool "Return" hook — stop firing loops + reset phase state.</summary>
    public override void ResetObject()
    {
        StopFiringLoops();
        InPhaseTwo = false;
        initialized = false;
        elapsed = 0f;
        base.ResetObject();
    }

    /// <summary>
    /// Entry (Target) → hold → Sine traverse around the hover point. The sine
    /// clock restarts at arrival so the traverse always starts mid-wave.
    /// </summary>
    protected override void Move()
    {
        if (!initialized || !IsActive) return;

        elapsed += Time.deltaTime * SpeedScale; // lap ramp scales entry speed too

        if (elapsed <= entryDuration)
        {
            transform.position = MovementPatterns.MoveToTarget(entryMovement, elapsed, spawnOrigin);
            return;
        }

        if (traverseMovement == null) return;

        float traverseTime = elapsed - entryDuration;
        // Sine() returns a DELTA (pure function of t); hoverPoint is the origin (§2.4).
        Vector2 pos = hoverPoint + MovementPatterns.Sine(traverseMovement, traverseTime);

        if (InPhaseTwo)
        {
            // Phase 2: sweep further and faster around the same hover point.
            Vector2 perpendicular = new Vector2(-traverseMovement.Direction.y, traverseMovement.Direction.x);
            float extra = traverseMovement.Amplitude * 0.6f
                * MathF.Sin(2f * MathF.PI * traverseMovement.Frequency * 1.5f * traverseTime);
            pos += perpendicular * extra;
        }

        transform.position = pos;
    }

    /// <summary>Per-frame: advance entry/traverse (same Update shape as the other enemies).</summary>
    private void Update()
    {
        Move();
    }

    /// <summary>Override: phase-2 traverse is wider + faster (data stays in the SO; code scales it).</summary>
    protected override Vector2 GetAimDirection()
    {
        Vector2 playerPos = PlayerController.CurrentPosition;
        Vector2 aim = playerPos - (Vector2)transform.position;
        return aim.sqrMagnitude > 0.01f ? aim.normalized : Vector2.down;
    }

    /// <summary>
    /// TakeDamage override: base damage math, then the phase switch at ≤ half HP.
    /// Announces Health through OnHealthChanged so the boss bar updates (the base
    /// Enemy only announces on death).
    /// </summary>
    public override void TakeDamage(int amount)
    {
        int before = Health;
        base.TakeDamage(amount); // clamps, logs, Die() at 0

        if (!InPhaseTwo && IsAlive && Health <= startHealthValue / 2)
        {
            InPhaseTwo = true;
            Debug.Log("[BossEnemy] '" + name + "' entered PHASE 2 at HP " + Health);
        }

        if (IsAlive && Health != before)
        {
            NotifyHealthChanged(); // Enemy's raise hook — events cannot be invoked cross-type (§ inheritance rules)
        }
    }

    /// <summary>Two concurrent firing loops (volley+aimed, plus radial in phase 2).</summary>
    public override void StartFiring()
    {
        if (firingCts != null) return; // already firing
        firingCts = new CancellationTokenSource();
        CancellationToken token = firingCts.Token;

        // .Coroutine() does not exist in this Unity version (separate assembly); the
        // shared AsyncRunner MonoBehaviour starts both loops (§2.4/§2.5).
        // AsyncRunner.Current, not Instance (§2.5 robustness): these loops start from
        // fire timers that can tick during Play teardown, when the runner GameObject
        // is already destroyed — Instance would log a quit warning and hand back null,
        // NRE-ing the enemy's Shoot(). Current returns null quietly; Run() below then
        // never starts, which is exactly right for a dying enemy.
        AsyncRunner.Current?.Run(VolleyAndAimLoopAsync(token), token);
        AsyncRunner.Current?.Run(RadialLoopAsync(token), token);
    }

    /// <summary>
    /// The boss fires from its THREE weapon assets (volley/aimed/radial), never
    /// the base single-weapon loop — so the base Shoot() is silenced here.
    /// </summary>
    public override void Shoot()
    {
    }

    /// <summary>Stops both loops. Cancel flows through every await (token pattern).</summary>
    private void StopFiringLoops()
    {
        if (firingCts != null)
        {
            firingCts.Cancel();
            firingCts.Dispose();
            firingCts = null;
        }
    }

    /// <summary>Loop 1: fan volley + aimed shot, both faster in phase 2.</summary>
    private async Awaitable VolleyAndAimLoopAsync(CancellationToken token)
    {
        try
        {
            while (IsAlive && IsActive && !token.IsCancellationRequested)
            {
                float scale = InPhaseTwo ? phaseTwoRateScale : 1f;

                if (volleyWeapon != null)
                {
                    FireFan(volleyWeapon, volleyCount, volleySpreadDegrees);
                }

                await Awaitable.WaitForSecondsAsync(volleyInterval / scale, token);

                if (aimedWeapon != null)
                {
                    ShootWithWeapon(aimedWeapon, GetAimDirection());
                }

                await Awaitable.WaitForSecondsAsync(aimedInterval / scale, token);
            }
        }
        catch (OperationCanceledException)
        {
            // Expected when the boss dies / returns to pool.
        }
    }

    /// <summary>Loop 2: radial burst — phase 2 only.</summary>
    private async Awaitable RadialLoopAsync(CancellationToken token)
    {
        try
        {
            while (IsAlive && IsActive && !token.IsCancellationRequested)
            {
                if (InPhaseTwo && radialWeapon != null)
                {
                    FireRadial(radialWeapon, radialCount);
                }

                await Awaitable.WaitForSecondsAsync(radialInterval, token);
            }
        }
        catch (OperationCanceledException)
        {
            // Expected when the boss dies / returns to pool.
        }
    }

    /// <summary>Fan volley: `count` bullets rotated around the aim direction.</summary>
    private void FireFan(SOWeaponSpecs weapon, int count, float spreadDegrees)
    {
        Vector2 aim = GetAimDirection();
        float half = (count - 1) * (spreadDegrees / Mathf.Max(1, count - 1)) / 2f;

        for (int i = 0; i < count; i++)
        {
            float angle = -half + i * (spreadDegrees / Mathf.Max(1, count - 1));
            ShootWithWeapon(weapon, Quaternion.Euler(0f, 0f, angle) * aim);
        }
    }

    /// <summary>Radial burst: evenly angled bullets in all directions.</summary>
    private void FireRadial(SOWeaponSpecs weapon, int count)
    {
        for (int i = 0; i < count; i++)
        {
            float angle = 360f / count * i;
            ShootWithWeapon(weapon, Quaternion.Euler(0f, 0f, angle) * Vector2.up);
        }
    }

    /// <summary>
    /// Fire ONE bullet of a given weapon along a given aim. Same pooled Bullet
    /// class as everything else — owner routing (§2.3) makes it an enemy bullet.
    /// </summary>
    private void ShootWithWeapon(SOWeaponSpecs weapon, Vector2 aim)
    {
        if (weapon == null || weapon.BulletPrefab == null) return;

        Bullet b = SingletonMono<ApplicationController>.CurrentSafe?.ObjectPool.Get<Bullet>(weapon.BulletPrefab);
        if (b == null) return;

        b.transform.position = transform.position + (Vector3)(aim.normalized * 0.7f);
        b.SetOwnerAndDamage(this, weapon.GetDamageForLevel(1));
    }

    /// <summary>Guarantees the firing loops stop if the object is destroyed.</summary>
    protected override void OnDestroy()
    {
        StopFiringLoops();
        base.OnDestroy();
    }
}
