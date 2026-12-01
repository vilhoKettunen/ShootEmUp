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

        // Size to cover the whole orthographic view at spawn, so the first frame
        // already shows a background instead of the camera's clear color.
        float height = mainCamera.orthographicSize * 2f;
        float width = height * mainCamera.aspect;
        transform.localScale = new Vector3(width, height, 1f);
    }

    private void Update()
    {
        if (spriteRenderer == null || mainCamera == null) return;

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
