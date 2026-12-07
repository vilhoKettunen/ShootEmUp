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
        // The script owns the size now; scenes author scale 1 (Main/map/UITesting updated).
        transform.localScale = ViewSize();
    }

    /// <summary>World size that exactly covers the camera's orthographic view. Recomputed only
    /// when the camera genuinely changes, not per frame (§2.6).</summary>
    private Vector3 ViewSize()
    {
        float height = mainCamera.orthographicSize * 2f;
        return new Vector3(height * mainCamera.aspect, height, 1f);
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

        Vector3 want = ViewSize();
        if (transform.localScale != want) transform.localScale = want;

        Vector3 pos = transform.position;
        pos.y -= scrollSpeed * Time.deltaTime;

        // Wrap: when the sprite's BOTTOM edge passes the camera's bottom edge,
        // jump it back above the top edge so the scroll loops seamlessly. The
        // sprite is stretched to cover the view, so one band is enough — a solid
        // sky tint with no seams (§2.5: purely decorative, zero gameplay effect).
        Bounds b = spriteRenderer.bounds;
        Vector3 viewport = mainCamera.WorldToViewportPoint(b.min);
        if (viewport.y < 0f)
        {
            pos.y = mainCamera.transform.position.y + b.extents.y * 2f;
        }

        transform.position = pos;
    }
}
