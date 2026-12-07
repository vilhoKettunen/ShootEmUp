using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Game Over view (spec UI: Game Over view). Shown by ApplicationController when
/// the last life is lost. Displays the final score + lap reached, and routes
/// buttons to the controller:
///   Main Menu → reset session back to the menu
///   Quit      → quit the application
/// </summary>
public class UiViewGameOver : UiView
{
    [Header("Game Over Buttons")]
    [SerializeField] private Button ButtonMainMenu;
    [SerializeField] private Button ButtonQuit;

    [Header("Result Texts")]
    [SerializeField] private TextMeshProUGUI finalScoreText;
    [SerializeField] private TextMeshProUGUI lapText;

    protected override void Awake()
    {
        DefaultState = State.Hidden; // shown only via ApplicationController.GameOver() — set BEFORE base.Awake()
        base.Awake();

        if (ButtonMainMenu != null) ButtonMainMenu.onClick.AddListener(HandleMainMenu);
        if (ButtonQuit != null) ButtonQuit.onClick.AddListener(HandleQuit);
    }

    /// <summary>Push the session result when the controller shows this view. The second value is the
    /// number of waves the player fought in this run (ApplicationController counts wave starts, boss
    /// included) — not WaveManager's lap counter, which StopWaves() zeroes during cleanup.</summary>
    public void ShowResult(long score, int waves)
    {
        if (finalScoreText != null) finalScoreText.text = "Final score: " + score.ToString("D7");
        if (lapText != null) lapText.text = "You survived " + waves + " wave" + (waves == 1 ? "" : "s");
    }

    /// <summary>Reset the session and return to the main menu.</summary>
    private void HandleMainMenu()
    {
        // CurrentSafe: this view stays clickable after Play stops, when the hub is
        // destroyed — Instance returns null then and would NRE (§2.5 robustness).
        SingletonMono<ApplicationController>.CurrentSafe?.ReturnToMenu();
    }

    /// <summary>Quit the application.</summary>
    private void HandleQuit()
    {
        SingletonMono<ApplicationController>.CurrentSafe?.QuitGame();
    }
}
