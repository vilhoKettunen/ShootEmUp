using UnityEngine;

/// <summary>
/// DECORATIVE scrolling starfield / background — allowed as scene content under
/// rule §2.5 because NOTHING functional depends on it: if the object is missing,
/// disabled, or the scene has none, gameplay is unaffected.
///
/// Self-contained: caches its SpriteRenderer once (§2.6), wraps the sprite back
/// to just above the camera's top edge when it scrolls fully out of view — a
/// seamless endless scroll with no external spawner. Speed can be nudged by
/// WaveManager's lap ramp through ApplicationController (optional feel).
/// </summary>
public class ScrollingBackground : MonoBehaviour
{
    [Tooltip("Scroll speed in world units per second (downward).")]
    [SerializeField] private float scrollSpeed = 1.5f;

    /// <summary>The star sprite is authored small and tiled, so one band is exactly ONE tile: the
    /// wrap distance equals its own height. Keep this aligned with the scene's Sprite Size.</summary>
    [Tooltip("Vertical size of one tile in world units (the sprite is tiled, not stretched).")]
    [SerializeField] private float tileSize = 30f;

    private SpriteRenderer spriteRenderer;
    private Camera mainCamera;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>(); // once (§2.6)
        mainCamera = Camera.main;                        // once (§2.6)

        // Decorative only: never block gameplay if the scene has no camera yet.
        if (spriteRenderer == null || mainCamera == null) return;

        // FIXED 2026-12-07 round 8 ("the whole sky is flat blue"): this resized the sprite to
        // the full view while the scene's authored Transform scale stayed at 40x40, so a 1x1 star
        // field became an 80x80-unit block stretched into a solid tint with no stars visible.
        // FIXED round 14: a STRETCHED sprite cannot repeat — one band scrolls down and the sky
        // below it is empty until it wraps, which reads as "the background stops". The renderer
        // now TILES (SpriteRenderer.drawMode = Tiled), so the band is one tile of stars repeated
        // across a view-height strip and the wrap lands seamlessly. Transform scale stays 1; the
        // renderer's m_Size owns the world size (§2.8: authored once in the scene, not tuned live).
        spriteRenderer.drawMode = UnityEngine.SpriteDrawMode.Tiled;
        ApplyTileSize();
    }

    /// <summary>World size of the scrolling strip: one tile tall (the wrap distance) and wide enough
    /// to cover the camera's view. Recomputed only when the camera genuinely changes (§2.6).</summary>
    private void ApplyTileSize()
    {
        float halfHeight = mainCamera.orthographicSize;
        float width = 2f * halfHeight * mainCamera.aspect;
        spriteRenderer.size = new Vector2(width, tileSize);
    }

    /// <summary>Frame tick: scroll down, wrap at the bottom, and re-size only if the camera moved
    /// or changed its orthographic size (comparison of cached values — no lookups §2.6).</summary>
    private void Update()
    {
        if (spriteRenderer == null) return;

        // FIXED 2026-12-07 round 8: Camera.main can still be null in Awake when the hub boots
        // before this scene's camera exists — re-resolve lazily while null (a rare Find, never
        // per-frame once found §2.6) so a decorative background cannot stay stuck at boot size.
        if (mainCamera == null) mainCamera = Camera.main;
        if (mainCamera == null) return;

        float halfWidth = mainCamera.orthographicSize * mainCamera.aspect;
        float wantWidth = 2f * halfWidth;
        Vector2 current = spriteRenderer.size;
        if (!Mathf.Approximately(current.y, tileSize) || !Mathf.Approximately(current.x, wantWidth))
        {
            ApplyTileSize();
        }

        Vector3 pos = transform.position;
        pos.y -= scrollSpeed * Time.deltaTime;

        // Wrap: when the strip's BOTTOM edge passes the camera's bottom edge, jump it up by exactly
        // one tile height. Because the sprite is tiled and the strip is view-height tall, that shift
        // lands the pattern on itself — a seamless endless scroll with no visible seam (§2.5: purely
        // decorative, zero gameplay effect).
        Bounds b = spriteRenderer.bounds;
        Vector3 viewport = mainCamera.WorldToViewportPoint(b.min);
        if (viewport.y < 0f)
        {
            pos.y += tileSize;
        }

        transform.position = pos;
    }
}
