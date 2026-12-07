using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// THE central input hub of the game (course rule §2.1: this class exists, keeps
/// its name, and owns ALL input reading). Game objects never touch
/// InputSystem_Actions themselves — they subscribe to the events this class
/// raises (§2.7: input handling does not leak into PlayerController etc.).
///
/// Shape follows the teacher's task-10 reference: a SingletonMono that creates
/// one InputSystem_Actions instance, subscribes its callbacks in OnEnable/OnDisable, and
/// exposes plain C# events:
///   OnMove          — continuous movement vector (raised on performed AND canceled;
///                     canceled carries Vector2.zero so the ship stops)
///   OnFireDown      — true while the fire key is held (performed/canceled edges)
///   OnPausePressed  — one edge per press (ESC)
/// Our additions for the shoot 'em up spec (bombs + weapon switching):
///   OnBombPressed   — one edge per press (B)
///   OnWeaponSelect  — one edge per press, index = key - 1 (1/2/3 keys)
///
/// SetGameplayInput(bool) enables/disables ONLY the gameplay actions (Move/Fire/
/// Bomb/WeaponSelect). Pause stays live while gameplay input is off — that is how
/// pause works from menus and while paused (§2.7: this decision lives here, not
/// in views).
/// </summary>
public class InputController : SingletonMono<InputController>
{
    /// <summary>Movement vector; Vector2.zero when no movement input is active.</summary>
    public event Action<Vector2> OnMove;
    /// <summary>Raised with true on fire-press, false on fire-release.</summary>
    public event Action<bool> OnFireDown;
    /// <summary>Raised once per pause-key press (ESC).</summary>
    public event Action OnPausePressed;
    /// <summary>Raised once per bomb-key press (B).</summary>
    public event Action OnBombPressed;
    /// <summary>Raised once per weapon-select key press; index is 0-based.</summary>
    public event Action<int> OnWeaponSelect;

    private InputSystem_Actions controls;

    // Subscription lambdas kept as fields so OnEnable/OnDisable can remove the SAME delegates (§2.7 symmetry).
    private Action<InputAction.CallbackContext> onMovePerformed;
    private Action<InputAction.CallbackContext> onMoveCanceled;
    private Action<InputAction.CallbackContext> onFirePerformed;
    private Action<InputAction.CallbackContext> onFireCanceled;
    private Action<InputAction.CallbackContext> onPausePerformed;
    private Action<InputAction.CallbackContext> onBombPerformed;
    private Action<InputAction.CallbackContext> onWeaponSelectPerformed;

    // Action handles cached in OnEnable (§2.6: resolved once, reused by SetGameplayInput).
    private InputAction moveAction;
    private InputAction fireAction;
    private InputAction pauseAction;
    private InputAction bombAction;
    private InputAction weaponSelectAction;

