using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// A minimal frame-by-frame sprite animator — replaces Unity's
/// Animator / AnimatorController / Animation Clip machinery for simple
/// sprite sequences (explosions, flickers, blinks, ...).
///
/// The AFTER-ANIMATION action is a DELEGATE (Action):
///   * The SAME script can perform DIFFERENT actions after the animation,
///     depending on who calls Play() — the caller decides.
///   * This class does NOT need to know anything about the class using it
///     (no dependency on Effect, ObjectPool, or game code).
///   * The code does not change even when the post-animation behavior changes:
///     callers just pass a different delegate/lambda.
///
/// Typical pooled one-shot effect usage (plays once, then returns itself
/// to the pool through the callback):
///
///   Effect explosion = ObjectPool.GetSpaceObjectOfColor&lt;Effect&gt;(Color.orangeRed);
///   explosion.transform.position = position;
///   explosion.SpriteAnimator.Play(true, null, () => ObjectPool.Return(explosion));
///
/// The lambda `() => ObjectPool.Return(explosion)` is an ANONYMOUS function:
/// the delegate type is Action (takes NO parameters), hence the empty () —
/// then the lambda arrow => and the one-line body. When the pool deactivates
/// the effect's GameObject, this coroutine stops with it.
/// </summary>
public class SimpleSpriteAnimator : MonoBehaviour
{
    [Tooltip("The sprites to play, in order.")]
    public Sprite[] Frames;

    [Tooltip("Playback speed in frames per second.")]
    public float FramesPerSecond = 12f;

    [Tooltip("Renderer to animate. Auto-found in children when left empty.")]
    public SpriteRenderer Target;

    // The one running playback coroutine (null when idle).
    private Coroutine routine = null;

    private void Awake()
    {
        if (Target == null)
            Target = GetComponentInChildren<SpriteRenderer>();
    }

    /// <summary>
    /// Start playback.
    /// </summary>
    /// <param name="loop">Replay from the first frame after each full cycle.</param>
    /// <param name="onAnimateComplete">Called after EVERY completed cycle (may be null).</param>
    /// <param name="_destroyCallback">
    /// Called once after the first completed cycle, then playback STOPS. Used for
    /// one-shot effects: the caller returns the object to the pool / destroys it
    /// through this delegate. The animator never assumes WHAT happens — it just
    /// invokes the delegate (that's the whole point of using one).
    /// </param>
    public void Play(bool loop, Action onAnimateComplete = null, Action _destroyCallback = null)
    {
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(Animate(loop, onAnimateComplete, _destroyCallback));
    }

    /// <summary>
    /// Stop playback without invoking any callback.
    /// </summary>
    public void Stop()
    {
        if (routine != null)
        {
            StopCoroutine(routine);
            routine = null;
        }
    }

    private IEnumerator Animate(bool loop, Action onAnimateComplete, Action _destroyCallback)
    {
        if (Frames == null || Frames.Length == 0 || Target == null)
        {
            Debug.LogError("[SimpleSpriteAnimator] No frames or no SpriteRenderer — nothing to animate on '" + name + "'.");
            yield break;
        }

        float frameTime = 1f / Mathf.Max(FramesPerSecond, 1f);

        bool finished = false;
        while (!finished)
        {
            foreach (Sprite frame in Frames)
            {
                Target.sprite = frame;
                // FIXED 2026-12-07 round 6b: effects animate on REAL time, not scaled game
                // time. A paused game must still finish its explosion and return the pooled
                // effect — a WaitForSeconds(0) here would strand it mid-animation forever.
                yield return new WaitForSecondsRealtime(frameTime);
            }

            // One full cycle done: report through the delegates.
            onAnimateComplete?.Invoke();

            if (_destroyCallback != null)
            {
                // One-shot mode: hand control back to the caller once, then stop.
                _destroyCallback();
                finished = true;
            }
            else if (!loop)
            {
                finished = true;
            }
        }

        routine = null;
    }
}
