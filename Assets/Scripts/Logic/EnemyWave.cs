using System;
using UnityEngine; // Texture2D only — the wave grid IS a texture in the teacher's pipeline.

/// <summary>
/// One wave DEFINITION (plain C# §2.4, [Serializable] so it can live inside the
/// SOWaveSequence asset). Follows the teacher's task-8 reference exactly:
///   WaveTexture     — grid image; color = pool ColorID; BLACK = empty cell
///   RowInterval     — seconds between rows (bottom row spawns first)
///   DelayBeforeWave — seconds before the wave starts
/// Lap scaling (RowInterval * speed ramp) is applied by EnemyWavePlayer, not here.
/// </summary>
[Serializable]
public class EnemyWave
{
    [Tooltip("Grid texture: each pixel's RGB matches a PoolEntry ColorID; black = empty cell.")]
    public Texture2D WaveTexture;

    [Tooltip("Seconds between spawn rows (bottom row first).")]
    public float RowInterval = 0.5f;

    [Tooltip("Delay before this wave starts spawning.")]
    public float DelayBeforeWave = 3f;
}
