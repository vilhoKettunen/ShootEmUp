using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Fully dynamic, generic object pool — PLAIN C# (NO MonoBehaviour, no Unity
/// lifecycle). Keyed by the SpaceObject PREFAB as a GameObject — which is
/// what the Inspector shows you when you pick a prefab (the same shape as
/// every other prefab field in the project, e.g. Weapon.BulletPrefab).
///
/// Two dictionaries:
///   pools         : Dictionary&lt;GameObject, Queue&lt;SpaceObject&gt;&gt;  (prefab -> its queue)
///   objectPrefabs : Dictionary&lt;SpaceObject, GameObject&gt;          (instance -> prefab)
///
/// The concrete SpaceObject component (Bullet / Enemy / Collectable / ...) is
/// resolved ONCE on the prefab's ROOT at Register/Get time — the pool never
/// hard-codes a concrete type, so a new poolable type still needs ZERO C#
/// changes.
///
/// Register(prefab) pre-fills the queue with `initialSize` inactive instances.
/// Get&lt;T&gt;(prefab)  dequeues from the front (or instantiates one if empty),
///                   activates the object and calls its Init() hook.
/// Return&lt;T&gt;(obj)   calls the object's ResetObject() hook, deactivates it,
///                   and enqueues it to the back.
///
/// Owned by ApplicationController (the existing singleton) — the pool is a
/// service, not a controller.
/// </summary>
public class ObjectPool
{
    private readonly Dictionary<GameObject, Queue<SpaceObject>> pools = new Dictionary<GameObject, Queue<SpaceObject>>();
    private readonly Dictionary<SpaceObject, GameObject> objectPrefabs = new Dictionary<SpaceObject, GameObject>();

    // Color references live in their OWN dictionary keyed by Color32, so pooled
    // effects (explosions of different colors) can be fetched by COLOR instead
    // of by prefab reference. Registered alongside Register():
    //   pools.Add(prefab, queue);           // the prefab's pool (already existed)
    //   RegisterColor(colorID, prefab);     // the color -> prefab reference
    private readonly Dictionary<Color32, SpaceObject> colorPrefabs = new Dictionary<Color32, SpaceObject>();

    /// <summary>Optional Hierarchy container for pooled instances (created by the
    /// owner controller; null keeps instances at the scene root). Set once — the
    /// pool itself is plain C# and never "finds" objects (§2.4 + §2.5).</summary>
    public Transform Container { get; set; }

    private Transform container;

    /// <summary>Park an instance under the container if one is configured.</summary>
    private void ParkUnderContainer(SpaceObject so)
    {
        if (container != null && so != null && so.transform.parent == null)
        {
            so.transform.SetParent(container);
        }
    }

    /// <summary>
    /// Pre-fill a pool for one prefab (called once per SOPoolSpaceObjects
    /// entry). Instantiates `initialSize` inactive instances and enqueues them.
    /// </summary>
    /// <summary>
    /// Optional colorID variant: registers the prefab AND its color reference in
    /// one call. default(Color32) (alpha 0) means "no color registered" — every
    /// registered color gets its alpha forced to 255, so alpha 0 can never be a
    /// real lookup key and is a safe "unset" sentinel.
    /// </summary>
    public void Register(GameObject prefab, int initialSize = 10, Color32 colorID = default)
    {
        container = Container;

        if (prefab == null) return;

        if (prefab.GetComponent<SpaceObject>() == null)
        {
            Debug.LogError("[ObjectPool] Prefab '" + prefab.name +
                "' has no SpaceObject-derived component on its ROOT — cannot pool it. " +
                "Attach a Bullet / Enemy / Collectable / ... script to the root GameObject of the prefab.");
            return;
        }

        if (pools.ContainsKey(prefab))
        {
            Debug.LogWarning("[ObjectPool] Prefab '" + prefab.name +
                "' registered more than once — check your SOPoolSpaceObjects list for duplicates.");
            return;
        }

        Queue<SpaceObject> queue = new Queue<SpaceObject>();
        for (int i = 0; i < initialSize; i++)
        {
            GameObject go = UnityEngine.Object.Instantiate(prefab);
            go.SetActive(false);
            SpaceObject obj = go.GetComponent<SpaceObject>();
            if (obj == null)
            {
                UnityEngine.Object.Destroy(go);
                continue;
            }
            ParkUnderContainer(obj);
            queue.Enqueue(obj);
            queued.Add(obj); // pre-filled instances are queued, waiting for a Get (§2.7)
            objectPrefabs.Add(obj, prefab);
        }
        pools.Add(prefab, queue);

        if (colorID.a != 0)
            RegisterColor(colorID, prefab.GetComponent<SpaceObject>());
    }

