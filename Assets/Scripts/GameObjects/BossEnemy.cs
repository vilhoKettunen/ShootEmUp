using System;
using System.Threading;
using UnityEngine;

/// <summary>
/// THE boss enemy — the spec-mandated extension of Enemy ("different enough to
/// justify a BossEnemy class"). The base Enemy fires ONE bullet straight down on
/// a fixed interval and moves in one pattern; the boss needs MULTI-PATTERN,
/// PHASED behavior, so three things are overridden (the review talking points):
///
///   Move()        — Target entry to its hover point, then a bounded horizontal
///                   Patrol across the top of the screen (never leaves the visible
///                   band — clamped to camera-derived bounds). Phase 2 widens + speeds it.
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
    [Tooltip("Horizontal bounded Patrol after arriving (amplitude = half sweep width, frequency = sweeps/second).")]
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

    /// <summary>Bounded patrol band, computed ONCE per pool Get from the camera +
    /// sprite bounds (§2.6): the boss sweep can never leave this X range, so it
    /// always stays inside the playable area where the player can see it.</summary>
    private float patrolMinX = float.MinValue;
    private float patrolMaxX = float.MaxValue;

    /// <summary>Hover height ABOVE the vertical screen midpoint (fraction of the
    /// visible half-height), so the player can actually fly up and shoot it.</summary>
    [SerializeField] private float hoverAboveMidpoint = 0.5f;

    /// <summary>Safety margin (world units) between the sprite and the screen edge.</summary>
    [SerializeField] private float screenEdgeMargin = 0.4f;

    /// <summary>startHealth cached here for the phase threshold + boss-bar max.</summary>
    private int startHealthValue;

    // NOTE 2026-12-07: this class used to declare its OWN `firingCts` field. Enemy's one was
    // private, so C# silently gave the boss a SECOND field of the same name (field shadowing) —
    // Enemy.StopFiring() could only cancel the base token and the boss's two loops kept firing
    // on a deactivated pooled instance. The token is now owned by Enemy and reached through the
    // protected FiringTokenSource / EnsureFiringToken() accessors: one owner, one cleanup (§2.7).

    protected override void Awake()
    {
        base.Awake(); // seeds health from startHealth AND caches the camera (§2.6)
        // FIXED 2026-12-07 round 8: this class used to declare its own `mainCamera` field because
        // the base one was private — that hid the inherited member (CS0108) and meant two cameras
        // were cached for one object. Enemy.mainCamera is now protected, so the boss reads the
        // single reference the base already resolved.
        if (mainCamera == null) mainCamera = Camera.main; // lazy once (§2.6)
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

            // FIXED 2026-12-07 ("boss does not stay on the screen"): the traverse is now a
            // BOUNDED Patrol around a CENTER inside the visible band, not a Sine travel.
            // The hover center comes from the camera's top area (not from the spawn X —
            // a single-cell wave spawns at viewport 0.9, far right), and the sweep width
            // is derived from the actual visible band so any aspect ratio works (§2.6:
            // one computation per pool Get, never per frame).
            Camera cam = mainCamera ?? Camera.main;
            // FIXED 2026-12-07 round 8 (§2.6 tidy): the base Enemy already caches spriteRenderer
            // in Awake, so re-Finding the sprite on every pool Get was a repeated lookup for nothing.
            SpriteRenderer sr = spriteRenderer ?? CameraHelper.FindSprite(gameObject);
            float minX, maxX;
            if (cam != null && CameraHelper.TryGetHorizontalBand(cam, sr, screenEdgeMargin, out minX, out maxX))
            {
                patrolMinX = minX;
                patrolMaxX = maxX;

                // Hover line: FIXED 2026-12-07 (the boss sat at the BOTTOM of the screen).
                // The old formula read the camera's TOP edge through ViewportToWorldPoint
                // at z=1 while the camera sits far behind the gameplay plane (z=-30) — that
                // projects the point deep in FRONT of the camera, i.e. way below the visible
                // top (ortho cameras project along +z from their own plane). Correct math:
                // top edge = cam.transform.position.y + orthographicSize; hover = midpoint plus a
                // fraction of the half-height, so the boss always flies above the middle.
                float halfHeight = sr != null ? sr.bounds.extents.y : 1.5f;
                float topY = cam.transform.position.y + cam.orthographicSize;
                float midY = cam.transform.position.y;
                float hoverY = midY + (topY - midY) * Mathf.Clamp01(hoverAboveMidpoint);
                hoverPoint = new Vector2((minX + maxX) * 0.5f, hoverY - halfHeight);

                float distance = (hoverPoint - spawnOrigin).magnitude;
                entryDuration = entryMovement.Speed > 0f ? distance / entryMovement.Speed : 0f;
                initialized = true;
            }
            else
            {
                // No camera to measure against: keep the old spawn-relative hover and an
                // unbounded band — better a moving boss than no boss, and it logs honestly.
                patrolMinX = float.MinValue;
                patrolMaxX = float.MaxValue;
                float distance = entryMovement.TargetOffset.magnitude;
                entryDuration = entryMovement.Speed > 0f ? distance / entryMovement.Speed : 0f;
                initialized = true;
                Debug.LogWarning("[BossEnemy] No main camera found — patrol bounds unavailable, boss may drift off screen.");
            }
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
        // Patrol() returns a DELTA around hoverPoint and is BOUNDED (no linear travel):
        // the boss sweeps left-right forever, never walking off screen (§2.4 pure math).
        Vector2 pos = hoverPoint + MovementPatterns.Patrol(traverseMovement, traverseTime);

        if (InPhaseTwo)
        {
            // Phase 2: sweep further and faster around the same hover point.
            float extra = traverseMovement.Amplitude * 0.6f
                * MathF.Sin(2f * MathF.PI * traverseMovement.Frequency * 1.5f * traverseTime);
            pos.x += extra;
        }

        // Hard safety clamp: even a mis-authored amplitude can never push the boss
        // outside the visible band measured at Init (§2.6 — bounds cached, applied here).
        pos.x = Mathf.Clamp(pos.x, patrolMinX, patrolMaxX);
        transform.position = pos;
    }

    /// <summary>Per-frame movement lives in the BASE Enemy.Update (it calls this
    /// Move, then tracks on-screen state + despawn). BossEnemy owns ONLY its
    /// phased pattern (§2.7) — no second Update here.</summary>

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

    /// <summary>Two concurrent firing loops (volley+aimed, plus radial in phase 2).
    /// The token comes from the BASE class so base cleanup cancels these loops too.</summary>
    public override void StartFiring()
    {
        CancellationTokenSource cts = EnsureFiringToken();
        if (cts == null) return; // already firing
        CancellationToken token = cts.Token;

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

    /// <summary>Stops both loops by cancelling the BASE token, so base and boss loops
    /// share one lifetime. Cancel flows through every await (token pattern).</summary>
    private void StopFiringLoops()
    {
        StopFiring(); // protected in Enemy — cancels + disposes the single token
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
