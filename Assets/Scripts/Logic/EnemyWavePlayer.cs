using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

/// <summary>
/// Plays ONE wave grid: reads the texture pixels (bottom row first, left to
/// right), resolves each non-black pixel through the pool ColorID map and
/// spawns that prefab above the camera. The teacher's task-8 algorithm verbatim,
/// plus a CancellationToken so returning to menu aborts cleanly (§2.4: plain C#
/// service — dependencies injected in the constructor, nothing "found").
///
/// Awaitable (Unity 6 async) instead of coroutines: no MonoBehaviour needed and
/// every await cooperates with the token, so Cancel() stops the WHOLE chain — a
/// coroutine would keep running on a deactivated object.
/// </summary>
public class EnemyWavePlayer
{
    private readonly ObjectPool pool;
    private readonly Camera camera;
    private readonly SOPoolSpaceObjects poolConfig;

    /// <summary>Lap speed ramp: multiplies RowInterval (lower = faster waves).</summary>
    public float IntervalScale { get; set; } = 1f;

    /// <summary>World-space horizontal gap kept between spawns of the SAME row, so a
    /// grid row reads as a formation instead of one clump ("too close" bug). The wave
    /// grid alone cannot guarantee this: adjacent filled cells land on adjacent slots.</summary>
    public float MinSpawnSpacing { get; set; } = 1.2f;

    /// <summary>Raised for every object this player spawns from the pool.
    /// ApplicationController subscribes: lap speed ramp + death subscriptions.</summary>
    public event Action<SpaceObject> OnSpawned;

    /// <summary>Fires when ANY active gameplay object (enemy/obstacle/pickup/bullet)
    /// leaves play — killed or recycled off-screen. WaveManager listens to pace waves:
    /// "next wave only after everything of this one is cleared or despawned" (§2.7:
    /// the player reports facts, the manager decides pacing). Backed by a field so
    /// owners can RAISE it too (C# forbids invoking another type's event — same rule
    /// that gave Enemy.NotifyHealthChanged).</summary>
    private event Action OnActiveObjectLeftBacking;
    public event Action OnActiveObjectLeft
    {
        add => OnActiveObjectLeftBacking += value;
        remove => OnActiveObjectLeftBacking -= value;
    }

    /// <summary>Raise hook for owners (ApplicationController): one call per object
    /// leaving play, from the pool's Return choke point and from enemy deaths.</summary>
    public void NotifyObjectLeft() => OnActiveObjectLeftBacking?.Invoke();

    /// <summary>Watchdog threshold for the boss-fight wait (seconds). A real fight has
    /// bullets flying constantly and drops drifting out; 30 s of NOTHING means a stuck
    /// object, not a fight.</summary>
    public const float BossStallWarnSeconds = 30f;

    /// <summary>Hard cap for the wait-for-clear loop (seconds). A stuck object must
    /// never freeze the endless loop forever.</summary>
    /// <summary>Hard cap on the wave-clear wait. FIXED 2026-12-07 round 8b (verifier D1): it was
    /// 20s, shorter than a Dropper's own travel (24 units at 2.5/s = 9.6s) plus its motionless-recycle
    /// window (20s), so a wave containing a parked dropper ALWAYS ended on this cap and logged a
    /// warning instead of clearing honestly. 45s still guarantees the chain can never freeze while
    /// leaving real pacing room (§memory hygiene: waits are bounded, never infinite).</summary>
    public const float MaxClearWaitSeconds = 45f;

    public EnemyWavePlayer(ObjectPool pool, Camera camera, SOPoolSpaceObjects poolConfig)
    {
        this.pool = pool;
        this.camera = camera;
        this.poolConfig = poolConfig;
    }

    /// <summary>Gameplay objects (Enemy / Obstacle / Collectable — NOT bullets: they
    /// stream constantly and are not wave content). Counted from the pool's own
    /// registry, so nothing "finds" objects in the scene (§2.5 + §2.6).</summary>
    public int ActiveGameplayCount()
    {
        List<SpaceObject> active = pool.EnumerateActive();
        int count = 0;
        for (int i = 0; i < active.Count; i++)
        {
            SpaceObject so = active[i];
            if (so is Enemy || so is Obstacle || so is Collectable) count++;
        }
        return count;
    }

