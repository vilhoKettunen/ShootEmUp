using System;
using UnityEngine; // Color32 only — a plain struct, like Vector2 in MovementPatterns.

/// <summary>
/// One spawnable cell type the WaveGenerator can place: a pool ColorID + how
/// likely it is (weight). Plain C# data (§2.4) passed INTO the generator by the
/// difficulty view / presets — the generator stays engine-free and testable.
///
/// Identity is the Color32 registered in SOPoolSpaceObjects (§2.3: colors/data,
/// never tags or prefab references leak into the generator).
/// </summary>
[Serializable]
public class WaveSpawnType
{
    /// <summary>The PoolEntry ColorID of the prefab to spawn for this cell.</summary>
    public Color32 ColorID;

    /// <summary>Relative chance vs. the other types (weights are normalized).</summary>
    public float Weight = 1f;

    public WaveSpawnType() { }

    public WaveSpawnType(Color32 colorID, float weight)
    {
        ColorID = colorID;
        Weight = weight;
    }
}
