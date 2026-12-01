using System;
using UnityEngine; // Texture2D + Color32 only — pixel data, no engine services.

// PURE C#: no MonoBehaviour, no scene references, no Time, no Find*. The
// generator turns player-chosen difficulty settings into a wave TEXTURE in
// memory: same pixel format the teacher's task-8 pipeline reads (RGB = pool
// ColorID, black = empty cell, rows bottom-to-top = spawn order).

/// <summary>
/// Procedural wave authoring — OUR design decision on top of the teacher's
/// pipeline (his 8.md text explicitly allows wave data without the editor).
///
/// A "scripted wave" claim is kept honest by the SEED: same settings + seed →
/// byte-identical texture, so a run is reproducible like an authored level.
/// Weighted selection = classic loot-table cumulative-sum pick; density decides
/// how many cells of each row are filled; everything else stays black (empty).
/// </summary>
public static class WaveGenerator
{
    /// <summary>Columns of every generated wave grid (spawn slots across the screen).</summary>
    public const int Width = 12;

    /// <summary>Rows of a normal generated wave.</summary>
    public const int NormalRows = 6;

    /// <summary>Black = "empty cell" in the teacher's pixel convention — never a spawn.</summary>
    private static readonly Color32 Empty = new Color32(0, 0, 0, 255);

    /// <summary>
    /// Generate one wave texture.
    /// </summary>
    /// <param name="types">Spawnable types (ColorID + weight). Cells pick from these.</param>
    /// <param name="density">Expected filled cells per row (clamped to Width).</param>
    /// <param name="rows">Row count (bottom row spawns first).</param>
    /// <param name="random">Seeded RNG owned by the caller — deterministic runs.</param>
    public static Texture2D GenerateWave(System.Random random, WaveSpawnType[] types, float density, int rows = NormalRows)
    {
        if (random == null || types == null || types.Length == 0 || rows <= 0)
        {
            throw new ArgumentException("WaveGenerator needs a seeded Random, at least one spawn type and >0 rows.");
        }

        Texture2D texture = new Texture2D(Width, rows, TextureFormat.RGBA32, false);
        Color32[] pixels = new Color32[Width * rows];

        float totalWeight = 0f;
        foreach (WaveSpawnType t in types) totalWeight += Mathf.Max(0f, t.Weight);
        int cellsPerRow = Mathf.Clamp(Mathf.RoundToInt(density), 0, Width);

        for (int y = 0; y < rows; y++)
        {
            // Fill `cellsPerRow` DISTINCT columns per row (never two spawns in one slot).
            for (int c = 0; c < cellsPerRow; c++)
            {
                int x = random.Next(Width);
                int guard = 0;
                // Color32 has no ==/!= operators (Unity 6): compare component-wise.
                while ((pixels[y * Width + x].r != Empty.r || pixels[y * Width + x].g != Empty.g
                        || pixels[y * Width + x].b != Empty.b) && guard < Width)
                {
                    x = (x + 1) % Width;
                    guard++;
                }
                if (guard >= Width) break; // row is full

                pixels[y * Width + x] = PickWeighted(types, totalWeight, random);
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply();
        return texture;
    }

    /// <summary>
    /// The boss wave: a fixed single-cell grid (one yellow ColorID in the middle
    /// column). Boss placement is NOT random — spec says one boss after 5-10 waves.
    /// </summary>
    public static Texture2D GenerateBossWave(Color32 bossColorID)
    {
        Texture2D texture = new Texture2D(Width, 1, TextureFormat.RGBA32, false);
        Color32[] pixels = new Color32[Width];
        for (int x = 0; x < Width; x++) pixels[x] = Empty;
        pixels[Width / 2] = bossColorID;
        texture.SetPixels32(pixels);
        texture.Apply();
        return texture;
    }

    /// <summary>Cumulative-sum weighted pick over the type list.</summary>
    private static Color32 PickWeighted(WaveSpawnType[] types, float totalWeight, System.Random random)
    {
        if (totalWeight <= 0f) return types[types.Length - 1].ColorID;

        double roll = random.NextDouble() * totalWeight;
        double running = 0;
        foreach (WaveSpawnType t in types)
        {
            running += Mathf.Max(0f, t.Weight);
            if (roll <= running) return t.ColorID;
        }
        return types[types.Length - 1].ColorID;
    }
}