    /// <summary>True if `prefab` has a pool here. Read-only query for the owner's
    /// self-heal pass (§2.6); registering twice is still reported, not silently fixed.</summary>
    public bool IsRegistered(GameObject prefab)
    {
        return prefab != null && pools.ContainsKey(prefab);
    }

    /// <summary>
    /// Recycle an instance back to its pool (reset + deactivate + enqueue to
    /// the back). Returns true when the object actually entered a queue, false
    /// when it was not pool-owned — so owners (e.g. wave pacing) can react
    /// instead of guessing.
    /// </summary>
    public bool Return<T>(T obj) where T : SpaceObject
    {
        if (obj == null) return false;

        if (!objectPrefabs.TryGetValue(obj, out GameObject prefab))
        {
            Debug.LogWarning("[ObjectPool] '" + obj.name +
                "' was returned but was never created from a registered prefab — skipping.");
            return false;
        }

        // FIXED 2026-12-07 rounds 11 + 12: an instance that is ALREADY QUEUED must never be enqueued a
        // second time — that hands the SAME GameObject out twice later, which is how two "players" appeared
        // with independent HP. Round 11 inferred "queued" from activeSelf; round 12 tracks membership
        // directly, because an instance can be queued while still enabled (activeSelf would then say
        // "in play" and the duplicate slips through). Membership is the pool's own fact (§2.4 plain C#
        // state, §2.7 the pool owns its queues).
        if (queued.Contains(obj))
        {
            Debug.LogWarning("[ObjectPool] '" + obj.name +
                "' was returned while already queued — not enqueued a second time.");
            return false;
        }

        obj.ResetObject();
        obj.gameObject.SetActive(false);
        pools[prefab].Enqueue(obj);
        queued.Add(obj);

        // Wave pacing rides on this choke point: every path out of play (death,
        // off-screen recycle, pickup) ends HERE, so one event covers them all.
        OnObjectReturned?.Invoke(obj);
        return true;
    }

    /// <summary>Raised when an instance actually enters a pool queue. Wave pacing
    /// listens (via ApplicationController) to wake its "wave cleared" wait (§2.7:
    /// the pool reports a fact, the wave layer decides what it means).</summary>
    public event Action<SpaceObject> OnObjectReturned;

    /// <summary>Extra objects to include in EnumerateActive even though they were not
    /// instantiated by Get (e.g. the player ship, spawned through Register+Instantiate).
    /// Tracked so "who is still in play" is complete; entries are pruned when dead.</summary>
    public void TrackInstance(SpaceObject obj)
    {
        if (obj == null || trackedExtra.Contains(obj)) return;
        trackedExtra.Add(obj);
    }

    private readonly List<SpaceObject> trackedExtra = new List<SpaceObject>();

    /// <summary>Instances that already sit in a queue. Queue membership is the pool's own fact, so it is
    /// tracked here instead of inferred from activeSelf — an instance could be queued while still enabled,
    /// and enqueueing it twice would hand the SAME GameObject out twice later (§2.7 the pool owns its queues).</summary>
    private readonly HashSet<SpaceObject> queued = new HashSet<SpaceObject>();

    /// <summary>How many instances a prefab may need before the pool warns once about growth.</summary>
    private const int GrowthWarnThreshold = 64;

    /// <summary>Prefabs already warned about, so the warning is one line per prefab, not per instance.</summary>
    private readonly HashSet<GameObject> grownWarned = new HashSet<GameObject>();

    /// <summary>
    /// Maps a color to the prefab that represents it, so effects can be fetched
    /// by color: GetSpaceObjectOfColor&lt;Effect&gt;(Color.orangeRed).
    /// The alpha is forced to 255 so the LOOKUP color and the REGISTER color
    /// always match even if the caller passed a translucent color.
    /// </summary>
    public void RegisterColor(Color32 color, SpaceObject prefab)
    {
        color.a = 255;

        if (colorPrefabs.ContainsKey(color))
        {
            Debug.LogWarning("[ObjectPool] Color '" + color + "' registered more than once — keeping the first prefab.");
            return;
        }
        colorPrefabs.Add(color, prefab);
    }

