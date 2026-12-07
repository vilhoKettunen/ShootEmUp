using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The main menu view. Wires its buttons to the ApplicationController:
///   - New Game → hide this menu + start a new game session.
///   - Quit     → quit the application.
/// </summary>
public class UiViewMainMenu : UiView
{
    [Header("Main Menu Buttons")]
    [SerializeField] private Button ButtonNewGame;
    [SerializeField] private Button ButtonQuit;

    protected override void Awake()
    {
        base.Awake();

        // Null-guarded (§2.5): if a button ref were ever cleared in the editor, an
        // NRE here would abort UIController.Init's ForEach and silently skip every
        // remaining view row — the "empty screen" failure mode. Log instead.
        if (ButtonNewGame != null) ButtonNewGame.onClick.AddListener(HandleNewGameButton);
        else Debug.LogError("[UiViewMainMenu] ButtonNewGame is not wired in UIView_MainMenu.prefab.");

        if (ButtonQuit != null) ButtonQuit.onClick.AddListener(HandleQuitButton);
        else Debug.LogError("[UiViewMainMenu] ButtonQuit is not wired in UIView_MainMenu.prefab.");
    }

    /// <summary>Hides the menu and tells the controller to start a new game.</summary>
    private void HandleNewGameButton()
    {
        Debug.Log("Start New Game");
        Hide();
        // CurrentSafe instead of Instance: after Play stops (or app quit) Unity has
        // destroyed the hub; Instance would log a warning AND return null → NRE here.
        ApplicationController controller = SingletonMono<ApplicationController>.CurrentSafe;
        if (controller == null) return; // click landed outside a live game session
        controller.StartNewGame();
    }

    /// <summary>Tells the controller to quit the application.</summary>
    private void HandleQuitButton()
    {
        Debug.Log("Quit Game");
        SingletonMono<ApplicationController>.CurrentSafe?.QuitGame();
    }
}
