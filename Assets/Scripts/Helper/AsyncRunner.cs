using System.Collections;
using UnityEngine;

/// <summary>
/// One shared fire-and-forget runner for plain-C# async loops (Enemy firing, Boss
/// volleys, the WaveManager lap chain). Needed because this Unity version exposes
/// Awaitable but NOT the ".Coroutine()" launcher extension (that lives in a separate
/// assembly that is not referenced here), and MonoBehaviour coroutines are impossible
/// for non-MonoBehaviour classes (§2.4 keeps WaveManager plain C#).
///
/// Created by SingletonMono.Instance on first use (same pattern as AudioController —
/// §2.5: no scene dependency, works from any scene). A hidden DontDestroyOnLoad
/// GameObject runs one coroutine per started task; the task's CancellationToken ends
/// it. Exceptions are logged instead of silently swallowed (§2.5 robustness).
/// </summary>
public class AsyncRunner : SingletonMono<AsyncRunner>
{
    /// <summary>
    /// Starts an Awaitable chain on the main thread and forgets about it.
    /// Pass the token your loop awaits with; cancelling it stops everything (§2.7).
    /// </summary>
    public Coroutine Run(Awaitable task, System.Threading.CancellationToken token)
    {
        return StartCoroutine(RunTaskAsync(task, token));
    }

    private IEnumerator RunTaskAsync(Awaitable task, System.Threading.CancellationToken token)
    {
        while (!task.IsCompleted && !token.IsCancellationRequested)
        {
            yield return null; // wait one frame on the main thread
        }

        if (token.IsCancellationRequested) yield break; // caller stopped us: quiet exit

        try
        {
            task.GetAwaiter().GetResult(); // surfaces any exception from the async chain
        }
        catch (System.OperationCanceledException)
        {
            // Cancellation is an expected way to end these loops — not an error.
        }
        catch (System.Exception e)
        {
            Debug.LogError("[AsyncRunner] Async task threw: " + e.Message);
        }
    }
}