    /// <summary>True when every ACTIVE gameplay object has left the camera view: the
    /// wave grid may have finished spawning while enemies are still flying — waiting
    /// for THIS (not just for deaths) is what "cleared or off the screen" means.</summary>
    public bool AllGameplayOffScreen()
    {
        List<SpaceObject> active = pool.EnumerateActive();
        for (int i = 0; i < active.Count; i++)
        {
            SpaceObject so = active[i];
            if (!(so is Enemy || so is Obstacle || so is Collectable)) continue;

            // Objects publish their own on-screen flag, updated once per frame in
            // their Update (§2.6). Effects are excluded above: explosions outlive waves.
            bool onScreen = so switch
            {
                Enemy enemy => enemy.IsOnScreen,
                Obstacle obstacle => obstacle.IsOnScreen,
                Collectable collectable => collectable.IsOnScreen,
                _ => true, // unknown gameplay type: assume still in play (conservative)
            };
            if (onScreen) return false;
        }
        return true;
    }

    /// <summary>Wait until no gameplay object remains ACTIVE, or nothing is left ON
    /// SCREEN, or the hard cap expires. Polls on the OnActiveObjectLeft event and a
    /// PollTickSeconds fallback timer — never per frame (§2.6).</summary>
    public async Awaitable WaitForWaveClearAsync(CancellationToken token)
    {
        // FIXED 2026-12-07 round 6b (verifier): the cap summed POLL TICKS, not elapsed
        // time — every event wake added 0.25s too, so a busy wave "hit the cap" in far
        // less than 20 real seconds and logged spam. Measure real game time instead: a
        // paused frame delta is 0, so the wait simply freezes with the game (§pause).
        float waited = 0f;
        float lastRealTime = Time.time;
        while (!token.IsCancellationRequested && ActiveGameplayCount() > 0 && !AllGameplayOffScreen())
        {
            // Either signal wakes us: an object left play, or a short poll tick.
            await WaitForEitherAsync(token);
            waited += Time.time - lastRealTime;
            lastRealTime = Time.time;
            if (waited >= MaxClearWaitSeconds)
            {
                Debug.LogWarning("[EnemyWavePlayer] Wave-clear wait hit the " + MaxClearWaitSeconds +
                    "s cap with objects still active — continuing anyway.");
                return;
            }
        }
    }

    /// <summary>Wait for the NEXT of: an object leaving play, or a poll tick.
    /// Built on AwaitableCompletionSource (Unity 6000.5 has no ParallelWhenAnyAsync):
    /// whichever handler fires first completes the shared source; both handlers clean
    /// themselves up in finally so no subscription leaks (§2.7). The tick is NOT started
    /// through AsyncRunner: a nested Run inside another Run coroutine can deadlock on
    /// Unity 6's coroutine scheduling (observed 2026-12-07 as "nothing happens after the
    /// boss" — the boss-fight wait never woke). AwaitableCompletionSource.SetResult is
    /// documented main-thread-only, and we ARE on the main thread: fire it directly.</summary>
    private async Awaitable WaitForEitherAsync(CancellationToken token)
    {
        AwaitableCompletionSource source = new AwaitableCompletionSource();

        Action leftHandler = () => source.TrySetResult();
        OnActiveObjectLeft += leftHandler;
        try
        {
            // Race: the event handler may complete the source before the await below
            // yields — that is fine, TrySetResult + an already-completed Awaitable just
            // returns. The tick awaits with the token so cancellation flows through.
            Awaitable tick = Awaitable.WaitForSecondsAsync(PollTickSeconds, token);
            while (!source.Awaitable.IsCompleted && !tick.IsCompleted && !token.IsCancellationRequested)
            {
                await Awaitable.NextFrameAsync(token);
            }
            if (token.IsCancellationRequested) token.ThrowIfCancellationRequested();
        }
        finally
        {
            OnActiveObjectLeft -= leftHandler; // symmetry even on cancellation
        }
    }