    /// <summary>
    /// Take one active instance of the prefab registered under `color`. Returns
    /// null (with a log) if that color was never registered.
    /// </summary>
    public T GetSpaceObjectOfColor<T>(Color32 color) where T : SpaceObject
    {
        color.a = 255;

        if (colorPrefabs.TryGetValue(color, out SpaceObject prefab))
            return Get<T>(prefab.gameObject);
        else
        {
            Debug.LogError("[ObjectPool] No prefab registered for color '" + color +
                "' — register it with RegisterColor (or Register with a colorID).");
            return null;
        }
    }

    /// <summary>
    /// Take one active instance of `prefab`. Dequeues a recycled instance if
    /// available; otherwise grows the pool by instantiating a fresh one. The
    /// generic T is a static-type hint for the returned object (it must be a
    /// SpaceObject-derived component on the prefab's ROOT).
    /// </summary>
    public T Get<T>(GameObject prefab) where T : SpaceObject
    {
        if (prefab == null) return null;

        if (!pools.TryGetValue(prefab, out Queue<SpaceObject> queue))
        {
            Debug.LogError("[ObjectPool] Prefab '" + prefab.name +
                "' is NOT registered — add it to SOPoolSpaceObjects and run InitObjectPool().");
            return null;
        }

        SpaceObject so;
        bool wasNew = false;
        if (queue.Count > 0)
        {
            so = queue.Dequeue();
            queued.Remove(so); // it left the queue: Return may recycle it again later (§2.7 one owner)
        }
        else
        {
            GameObject go = UnityEngine.Object.Instantiate(prefab);
            so = go.GetComponent<SpaceObject>();
            if (so == null)
            {
                UnityEngine.Object.Destroy(go);
                Debug.LogError("[ObjectPool] Prefab '" + prefab.name +
                    "' has no SpaceObject-derived component on its ROOT.");
                return null;
            }
            wasNew = true;
        }

        // FIXED 2026-12-07 round 12: growth is legitimate pooling (§2.5 — recycle, never Destroy), but an
        // unbounded queue means a long session quietly accumulates scene objects. One warning per prefab once
        // it passes the threshold makes that visible in the Console instead of surprising someone later; the
        // pool still grows honestly rather than failing silently.
        if (wasNew && grownWarned.Add(prefab))
        {
            Debug.LogWarning("[ObjectPool] Pool for '" + prefab.name + "' grew beyond " + GrowthWarnThreshold +
                " instances — its initialSize in SOPoolSpaceObjects may be too small for this game.");
        }

        if (wasNew) objectPrefabs.Add(so, prefab);

        // Park new instances under the pool container: inactive recycled clones then
        // sit in ONE collapsed node instead of cluttering the scene Hierarchy root,
        // where they are easy to enable by hand and skip Init() (§2.5: the container
        // is created here, never "found" in the scene).
        ParkUnderContainer(so);

        so.gameObject.SetActive(true);
        so.Init();

        T typed = so as T;
        if (typed == null)
        {
            Debug.LogError("[ObjectPool] Prefab '" + prefab.name +
                "' carries a '" + so.GetType().Name + "' component, but " +
                typeof(T).Name + " was requested — the ROOT component type must match the Get<T>() call.");
            return null;
        }
        return typed;
    }

    /// <summary>
    /// Snapshot of every currently-ACTIVE pooled instance. Used by the bomb
    /// (screen-clear damage), by ReturnAll(), and by wave pacing (who is still in
    /// play). A snapshot list, not a live enumerator: game code may Return objects
    /// while iterating it safely. Includes TrackInstance extras (the player ship)
    /// and prunes destroyed entries as we walk.
    /// </summary>
    public List<SpaceObject> EnumerateActive()
    {
        List<SpaceObject> active = new List<SpaceObject>(objectPrefabs.Count);
        foreach (KeyValuePair<SpaceObject, GameObject> pair in objectPrefabs)
        {
            if (pair.Key != null && pair.Key.gameObject.activeSelf)
            {
                active.Add(pair.Key);
            }
        }
        for (int i = trackedExtra.Count - 1; i >= 0; i--)
        {
            SpaceObject obj = trackedExtra[i];
            if (obj == null) { trackedExtra.RemoveAt(i); continue; } // destroyed: prune
            if (obj.gameObject.activeSelf && !active.Contains(obj)) active.Add(obj);
        }
        return active;
    }

    /// <summary>
    /// Recycle EVERY active pooled object at once (return to the menu / game
    /// over): no gameplay object survives a session reset. Iterates a snapshot
    /// because Return() mutates the pool while we walk it.
    /// </summary>
    public void ReturnAll()
    {
        foreach (SpaceObject obj in EnumerateActive())
        {
            Return(obj);
        }
    }
}
