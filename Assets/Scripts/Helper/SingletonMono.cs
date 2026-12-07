using UnityEngine;

/// <summary>
/// Generic MonoBehaviour singleton. Guarantees exactly ONE instance of T
/// exists at runtime:
///   - If one is already in the scene, use it.
///   - If none exists, create a new GameObject with T, name it, and mark it
///     DontDestroyOnLoad so it survives scene transitions.
///   - If more than one is found, log an error (should never happen).
/// </summary>
public class SingletonMono<T> : MonoBehaviour where T : MonoBehaviour
{
    private static T _instance;

    private static object _lock = new object();

    /// <summary>
    /// Thread-safe accessor to the singleton instance. Creates it on first
    /// access if it doesn't exist yet.
    /// </summary>
    public static T Instance
    {
        get
        {
            lock (_lock)
            {
                if (applicationIsQuitting)
                {
                    Debug.LogWarning("[Singleton] Instance '" + typeof(T) +
                        "' already destroyed on application quit — not recreating, returning null.");
                    return null;
                }

                if (_instance == null)
                {
                    _instance = FindLiveInstance();

                    // Only warn about duplicates when one of them is THIS object being
                    // asked for: a plain scene load legitimately leaves the old
                    // DontDestroyOnLoad hub plus the new scene's copy side by side, and
                    // that transient state must not spam errors mid-run.
                    if (_instance != null && FindLiveInstances().Length > 1)
                    {
                        Debug.Log("[Singleton] More than one live '" + typeof(T) +
                            "' found; using " + _instance.gameObject.name + ".");
                    }

                    if (_instance == null)
                    {
                        GameObject singleton = new GameObject();
                        _instance = singleton.AddComponent<T>();
                        singleton.name = "(singleton) " + typeof(T).ToString();

                        DontDestroyOnLoad(singleton);

                        Debug.Log("[Singleton] An instance of " + typeof(T) +
                            " is needed in the scene, so '" + singleton +
                            "' was created with DontDestroyOnLoad.");
                    }
                    else
                    {
                        Debug.Log("[Singleton] Using instance already created: " +
                            _instance.gameObject.name);
                    }
                }

                return _instance;
            }
        }
    }

    /// <summary>
    /// NON-CREATING accessor: returns the existing instance or null. Use when a
    /// class may legitimately run before/without the singleton (e.g. PlayerController
    /// subscribing to InputController) — calling Instance would auto-create one.
    /// </summary>
    public static T Current
    {
        get
        {
            lock (_lock)
            {
                if (_instance == null)
                {
                    _instance = FindLiveInstance();
                }
                return _instance;
            }
        }
    }

    /// <summary>
    /// THE QUIT GUARD, and the long story of why it is written this way.
    ///
    /// The classic pattern raises a flag in OnDestroy so Instance refuses to
    /// resurrect objects Unity is tearing down. In the EDITOR that pattern is a
    /// trap: OnDestroy also runs when Play merely ENDS, and statics survive across
    /// Play sessions unless a domain reload clears them — every later boot then saw
    /// "already destroyed on application quit" and returned null ("Boot skipped:
    /// application is quitting", nothing initialized). This project has play-mode
    /// DOMAIN RELOAD DISABLED (ProjectSettings/EditorSettings.asset), so statics
    /// really do survive between Plays — every stale-static bug here is live, not
    /// theoretical. Three fixes failed in order:
    ///   1. Clearing the flag in OnDestroy → broke DontDestroyOnLoad survivors.
    ///   2. Clearing it from playModeStateChanged handlers (EnteredPlayMode /
    ///      ExitingEditMode) → those events run AFTER the BeforeSceneLoad hooks and
    ///      Awake, so OnInit still saw the stale flag on repeat Play.
    ///   3. No reset hook at all, raise only from OnApplicationQuit → Unity DOES
    ///     fire OnApplicationQuit when you quit out of Play mode; with reload off
    ///     the flag then survived into the next Play ("Boot skipped" again).
    ///
    /// FINAL DESIGN — reset at the ONE provably-safe moment: a BeforeSceneLoad hook
    /// runs exactly once per fresh session, strictly BEFORE OnInit and before any
    /// playModeStateChanged event. Clearing the guard THERE cannot race anything:
    /// nothing has started yet, so there is no live object to resurrect mid-quit.
    /// The editor gate below additionally keeps Quit-from-Play from guarding a
    /// session that Unity is tearing down in edit mode (teardown protection stays,
    /// next-session poisoning goes). Builds keep the classic permanent guard — after
    /// a real quit there are no later sessions to poison.
    /// </summary>
    private static bool applicationIsQuitting = false;