    /// <summary>Poll interval for the clear waits: events wake them instantly; this is
    /// only the safety tick so IsOnScreen changes are noticed too (§2.6 — not per frame).</summary>
    public const float PollTickSeconds = 0.25f;

    /// <summary>Boss-fight pacing: wait until NOTHING gameplay is active anymore — the
    /// boss fight ends only when the boss DIES (it hovers inside its band and never
    /// self-recycles), so this is effectively "wait for the kill". The pool itself is
    /// the source of truth: it reports every Return through OnObjectReturned, which
    /// wakes this wait. Drops drift down and recycle on their own; bullets are excluded.</summary>
    public async Awaitable WaitForBossFightClearAsync(CancellationToken token)
    {
        // FIXED 2026-12-07 ("nothing happens after the boss"): this wait had NO cap, and
        // one straggler that never leaves play froze the lap chain forever — silently,
        // because AsyncRunner only ever saw an incomplete task. Two safety nets now:
        //  a) BossEnemy.OnEnemyDied ALWAYS forwards NotifyObjectLeft (ApplicationController
        //     unsubscribes BEFORE Die() runs, so without this hook the boss's own death
        //     was invisible to pacing — that is exactly what hung lap 2).
        //  b) A generous watchdog: if nothing left play for BossStallWarnSeconds, log the
        //     culprits and continue anyway. The game must never freeze in silence.
        // FIXED 2026-12-07 round 6b (verifier): the stall clock summed POLL TICKS and never
        // RESET when objects actually left play — a busy fight reported "stalled 30s".
        // Real game time now, reset on every genuine count-decrease beat.
        float sinceLastLeft = 0f;
        float lastRealTime = Time.time;
        int lastCount = ActiveGameplayCount();
        while (!token.IsCancellationRequested && ActiveGameplayCount() > 0)
        {
            await WaitForEitherAsync(token);
            int count = ActiveGameplayCount();
            if (count == 0) return;

            sinceLastLeft += Time.time - lastRealTime;
            lastRealTime = Time.time;
            if (count < lastCount) sinceLastLeft = 0f; // progress: the clock restarts
            lastCount = count;

            if (sinceLastLeft >= BossStallWarnSeconds)
            {
                Debug.LogWarning("[EnemyWavePlayer] Boss-fight wait stalled " + BossStallWarnSeconds +
                    "s with no object leaving play — active: " + DescribeActive() + ". Continuing anyway.");
                return;
            }
        }
    }

    /// <summary>Name + position of each active gameplay object — the diagnostic that
    /// turns "the game froze" into "THIS object never left play" (§2.6: runs only on the
    /// watchdog path, never per frame).</summary>
    private string DescribeActive()
    {
        List<SpaceObject> active = pool.EnumerateActive();
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        for (int i = 0; i < active.Count; i++)
        {
            SpaceObject so = active[i];
            if (!(so is Enemy || so is Obstacle || so is Collectable)) continue;
            sb.Append(so.name).Append('@').Append(so.transform.position).Append("; ");
        }
        return sb.Length == 0 ? "none" : sb.ToString();
    }

    /// <summary>
    /// Play one wave: delay, then spawn row by row. Returns when the grid is done.
    /// Throws OperationCanceledException when the token fires (WaveManager catches it).
    /// </summary>
    public async Awaitable PlayWave(EnemyWave wave, CancellationToken token)
    {
        if (wave == null || wave.WaveTexture == null)
        {
            Debug.LogWarning("[EnemyWavePlayer] Wave has no texture — skipped.");
            return;
        }

        await Awaitable.WaitForSecondsAsync(wave.DelayBeforeWave, token);

        Color32[] pixels = wave.WaveTexture.GetPixels32(); // row-major from BOTTOM-left
        int width = wave.WaveTexture.width;
        int height = wave.WaveTexture.height;

        for (int y = 0; y < height; y++)
        {
            token.ThrowIfCancellationRequested();

            SpawnRow(pixels, y, width, height);

            await Awaitable.WaitForSecondsAsync(wave.RowInterval * IntervalScale, token);
        }
    }

