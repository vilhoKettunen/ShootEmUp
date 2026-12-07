using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Difficulty selection view (our addition between menu and gameplay). Three
/// preset buttons fill a WaveDifficultySettings object with base values, two
/// sliders tweak it further, and Start hands the settings to ApplicationController.
///
/// Identity by pool ColorIDs (§2.3): the spawnable list is built from the pool
/// CONFIG asset (SOPoolSpaceObjects) — rows in menu order, tougher types last, so
/// the lap ramp shifting weight toward later entries matches the design. No
/// prefab references and no tags anywhere; the view produces plain C# data only.
/// </summary>
public class UiViewDifficulty : UiView
{
    [Header("Preset Buttons")]
    [SerializeField] private Button ButtonEasy;
    [SerializeField] private Button ButtonNormal;
    [SerializeField] private Button ButtonHard;

    [Header("Tuning Sliders")]
    [Tooltip("Spawn density: expected filled cells per row (1..8).")]
    [SerializeField] private Slider densitySlider;
    [Tooltip("Normal waves before the boss wave of each lap (5..10, spec range).")]
    [SerializeField] private Slider wavesPerLapSlider;

    [Header("Labels")]
    [SerializeField] private TextMeshProUGUI presetLabel;

    [Header("Start")]
    [SerializeField] private Button ButtonStart;

    /// <summary>The settings this view is editing — handed to StartNewGame(settings).</summary>
    private WaveDifficultySettings settings = WaveDifficultySettings.CreateNormal();

    protected override void Awake()
    {
        DefaultState = State.Hidden; // shown by ApplicationController after "New Game" — set BEFORE base.Awake()
        base.Awake();

        if (ButtonEasy != null) ButtonEasy.onClick.AddListener(() => ApplyPreset(WaveDifficultySettings.Preset.Easy));
        if (ButtonNormal != null) ButtonNormal.onClick.AddListener(() => ApplyPreset(WaveDifficultySettings.Preset.Normal));
        if (ButtonHard != null) ButtonHard.onClick.AddListener(() => ApplyPreset(WaveDifficultySettings.Preset.Hard));

        if (densitySlider != null)
        {
            densitySlider.minValue = 1f;
            densitySlider.maxValue = 8f;
            densitySlider.onValueChanged.AddListener(v => settings.CellsPerRow = v);
        }
        if (wavesPerLapSlider != null)
        {
            wavesPerLapSlider.minValue = 5f;
            wavesPerLapSlider.maxValue = 10f; // spec: boss after 5-10 waves
            wavesPerLapSlider.onValueChanged.AddListener(v => settings.WavesPerLap = Mathf.RoundToInt(v));
        }

        if (ButtonStart != null) ButtonStart.onClick.AddListener(HandleStart);

        ApplyPreset(WaveDifficultySettings.Preset.Normal); // sane defaults on open
    }

    /// <summary>Preset → base values, sliders snap to them.</summary>
    private void ApplyPreset(WaveDifficultySettings.Preset preset)
    {
        settings = WaveDifficultySettings.Create(preset);
        if (densitySlider != null) densitySlider.value = settings.CellsPerRow;
        if (wavesPerLapSlider != null) wavesPerLapSlider.value = settings.WavesPerLap;
        if (presetLabel != null) presetLabel.text = "Preset: " + preset;
    }

    /// <summary>Hand the finished settings to the controller and start the session.</summary>
    private void HandleStart()
    {
        ApplicationController controller = SingletonMono<ApplicationController>.CurrentSafe;
        if (controller == null) return; // click landed outside a live session (§2.5)
        settings.Types = BuildSpawnTypesFromPoolConfig(controller.PoolSpaceObjects);
        controller.StartNewGame(settings);
    }

    /// <summary>
    /// Spawnable types come from the pool CONFIG asset rows (ColorID + prefab),
    /// in menu order. Enemies first (Vulture, Falcon, Zigzag, Dropper, Tank —
    /// tougher last), obstacles near the end so laps shift weight toward them.
    /// Rows with alpha-0 colorID are skipped (not registered).
    /// </summary>
    private static WaveSpawnType[] BuildSpawnTypesFromPoolConfig(SOPoolSpaceObjects config)
    {
        if (config == null) return System.Array.Empty<WaveSpawnType>();

        // Menu order = spawn weights per type. Tougher types listed LAST.
        string[] menuOrder = { "EnemyVulture", "EnemyFalcon", "EnemyZigzag", "EnemyDropper", "EnemyTank", "Obstacle" };
        float[] weights = { 1f, 1f, 0.8f, 0.5f, 0.35f, 0.3f };

        System.Collections.Generic.List<WaveSpawnType> types = new System.Collections.Generic.List<WaveSpawnType>();
        for (int i = 0; i < menuOrder.Length; i++)
        {
            foreach (PoolEntry entry in config.PoolObjects)
            {
                if (entry.prefab == null || entry.colorID.a == 0) continue;
                if (entry.prefab.name != menuOrder[i]) continue;

                Color32 id = entry.colorID;
                id.a = 255; // same alpha-forcing the pool uses on registration
                types.Add(new WaveSpawnType(id, weights[i]));
                break;
            }
        }
        return types.ToArray();
    }
}