    /// <summary>
    /// Runs before scene load in EVERY session (Play, player build) and BEFORE
    /// ApplicationController.OnInit (§2.5 boot order). This is the reset that the
    /// three event-based attempts could never achieve: it is the earliest code
    /// Unity runs after static initialization, i.e. "new session just started".
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ResetQuitGuardForNewSession()
    {
        applicationIsQuitting = false;
#if UNITY_EDITOR
        isEditorSessionEnding = false;
#endif
    }

#if UNITY_EDITOR
    /// <summary>True between ExitingPlayMode and EnteredEditMode: Unity is tearing
    /// THIS play session down (or the editor is closing). OnApplicationQuit only
    /// honors the quit guard while this is set, so quitting out of Play mode can
    /// never leave the NEXT session guarded.</summary>
    private static bool isEditorSessionEnding = false;

    [UnityEditor.InitializeOnLoadMethod]
    private static void SubscribePlayModeChanges()
    {
        // InitializeOnLoadMethod re-runs after every domain reload, so the subscription
        // is never lost even when reloads are disabled mid-project (§play-mode).
        UnityEditor.EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
    }

    private static void OnPlayModeStateChanged(UnityEditor.PlayModeStateChange change)
    {
        if (change == UnityEditor.PlayModeStateChange.ExitingPlayMode)
        {
            isEditorSessionEnding = true;  // OnDestroy/OnAppQuit now may guard teardown
            _instance = null;              // the play-mode hub is about to be destroyed
        }
        else if (change == UnityEditor.PlayModeStateChange.EnteredEditMode)
        {
            isEditorSessionEnding = false; // session fully torn down: editor is idle
            _instance = null;
        }
    }
#endif

    /// <summary>
    /// Unity calls this on quit of the application — and ALSO when quitting out of
    /// Play mode. In builds that is permanent (correct: nothing may recreate objects
    /// Unity is destroying). In the editor it is gated by isEditorSessionEnding so
    /// the NEXT Play starts clean; ResetQuitGuardForNewSession is the backstop.
    /// </summary>
    protected virtual void OnApplicationQuit()
    {
#if UNITY_EDITOR
        // In the editor only honor quit while the session is actually ending; a
        // stray quit-time callback mid-session must not poison later Instance calls.
        if (isEditorSessionEnding) applicationIsQuitting = true;
#else
        applicationIsQuitting = true;
#endif
    }

    public static T CurrentSafe
    {
        get { return applicationIsQuitting ? null : Current; }
    }

    /// <summary>
    /// Drops the cached instance when THIS object is destroyed, but only if it really
    /// is the cached one (identity guard). Unity calls OnDestroy on scene objects at
    /// Play-end and domain reloads; blindly nulling a static would break
    /// DontDestroyOnLoad survivors mid-run ("no player, no waves" failures), while
    /// never clearing left dead hubs cached between Play sessions. The identity check
    /// means: a hub destroyed while it IS the cache clears itself; a survivor of a
    /// scene load is untouched because it still equals _instance and stays valid.
    /// NOTE: OnDestroy deliberately does NOT raise applicationIsQuitting — that was
    /// the original editor bug (Play-end destroys are not application quits).
    /// </summary>
    protected virtual void OnDestroy()
    {
        if (_instance == this as T) _instance = null;
    }

    /// <summary>True while Unity is inside a play session (editor-only helper). Used by
    /// the live-instance lookup below: during PLAY-TEARDOWN FindObjectsByType still lists
    /// objects Unity has begun destroying, and keeping one would hand Instance() a corpse
    /// whose DontDestroyOnLoad node survives into edit mode — poisoning the NEXT session
    /// with duplicate hubs/UI (observed 2026-12-07 as "two UIs competing in the scene").</summary>
    private static bool IsPlaySessionActive()
    {
#if UNITY_EDITOR
        return UnityEditor.EditorApplication.isPlaying;
#else
        return true; // builds: there is no edit mode — every lookup is a real session
#endif
    }

    /// <summary>
    /// FindAnyObjectByType can return an object Unity has already destroyed but not
    /// yet removed from its lookup (typical during Play teardown): the C# wrapper is
    /// non-null while the native side is gone, so `== null` misses it and the cache
    /// keeps a corpse. Enumerate and keep only live objects — and refuse to adopt
    /// anything at all once the play session is ending (see IsPlaySessionActive).
    /// (§2.6: lookups here run once per cache miss, never per frame.)
    /// </summary>
    private static T FindLiveInstance()
    {
        if (!IsPlaySessionActive()) return null; // teardown: nothing may be adopted now
        foreach (Object obj in Object.FindObjectsByType(typeof(T)))
        {
            if (obj != null) return (T)obj;
        }
        return null;
    }

    /// <summary>Same live-only filter + teardown refusal, for the duplicate report above.</summary>
    private static Object[] FindLiveInstances()
    {
        if (!IsPlaySessionActive()) return new Object[0];
        System.Collections.Generic.List<Object> live = new System.Collections.Generic.List<Object>();
        foreach (Object obj in Object.FindObjectsByType(typeof(T)))
        {
            if (obj != null) live.Add(obj);
        }
        return live.ToArray();
    }
}