    /// <summary>
    /// Wires the generated InputSystem_Actions callbacks to our events.
    /// The actions asset defines the bindings (Move = WASD/arrows, Fire = Space,
    /// Pause = ESC, Bomb = B, WeaponSelect = 1/2/3) — see editor-actions doc.
    /// OnEnable/OnDisable rather than Start/Awake: boot reads InputController.Instance
    /// BEFORE this component's first lifecycle callback runs (Instance AddComponent is
    /// not activated until the next frame), so ApplicationController's subscriptions
    /// would land on an unwired controller otherwise. The same pair also gives the
    /// +=/-= symmetry (§2.7) and survives domain reloads; OnDestroy disposes controls.
    /// </summary>
    protected void OnEnable()
    {
        controls = new InputSystem_Actions();

        // The generated wrapper (Assets/Settings/InputSystem_Actions.cs) exposes each
        // action as a typed property on the PlayerActions struct — PlayerActions has NO
        // FindAction method. The properties throw only if the ACTION is missing from
        // the asset, so we catch that once and skip wiring instead of crashing (§2.5).
        try { moveAction = controls.Player.Move; } catch (System.Exception) { moveAction = null; }
        try { fireAction = controls.Player.Fire; } catch (System.Exception) { fireAction = null; }
        try { pauseAction = controls.Player.Pause; } catch (System.Exception) { pauseAction = null; }
        try { bombAction = controls.Player.Bomb; } catch (System.Exception) { bombAction = null; }
        try { weaponSelectAction = controls.Player.WeaponSelect; } catch (System.Exception) { weaponSelectAction = null; }

        // Move: Value action (Vector2). performed fires while held with the
        // current value; canceled fires on release → zero stops the ship.
        if (moveAction != null)
        {
            onMovePerformed = ctx => OnMove?.Invoke(ctx.ReadValue<Vector2>());
            onMoveCanceled = ctx => OnMove?.Invoke(Vector2.zero);
            moveAction.performed += onMovePerformed;
            moveAction.canceled += onMoveCanceled;
        }
        else Debug.LogWarning("[InputController] 'Move' action missing from InputSystem_Actions.");

        // Fire: Button action read as a HELD state (continuous firing).
        if (fireAction != null)
        {
            onFirePerformed = ctx => OnFireDown?.Invoke(true);
            onFireCanceled = ctx => OnFireDown?.Invoke(false);
            fireAction.performed += onFirePerformed;
            fireAction.canceled += onFireCanceled;
        }
        else Debug.LogWarning("[InputController] 'Fire' action missing from InputSystem_Actions.");

        // Pause / Bomb: one-shot Button edges.
        if (pauseAction != null)
        {
            onPausePerformed = ctx => OnPausePressed?.Invoke();
            pauseAction.performed += onPausePerformed;
        }
        else Debug.LogWarning("[InputController] 'Pause' action missing — ESC pause disabled.");

        if (bombAction != null)
        {
            onBombPerformed = ctx => OnBombPressed?.Invoke();
            bombAction.performed += onBombPerformed;
        }
        else Debug.LogWarning("[InputController] 'Bomb' action missing — B bomb disabled.");

        // WeaponSelect: plain Button bindings on <Keyboard>/digit1, digit2, digit3
        // (no composite — Input System 1.20 registers OneModifierComposite as a
        // INTERACTION and errors when it is referenced as a binding path). Each
        // press fires performed once and ctx.control.name says WHICH key triggered
        // it ("digit1"/"digit2"/"digit3") — that is how we know which weapon to pick.
        if (weaponSelectAction != null)
        {
            onWeaponSelectPerformed = ctx =>
            {
                if (ctx.control == null) return;
                string key = ctx.control.name; // "digit1" / "digit2" / "digit3"
                int index = key switch
                {
                    "digit1" => 0,
                    "digit2" => 1,
                    "digit3" => 2,
                    _ => -1,
                };
                if (index >= 0) OnWeaponSelect?.Invoke(index);
            };
            weaponSelectAction.performed += onWeaponSelectPerformed;
        }
        else Debug.LogWarning("[InputController] 'WeaponSelect' action missing — 1/2/3 weapon keys disabled.");

        controls.Enable();
    }

    /// <summary>Mirror of OnEnable: removes every subscription and releases the
    /// actions asset instance. Pairs with OnEnable so enable/disable never leaks
    /// callbacks (§2.7 +=/-= symmetry; domain-reload safe in the editor).</summary>
    protected void OnDisable()
    {
        if (moveAction != null)
        {
            moveAction.performed -= onMovePerformed;
            moveAction.canceled -= onMoveCanceled;
        }

        if (fireAction != null)
        {
            fireAction.performed -= onFirePerformed;
            fireAction.canceled -= onFireCanceled;
        }

        if (pauseAction != null) pauseAction.performed -= onPausePerformed;
        if (bombAction != null) bombAction.performed -= onBombPerformed;
        if (weaponSelectAction != null) weaponSelectAction.performed -= onWeaponSelectPerformed;

        if (controls != null)
        {
            controls.Disable();
            controls.Dispose();
            controls = null;
        }
    }

    /// <summary>Snapshot of the gameplay-input switch (true = actions enabled).
    /// ApplicationController reads it to gate the UI input module on state changes —
    /// never a per-frame poll (§2.6).</summary>
    public bool GameplayInputAllowed { get; private set; } = true;

    /// <summary>
    /// Turn gameplay input on/off without touching the Pause action.
    /// Called by ApplicationController: off while paused / in menus / dead,
    /// on when a session runs. Movement is also zeroed on disable so the ship
    /// never keeps drifting after input is switched off.
    /// </summary>
    public void SetGameplayInput(bool enabled)
    {
        GameplayInputAllowed = enabled; // snapshot for the UI gate (see above)

        // Cached once in OnEnable — no lookup per toggle (§2.6). enabled is a
        // read-only property on InputAction: Enable()/Disable() are the API.
        if (moveAction != null) { if (enabled) moveAction.Enable(); else moveAction.Disable(); }
        if (fireAction != null) { if (enabled) fireAction.Enable(); else fireAction.Disable(); }
        if (bombAction != null) { if (enabled) bombAction.Enable(); else bombAction.Disable(); }
        if (weaponSelectAction != null) { if (enabled) weaponSelectAction.Enable(); else weaponSelectAction.Disable(); }

        // Disabling an action raises canceled on held actions, so OnMove(0) /
        // OnFireDown(false) arrive automatically — the ship stops firing/drifting.
    }

    /// <summary>Failsafe: OnDisable already unsubscribes + disposes; OnDestroy keeps
    /// the same cleanup for destruction paths that skip OnDisable.</summary>
    protected override void OnDestroy()
    {
        if (controls != null)
        {
            controls.Disable();
            controls.Dispose();
            controls = null;
        }
        base.OnDestroy();
    }
}
