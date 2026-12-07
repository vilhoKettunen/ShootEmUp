using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

/// <summary>
/// Runs the endless wave sequence (plain C# §2.4, driven by ApplicationController):
///   lap = [generated waves 1..N] → fixed boss wave → next lap, harder.
///
/// Lap ramp per main.md "jatkuu vaikeampana": RowInterval ×0.8 (floor 0.25s),
/// enemy SpeedScale ×1.15 (cap 2×), weights shifted toward the tougher types.
///
/// Decoupling (§2.7): the manager knows nothing about UI or game state — it only
/// raises OnWaveStarted / OnBossWaveStarted / OnLapFinished; ApplicationController
/// listens and pushes HUD/music/etc. Cancellation (§ teacher's task-10 pattern):
/// a CancellationTokenSource flows through every await so StopWaves() aborts the
/// whole chain (Cancel() alone cannot stop a nested Awaitable chain).
/// </summary>
public class WaveManager
{
    /// <summary>Raised when a normal wave starts (lap is 1-based, index within lap).</summary>
    public event Action<int, int> OnWaveStarted;
    /// <summary>Raised when the boss wave of a lap starts.</summary>
    public event Action<int> OnBossWaveStarted;
    /// <summary>Raised when the boss wave's grid has fully spawned (boss is on screen).</summary>
    public event Action<int> OnLapFinished;

    private readonly EnemyWavePlayer player;
    private readonly SOWaveSequence sequenceAsset;
    private readonly System.Random random;

    private CancellationTokenSource cts;
    private WaveDifficultySettings settings;
    private Texture2D bossTexture; // generated once from the boss ColorID, reused every lap

    /// <summary>Current lap (1-based). 0 before StartWaves / after StopWaves.</summary>
    public int CurrentLap { get; private set; }

    /// <summary>Enemy speed multiplier for the current lap (enemies read this on Init).</summary>
    public float SpeedScale { get; private set; } = 1f;

    /// <summary>Waves per lap from the settings.</summary>
    public int WavesPerLap => settings != null ? Mathf.Clamp(settings.WavesPerLap, 1, 10) : 6;

    public WaveManager(EnemyWavePlayer player, SOWaveSequence sequenceAsset, int seed)
    {
        this.player = player;
        this.sequenceAsset = sequenceAsset;
        random = new System.Random(seed); // seeded → reproducible "scripted" waves
    }

    /// <summary>
    /// Start the endless loop for a fresh session. Restarts cleanly if already
    /// running (StartNewGame from Game Over calls this again).
    /// </summary>
    public void StartWaves(WaveDifficultySettings newSettings, Color32 bossColorID)
    {
        StopWaves();

        settings = newSettings ?? WaveDifficultySettings.CreateNormal();
        CurrentLap = 1;
        SpeedScale = 1f;
        player.IntervalScale = 1f;
        bossTexture = WaveGenerator.GenerateBossWave(bossColorID);

        cts = new CancellationTokenSource();
        // .Coroutine() does not exist in this Unity version (separate assembly).
        // WaveManager stays plain C# (§2.4); AsyncRunner — a singleton MonoBehaviour —
        // hosts the lap chain and cancels it with our token (§2.5: no scene dependency).
        AsyncRunner.Instance.Run(RunLapsAsync(cts.Token), cts.Token);
    }

    /// <summary>Abort the wave loop (menu / game over). Safe to call anytime.</summary>
    public void StopWaves()
    {
        if (cts != null)
        {
            cts.Cancel();
            cts.Dispose();
            cts = null;
        }
        CurrentLap = 0;
    }

