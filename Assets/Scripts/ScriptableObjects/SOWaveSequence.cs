using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The level definitions as a data asset (teacher's task-8 SOWaveSequence).
/// Loaded from Resources by ApplicationController, so any scene can boot it
/// (§2.5 — nothing depends on scene content).
///
/// In our procedural twist the runtime waves are GENERATED textures; this asset
/// holds the defaults (RowInterval / DelayBeforeWave) plus an optional authored
/// sequence that overrides generation when rows are filled in by hand — the
/// teacher's own "wave data without the editor" option stays open.
/// </summary>
[CreateAssetMenu(fileName = "WaveSequence", menuName = "Game/Wave Sequence", order = 4)]
public class SOWaveSequence : ScriptableObject
{
    [Header("Waves (optional authored sequence — empty = fully procedural)")]
    [SerializeField] private List<EnemyWave> waves = new List<EnemyWave>();

    /// <summary>Read-only view of the authored wave list.</summary>
    public IReadOnlyList<EnemyWave> Waves => waves;

    [Header("Procedural defaults (used when Waves is empty)")]
    [SerializeField] private float defaultRowInterval = 0.5f;
    [SerializeField] private float defaultDelayBeforeWave = 3f;

    /// <summary>Default seconds between spawn rows for generated waves.</summary>
    public float DefaultRowInterval => defaultRowInterval;
    /// <summary>Default delay before each generated wave.</summary>
    public float DefaultDelayBeforeWave => defaultDelayBeforeWave;
}
