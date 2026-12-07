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
        // Wait for the task to finish FIRST, and only inspect the token afterwards.
        // The old loop broke out as soon as the token fired — that abandoned a task
        // whose OperationCanceledException was still pending, so Awaitable never
        // reached IsCompletedSuccessfully and Unity logged "task failed" (observed on
        // StopWaves during game over). Cancellation is an expected exit: drain it here.
        // FIXED 2026-12-07 round 6b (verifier-caught): a timeScale=0 freeze does NOT stop
        // the frame loop — NextFrameAsync wakes every real frame and Time.deltaTime reads
        // 0, so paused chains keep RUNNING with frozen motion. A previous "unpause net"
        // here wrote Time.timeScale from per-task coroutines: fire loops and the lap chain
        // are long-running, so pausing ≥5s unfroze the game behind the pause menu (and
        // racing finally-blocks stamped stale values back). AsyncRunner NEVER touches
        // timeScale now — pause is ApplicationController's business (§2.7), chains just
        // idle at deltaTime 0 until ResumeGame restores it.
        const float DrainCapSeconds = 5f; // generous: completion normally takes ≤1 frame
        float waited = 0f;
        while (!task.IsCompleted && !token.IsCancellationRequested)
        {
            yield return null;
            waited += Time.unscaledDeltaTime;
        }

        if (token.IsCancellationRequested && !task.IsCompleted)
        {
            // Cancelled but the exception is still pending: give it a few frames, then
            // report — a chain that ignores cancellation forever is a bug we must SEE.
            float extra = 0f;
            while (!task.IsCompleted && extra < DrainCapSeconds)
            {
                yield return null;
                extra += Time.unscaledDeltaTime;
            }
            if (!task.IsCompleted)
            {
                Debug.LogError("[AsyncRunner] Task ignored cancellation for " + DrainCapSeconds +
                    "s — abandoning it. A loop is awaiting something that never completes.");
                yield break;
            }
        }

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
