using System;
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

    public EnemyWavePlayer(ObjectPool pool, Camera camera, SOPoolSpaceObjects poolConfig)
    {
        this.pool = pool;
        this.camera = camera;
        this.poolConfig = poolConfig;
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

            SpawnRow(pixels, y, width);

            await Awaitable.WaitForSecondsAsync(wave.RowInterval * IntervalScale, token);
        }
    }

    /// <summary>
    /// One row of the grid: for each non-black pixel find the prefab registered
    /// with that ColorID and spawn it at a spread position above the camera.
    /// </summary>
    private void SpawnRow(Color32[] pixels, int row, int width)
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

            // Anti-clump: keep at least MinSpawnSpacing between neighbours in this row.
            pos.x = Mathf.Max(pos.x, lastX + MinSpawnSpacing);

            // Stay inside the camera view even after spacing pushes (Hard preset fills
            // 5 cells per row; a naive push could shove the last spawn off-screen right).
            if (camera != null)
            {
                Vector3 center = camera.ViewportToWorldPoint(new Vector3(0.5f, 1f, 1f));
                float halfWidth = camera.orthographicSize * camera.aspect;
                pos.x = Mathf.Min(pos.x, center.x + halfWidth - MinSpawnSpacing * 0.5f);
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
