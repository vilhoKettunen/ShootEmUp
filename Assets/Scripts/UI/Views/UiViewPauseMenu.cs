using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Pause menu view (spec UI: Pause view). Buttons route to ApplicationController:
///   Resume → unpause + hide this view
///   New Game → hard-reset the session back to the main menu
///   Quit     → quit the application
///
/// The view never decides game state (§2.7): it forwards clicks; the controller
/// owns what pause/resume/reset MEAN (input gate, AudioListener, pool cleanup).
/// </summary>
public class UiViewPauseMenu : UiView
{
    [Header("Pause Menu Buttons")]
    public Button ButtonResume;
    public Button ButtonNewGame;
    public Button ButtonQuit;

    protected override void Awake()
    {
        base.Awake();
        DefaultState = State.Hidden; // shown only via ApplicationController.TogglePause()

        if (ButtonResume != null) ButtonResume.onClick.AddListener(HandleResume);
        if (ButtonNewGame != null) ButtonNewGame.onClick.AddListener(HandleNewGame);
        if (ButtonQuit != null) ButtonQuit.onClick.AddListener(HandleQuit);
    }

    /// <summary>Unpause and close the menu.</summary>
    private void HandleResume()
    {
        // CurrentSafe: buttons can still be clicked after Play stops, when the hub is
        // already destroyed — Instance would return null and NRE (§2.5 robustness).
        SingletonMono<ApplicationController>.CurrentSafe?.ResumeGame();
        Hide();
    }

    /// <summary>Abort the session: reset everything, back to the main menu.</summary>
    private void HandleNewGame()
    {
        SingletonMono<ApplicationController>.CurrentSafe?.ReturnToMenu();
    }

    /// <summary>Quit the application (same route as the main menu).</summary>
    private void HandleQuit()
    {
        SingletonMono<ApplicationController>.CurrentSafe?.QuitGame();
    }
}