    /// <summary>
    /// The lap loop. Awaitable + token instead of a coroutine: no MonoBehaviour,
    /// and cancellation flows through every await.
    /// </summary>
    private async Awaitable RunLapsAsync(CancellationToken token)
    {
        try
        {
            while (!token.IsCancellationRequested)
            {
                int lap = CurrentLap;

                if (sequenceAsset != null && sequenceAsset.Waves.Count > 0)
                {
                    // Authored sequence path: play the asset's waves, then the boss.
                    int authoredIndex = 1;
                    foreach (EnemyWave authored in sequenceAsset.Waves)
                    {
                        OnWaveStarted?.Invoke(lap, authoredIndex); // (lap, wave index within lap)
                        authoredIndex++;
                        await player.PlayWave(authored, token);
                        // Wave pacing (user rule 2026-12-07): the NEXT wave starts only
                        // after this one's objects are all killed or have left the screen.
                        await player.WaitForWaveClearAsync(token);
                    }
                }
                else
                {
                    // Procedural path: generate each wave from settings + seed.
                    for (int i = 0; i < WavesPerLap; i++)
                    {
                        EnemyWave wave = GenerateLapWave(lap, i);
                        OnWaveStarted?.Invoke(lap, i + 1);
                        await player.PlayWave(wave, token);
                        await player.WaitForWaveClearAsync(token); // same rule (§2.7)

                        // The grid is native memory: once its pixels have been read the
                        // texture has no further use, and the GC does NOT release a
                        // Texture2D — Object.Destroy does. Without this an endless game
                        // leaks one texture per wave forever (plain C# still owns Unity
                        // object lifetimes when it creates UnityEngine.Object instances).
                        if (wave.WaveTexture != null)
                        {
                            UnityEngine.Object.Destroy(wave.WaveTexture);
                            wave.WaveTexture = null;
                        }
                    }
                }

                // Boss: fixed final wave of every lap (spec: boss after 5-10 waves).
                OnBossWaveStarted?.Invoke(lap);
                await player.PlayWave(BossWave(), token);
                // Nothing else spawns while the boss is on screen (§2.4 note below):
                // wait until the fight itself ends — the boss leaves play by dying,
                // so waiting for zero active gameplay objects IS waiting for the kill.
                await player.WaitForBossFightClearAsync(token);
                OnLapFinished?.Invoke(lap);

                RampDifficulty();
                CurrentLap++;
            }
        }
        catch (OperationCanceledException)
        {
            // Expected on StopWaves — the session ended, nothing to report.
        }
    }

    /// <summary>One generated normal wave with lap-shifted weights.</summary>
    private EnemyWave GenerateLapWave(int lap, int index)
    {
        WaveSpawnType[] shifted = ShiftWeightsTowardTough(settings.Types, lap);
        Texture2D texture = WaveGenerator.GenerateWave(random, shifted, settings.CellsPerRow);

        return new EnemyWave
        {
            WaveTexture = texture,
            // Difficulty scales the row pacing too (user tuning 2026-12-01: half-density
            // Easy needs breathing room): Easy rows arrive at ×1.5 of the asset default,
            // Hard at ×0.75. The lap ramp multiplies on top of this (§"jatkuu vaikeampana").
            RowInterval = (sequenceAsset != null ? sequenceAsset.DefaultRowInterval : 0.5f) * PacingForPreset(),
            DelayBeforeWave = index == 0
                ? (sequenceAsset != null ? sequenceAsset.DefaultDelayBeforeWave : 3f)
                : 1f, // short gap between waves inside a lap
        };
    }

    /// <summary>Row-pacing multiplier per preset — pure data mapping (§2.4).</summary>
    private float PacingForPreset()
    {
        switch (settings.SelectedPreset)
        {
            case WaveDifficultySettings.Preset.Easy: return 1.5f;
            case WaveDifficultySettings.Preset.Hard: return 0.75f;
            default: return 1f;
        }
    }

    /// <summary>The boss wave entry (fixed grid, slightly longer delay to build tension).</summary>
    private EnemyWave BossWave()
    {
        return new EnemyWave
        {
            WaveTexture = bossTexture,
            RowInterval = 0.5f,
            DelayBeforeWave = 2f,
        };
    }

    /// <summary>Lap ramp: faster rows + faster enemies (capped).</summary>
    private void RampDifficulty()
    {
        // Rows come faster each lap, floored at 0.25s of effective spacing; enemy
        // speed ramps ×1.15 per lap, capped at 2× (spec: "jatkuu vaikeampana").
        player.IntervalScale = Mathf.Max(player.IntervalScale * 0.8f, 0.25f);
        SpeedScale = Mathf.Min(SpeedScale * 1.15f, 2f);
    }

    /// <summary>
    /// Each lap shifts weight toward the LATER entries of the type list (the
    /// tougher types by menu order), capped so Easy never becomes impossible.
    /// </summary>
    private static WaveSpawnType[] ShiftWeightsTowardTough(WaveSpawnType[] baseTypes, int lap)
    {
        WaveSpawnType[] result = new WaveSpawnType[baseTypes.Length];
        float shift = 1f + (lap - 1) * 0.25f;

        for (int i = 0; i < baseTypes.Length; i++)
        {
            // Entries near the end of the list get multiplied by `shift`; earlier ones shrink slightly.
            float factor = i >= baseTypes.Length / 2 ? shift : Mathf.Max(0.5f, 1f - (lap - 1) * 0.1f);
            result[i] = new WaveSpawnType(baseTypes[i].ColorID, baseTypes[i].Weight * factor);
        }
        return result;
    }
}
