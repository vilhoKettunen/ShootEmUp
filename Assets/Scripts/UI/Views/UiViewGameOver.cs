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
    public Button ButtonMainMenu;
    public Button ButtonQuit;

    [Header("Result Texts")]
    [SerializeField] private TextMeshProUGUI finalScoreText;
    [SerializeField] private TextMeshProUGUI lapText;

    protected override void Awake()
    {
        base.Awake();
        DefaultState = State.Hidden; // shown only via ApplicationController.GameOver()

        if (ButtonMainMenu != null) ButtonMainMenu.onClick.AddListener(HandleMainMenu);
        if (ButtonQuit != null) ButtonQuit.onClick.AddListener(HandleQuit);
    }

    /// <summary>Push the session result when the controller shows this view.</summary>
    public void ShowResult(long score, int lap)
    {
        if (finalScoreText != null) finalScoreText.text = "Final score: " + score.ToString("D7");
        if (lapText != null) lapText.text = "You survived to wave group " + lap;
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