    /// <summary>
    /// One row of the grid: for each non-black pixel find the prefab registered
    /// with that ColorID and spawn it at a spread position above the camera.
    /// </summary>
    private void SpawnRow(Color32[] pixels, int row, int width)
    {
        // One-row wave: every spawn enters at the classic off-screen top edge.
        SpawnRow(pixels, row, width, 1);
    }

    /// <summary>
    /// One row of the grid: for each non-black pixel find the prefab registered
    /// with that ColorID and spawn it at a spread position. `totalRows` is the wave's
    /// row count — it drives the per-row entry height (CameraHelper.GetSpawnRowY).
    /// </summary>
    private void SpawnRow(Color32[] pixels, int row, int width, int totalRows)
    {
        // Count non-empty cells so CameraHelper spreads THIS row across the screen.
        int count = 0;
        for (int x = 0; x < width; x++)
        {
            Color32 c = pixels[row * width + x];
            if (c.r != 0 || c.g != 0 || c.b != 0) count++;
        }
        if (count == 0) return;

        int slot = 0;
        float lastX = float.NegativeInfinity;
        for (int x = 0; x < width; x++)
        {
            Color32 colorID = pixels[row * width + x];
            if (colorID.r == 0 && colorID.g == 0 && colorID.b == 0) continue; // black = empty

            GameObject prefab = FindPrefabByColor(colorID);
            if (prefab == null)
            {
                Debug.LogWarning("[EnemyWavePlayer] No pool prefab registered for ColorID " + colorID + " — cell skipped.");
                slot++;
                continue;
            }

            SpaceObject obj = pool.Get<SpaceObject>(prefab);
            if (obj == null) { slot++; continue; }

            SpriteRenderer sr = CameraHelper.FindSprite(obj.gameObject);
            Vector3 pos = CameraHelper.GetSpawnPositionAbove(sr, camera, slot, count);

            // Round 7: rows of the same wave enter at different heights so enemies spread
            // over more rows in the enlarged view instead of stacking in one band (§2.6 —
            // pure arithmetic per spawn event, no lookups).
            pos.y = CameraHelper.GetSpawnRowY(camera, sr, row, totalRows);

            // Anti-clump: keep at least MinSpawnSpacing between neighbours in this row.
            pos.x = Mathf.Max(pos.x, lastX + MinSpawnSpacing);

            // Stay inside the camera view even after spacing pushes (Hard preset fills
            // 5 cells per row; a naive push could shove the last spawn off-screen right).
            // Plane math (§2.6-safe, once per row): half-width around the camera's own x.
            if (camera != null)
            {
                float halfWidth = camera.orthographicSize * camera.aspect;
                pos.x = Mathf.Min(pos.x, camera.transform.position.x + halfWidth - MinSpawnSpacing * 0.5f);
            }
            lastX = pos.x;

            obj.transform.position = pos;

            // Re-arm movement origins AFTER placement: Enemy/Collectable Init()
            // capture spawnOrigin for their prefab-carried movement SOs, so the
            // spawn point must already be set (Get ran Init at pool position).
            obj.Init();

            OnSpawned?.Invoke(obj); // AC: speed ramp + subscriptions for this spawn
            slot++;
        }
    }

    /// <summary>ColorID → prefab lookup through the pool CONFIG asset (no runtime Find).</summary>
    private GameObject FindPrefabByColor(Color32 colorID)
    {
        foreach (PoolEntry entry in poolConfig.PoolObjects)
        {
            Color32 registered = entry.colorID;
            registered.a = 255; // same alpha-forcing the pool uses on registration
            if (registered.Equals(colorID)) return entry.prefab;
        }
        return null;
    }
}
