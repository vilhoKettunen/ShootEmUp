using System;
using UnityEngine; // Color32 only — a plain struct.

/// <summary>
/// What the difficulty menu produces and what WaveManager consumes (plain C#
/// §2.4 — pure data, no Unity lifecycle, lives in memory for one session only).
///
/// The preset buttons fill this object; the menu's sliders/fields then tweak it.
/// It carries pool ColorIDs (identity by data §2.3), NOT prefab references — so
/// the generator and manager never know what a prefab is.
/// </summary>
[Serializable]
public class WaveDifficultySettings
{
    /// <summary>Named presets, mapped to base values in Create* below.</summary>
    public enum Preset { Easy, Normal, Hard }

    /// <summary>Spawnable types in menu order (tougher types listed last — the lap ramp shifts weight toward them).</summary>
    public WaveSpawnType[] Types = Array.Empty<WaveSpawnType>();

    /// <summary>Expected filled cells per row (spawn density).</summary>
    public float CellsPerRow = 3f;

    /// <summary>Normal waves before the boss wave of each lap (spec allows 5-10).</summary>
    public int WavesPerLap = 6;

    /// <summary>Preset label for logging/HUD.</summary>
    public Preset SelectedPreset = Preset.Normal;

    public static WaveDifficultySettings Create(Preset preset)
    {
        WaveDifficultySettings s = new WaveDifficultySettings { SelectedPreset = preset };
        switch (preset)
        {
            // Tuned 2026-12-01 after play-test: Normal halved so the field has room to
            // move; Easy sits below it, Hard keeps the original wall-of-ships feel.
            case Preset.Easy:
                s.CellsPerRow = 1f;
                s.WavesPerLap = 5;
                break;
            case Preset.Hard:
                s.CellsPerRow = 4f;
                s.WavesPerLap = 8;
                break;
            default: // Normal
                s.CellsPerRow = 2f;
                s.WavesPerLap = 6;
                break;
        }
        return s;
    }

    public static WaveDifficultySettings CreateNormal() => Create(Preset.Normal);
}
