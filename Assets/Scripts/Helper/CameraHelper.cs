using UnityEngine;

/// <summary>
/// Pure C# static helpers that bridge the world/camera boundary — "is this
/// sprite in the camera view?" and "where should I spawn N objects across the
/// top of the camera?".
///
/// Plain C# static class (no MonoBehaviour, no per-object state).
/// Uses Camera.main — the standard scene camera.
/// </summary>
public static class CameraHelper
{
    /// <summary>
    /// True if the sprite's bounds intersect the camera's view frustum.
    /// Used by bullets to know when they have left the play area and should
    /// be returned to the pool.
    ///
    /// Strategy: check the CENTER first (reliable for small objects like
    /// bullets), then fall back to the 4 corners (catches large objects that
    /// straddle the screen edge).
    /// </summary>
    public static bool SpriteBoundsInCameraView(SpriteRenderer sr, Camera cam)
    {
        if (sr == null || cam == null) return false;

        // Check the CENTER first: for small objects (bullets) the 4 corners of
        // the bounds are often just outside the viewport even while the object
        // is clearly on screen, so a corner-only test recycles them too early.
        // The center is the reliable "is it on screen" signal.
        Bounds b = sr.bounds;
        Vector3 center = b.center;
        Vector3 centerViewport = cam.WorldToViewportPoint(center);
        if (centerViewport.x >= 0f && centerViewport.x <= 1f &&
            centerViewport.y >= 0f && centerViewport.y <= 1f &&
            centerViewport.z > 0f)
        {
            return true;
        }

        // Fall back to the corners so a large object that straddles the edge is
        // still considered "in view" while part of it is on screen.
        Vector3[] corners = new Vector3[]
        {
            new Vector3(b.min.x, b.min.y, b.center.z),
            new Vector3(b.max.x, b.min.y, b.center.z),
            new Vector3(b.min.x, b.max.y, b.center.z),
            new Vector3(b.max.x, b.max.y, b.center.z),
        };

        for (int i = 0; i < corners.Length; i++)
        {
            Vector3 viewport = cam.WorldToViewportPoint(corners[i]);
            if (viewport.x >= 0f && viewport.x <= 1f &&
                viewport.y >= 0f && viewport.y <= 1f &&
                viewport.z > 0f)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Spreads `count` spawn positions horizontally across the top of the
    /// camera view. Returns the position for the given `index` (0-based).
    /// Used by enemy spawn.
    ///
    /// The sprite's bounds height is used to push the spawn slightly ABOVE
    /// the top edge so the object enters the view naturally.
    /// </summary>
    public static Vector3 GetSpawnPositionAbove(SpriteRenderer sr, Camera cam, int index, int count)
    {
        if (cam == null) return new Vector3(0f, 5f, 0f);
        if (count <= 0) count = 1;
        if (index < 0) index = 0;
        if (index >= count) index = count - 1;

        // Fractional position across the width: 0.1 .. 0.9 (avoids the very edges).
        float t = (index + 0.5f) / count;
        float viewportX = 0.1f + t * 0.8f;

        // X at that fraction of the visible width, on the camera's own plane —
        // ViewportToWorldPoint with viewport depth would land off-plane (see
        // GetWorldTopY). Y = the TRUE world top edge (GetWorldTopY) pushed above so
        // the object enters the view naturally; account for sprite bounds height when
        // a sprite is provided so the whole object starts off-screen. z stays 0 — the
        // gameplay plane.
        float halfWidth = cam.orthographicSize * cam.aspect;
        float spawnX = cam.transform.position.x - halfWidth + viewportX * (2f * halfWidth);

        float pushAbove = 0.5f;
        if (sr != null)
        {
            pushAbove = Mathf.Max(0.5f, sr.bounds.size.y * 0.75f);
        }
        return new Vector3(spawnX, GetWorldTopY(cam) + pushAbove, 0f);
    }

    /// <summary>
    /// Spawn Y for one row of a wave. FIXED 2026-12-07 round 7: the play area grew to
    /// orthographic size 15 (view height 30 world units) while every row still entered at the
    /// SAME top edge, so enemies stacked into one horizontal band. A wave's rows now enter
    /// spread across the UPPER HALF of the view: row 0 keeps the classic off-screen entry just
    /// above the top edge, and the LAST row enters right at the vertical middle (y = camera
    /// center), evenly spaced in between. Rows therefore occupy ~7 world units of separation
    /// instead of ~1.4 — a real multi-row formation — while still travelling downward past the
    /// player. Pure arithmetic on cached camera values: no Find, no GetComponent (§2.6), and it
    /// is called once per spawn event, never per frame.
    ///
    /// FIXED 2026-12-07 round 14: that spread put rows 1..N INSIDE the view, so a multi-row wave
    /// materialized in full mid-screen instead of flying in from above — and because later waves
    /// spawned at the same fixed lines, the whole spawn area looked like it was sliding down. The
    /// band is now measured upward from the top edge instead of downward into the view: row 0 sits
    /// one sprite-height above the edge (a natural entry), and each later row sits a further
    /// RowSpacing ABOVE that, so every enemy enters off-screen and the formation arrives as a
    /// column that scrolls in. Row spacing scales with orthographicSize so it stays proportional
    /// at any camera size.
    ///
    /// FIXED 2026-12-07 round 14b: rows are numbered from the texture's BOTTOM (wave pixels are
    /// row-major from bottom-left) while this band grows UPWARD, so the mapping is inverted. With the
    /// old order a row spawned one spacing higher per texture row — on a 6-row wave the LAST spawned row
    /// sat ~34 world units above the edge and took ~14s to reach the view at Dropper speed, which is
    /// what looked like "the whole spawning area keeps moving downwards / enemies spawn in a pile that
    /// goes down". Rows are now stacked by SPAWN TIME instead of texture index: row 0 enters immediately
    /// just above the edge, and each later row lands one spacing higher — exactly the gap it will cover
    /// during its own RowInterval — so every row reaches the top edge about one interval after the row
    /// before it and the formation streams in as a column instead of waiting in a high queue.
    /// </summary>
    public static float GetSpawnRowY(Camera cam, SpriteRenderer sr, int row, int totalRows)
    {
        if (cam == null) return 15f;

        float entryAbove = sr != null ? Mathf.Max(0.5f, sr.bounds.size.y * 0.75f) : 0.5f;

        if (totalRows <= 1 || row <= 0)
        {
            // Classic entry: fully above the top edge so the object flies in naturally.
            return GetWorldTopY(cam) + entryAbove;
        }

        // Upward band by spawn time: a row spawned later waits one spacing higher, so it reaches the
        // top edge about one RowInterval after the previous row instead of queueing far above the view.
        // totalRows is intentionally unused beyond the single-row case (§2.6 arithmetic on cached values).
        float rowSpacing = Mathf.Max(1.5f, cam.orthographicSize * 0.45f);
        return GetWorldTopY(cam) + entryAbove + rowSpacing;
    }

    /// <summary>
    /// The camera's TOP edge in WORLD space: transform.position.y + orthographicSize.
    /// Do NOT read it through ViewportToWorldPoint(..., z=1): an orthographic camera
    /// projects along +z from its own plane (the scenes' cameras sit at z=-30), so a
    /// point at z=1 is 31 units IN FRONT of the camera — far below the visible top.
    /// That bug parked the boss at the bottom of the screen (2026-12-07).
    ///
    /// The depth rule for ViewportToWorldPoint in this project: viewport depth =
    /// -camera.transform.position.z lands exactly on the gameplay plane z=0. Use it
    /// for any world comparison; never use viewport depth 1 or 0 blindly.
    /// </summary>
    public static float GetWorldTopY(Camera cam)
    {
        if (cam == null) return 15f;
        return cam.transform.position.y + cam.orthographicSize;
    }

    /// <summary>
    /// ViewportToWorldPoint ON THE GAMEPLAY PLANE (world z=0): viewport depth =
    /// -cam.transform.position.z. Returns world (x, y) at the given viewport point
    /// with z forced to 0 (§2.6 helper so callers never repeat the plane math).
    /// </summary>
    public static Vector3 ViewportToGameplayPlane(Camera cam, Vector3 viewportPoint)
    {
        if (cam == null) return new Vector3(viewportPoint.x * 10f, viewportPoint.y * 10f, 0f);
        Vector3 world = cam.ViewportToWorldPoint(new Vector3(viewportPoint.x, viewportPoint.y, -cam.transform.position.z));
        world.z = 0f;
        return world;
    }

    /// <summary>
    /// Despawn margin for enemies that finished their movement: how far BELOW the
    /// camera's bottom edge (world units) an enemy must travel before it is
    /// recycled to the pool. Kept for documentation/back-compat; the Enemy/Obstacle
    /// recycle lines now use "center fully outside the view" (bottom edge − own
    /// half-height), because a big margin kept invisible enemies counting as
    /// on-screen and stalled wave pacing (2026-12-07).
    /// The margin scales with orthographic size so it behaves the same at any
    /// resolution.
    /// </summary>
    public static float GetDespawnMarginBelow(Camera cam)
    {
        if (cam == null) return 3f;
        return Mathf.Max(2f, cam.orthographicSize * 0.5f);
    }

    /// <summary>
    /// The SpriteRenderer used for spawn sizing. Prefabs carry their visible
    /// sprite inconsistently (some on the root, some on a child), so this checks
    /// BOTH and prefers whichever actually has a sprite assigned — a renderer with
    /// no sprite would report a 1×1 default bounds and place spawns wrong
    /// (§2.6: resolved per spawn event, never per frame).
    /// </summary>
    public static SpriteRenderer FindSprite(GameObject go)
    {
        if (go == null) return null;

        // FIXED 2026-12-07 round 8b (verifier D5): the root shortcut below did NOT check
        // `enabled`, so it contradicted this helper's own rule. Boss.prefab is exactly that case:
        // a DISABLED root renderer carrying a placeholder 1×1 sprite, with the real 2.44×7.48
        // sprite on a child at scale ~0.36. The shortcut handed back the phantom 1×1 renderer, so
        // every measurement derived from it (patrol band, hover line, spawn height) used the wrong
        // bounds — the boss entered the view ~1.5 units too low and its sprite was mis-sized in the
        // math. Only an ENABLED renderer actually draws, so only one may define the visible bounds.
        SpriteRenderer root = go.GetComponent<SpriteRenderer>();
        if (root != null && root.sprite != null && root.enabled) return root;

        SpriteRenderer[] all = go.GetComponentsInChildren<SpriteRenderer>();
        for (int i = 0; i < all.Length; i++)
        {
            // Only ENABLED renderers actually draw — a disabled root renderer with a
            // sprite would otherwise win this lookup and report phantom bounds.
            if (all[i] != null && all[i].enabled && all[i].sprite != null) return all[i];
        }
        return root; // none has a sprite: keep whatever the root had (may be null)
    }

    /// <summary>
    /// Y line fully BELOW the camera's bottom edge for a sprite: bottom edge minus
    /// its own half-height — an object whose CENTER is under this line has left the
    /// view completely and can be recycled (§2.6: computed once per spawn, never per
    /// frame). Uses GetWorldTopY-style plane math (see above), NOT ViewportToWorldPoint
    /// at z=1.
    /// </summary>
    public static float GetBottomExitY(Camera cam, SpriteRenderer sr)
    {
        if (cam == null) return float.MinValue;
        float spriteHalfHeight = sr != null ? sr.bounds.extents.y : 0.5f;
        return cam.transform.position.y - cam.orthographicSize - spriteHalfHeight;
    }

    /// <summary>
    /// Horizontal patrol bounds for a hovering object (the boss): the camera's
    /// visible X band INSET by half the sprite width + a margin, so a sweep
    /// between these two X values keeps the whole sprite inside the screen at any
    /// aspect ratio. Computed once per pool Get from the camera + sprite bounds,
    /// never per frame (§2.6). Returns false when no camera exists — callers then
    /// keep their own spawn-derived bounds instead of inventing numbers.
    /// Center = the camera plane's own x (transform.position), NOT a viewport point
    /// at z=1 (see GetWorldTopY for why that projection is off-plane).
    /// </summary>
    public static bool TryGetHorizontalBand(Camera cam, SpriteRenderer sr, float margin, out float minX, out float maxX)
    {
        minX = 0f; maxX = 0f;
        if (cam == null) return false;

        Vector3 center = cam.transform.position;
        float halfWidth = cam.orthographicSize * cam.aspect; // ortho half-width in world units

        float spriteHalf = 0.5f;
        if (sr != null) spriteHalf = sr.bounds.extents.x; // bounds already include scale

        minX = center.x - halfWidth + spriteHalf + margin;
        maxX = center.x + halfWidth - spriteHalf - margin;
        return true;
    }

    /// <summary>
    /// Cached Camera.main lookup (one call per use, never per-frame from callers).
    /// Returns false when no MainTag camera exists — callers fall back safely.
    /// </summary>
    public static bool TryMainCamera(out Camera cam)
    {
        cam = Camera.main;
        return cam != null;
    }
}
