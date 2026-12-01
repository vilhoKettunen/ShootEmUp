using System;
using UnityEngine;
using TMPro;
using UnityEngine.UI;

/// <summary>
/// The in-game HUD (spec UI: lives, weapon + level, bombs, score — plus HP and
/// a boss health bar that appears while a boss is on screen).
///
/// It plugs into the UI view system: a Canvas prefab registered in the UI
/// prefab's UiViewsList (LayerHUD), default state Hidden. Game code PUSHES
/// values in through the Update* methods — the HUD never polls game objects
/// (§2.7 inversion: ApplicationController subscribes to gameplay events and
/// forwards them here; views subscribe to nothing).
///
/// Exposes a static Instance so controllers can push updates without holding
/// a UIController reference (null-safe: while the menu is up there may be no HUD).
/// </summary>
public class UiViewHud : UiView
{
    [SerializeField] private TextMeshProUGUI weaponText;
    [SerializeField] private TextMeshProUGUI levelText;
    [SerializeField] private TextMeshProUGUI healthText;

    [Header("Session stats (spec HUD: score / lives / bombs)")]
    [SerializeField] private TextMeshProUGUI scoreText;
    [SerializeField] private TextMeshProUGUI livesText;
    [SerializeField] private TextMeshProUGUI bombsText;

    [Header("Boss bar (shown while a boss is alive)")]
    [Tooltip("Root GameObject of the boss bar — hidden unless a boss is on screen.")]
    [SerializeField] private GameObject bossBarRoot;
    [SerializeField] private Slider bossHealthSlider;

    private static UiViewHud instance;

    /// <summary>Safe accessor — null when the HUD view isn't in the scene (e.g. main menu).</summary>
    public static UiViewHud Instance => instance;

    protected override void Awake()
    {
        base.Awake();
        instance = this;

        if (bossBarRoot != null) bossBarRoot.SetActive(false); // only visible during boss waves
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }
    }

    /// <summary>Push the current weapon name into the HUD.</summary>
    public void UpdateWeapon(string weaponName)
    {
        if (weaponText != null)
        {
            weaponText.text = "Weapon: " + weaponName;
        }
    }

    /// <summary>Push the player's weapon level into the HUD.</summary>
    public void UpdateLevel(int level)
    {
        if (levelText != null)
        {
            levelText.text = "Level: " + level;
        }
    }

    /// <summary>Push the current HP value into the HUD.</summary>
    public void UpdateHealth(int health)
    {
        if (healthText != null)
        {
            healthText.text = "HP: " + health;
        }
    }

    /// <summary>Score as 7 zero-padded digits ("0012345") — arcade-style, stable width.</summary>
    public void UpdateScore(long score)
    {
        if (scoreText != null)
        {
            scoreText.text = score.ToString("D7");
        }
    }

    /// <summary>Push the remaining lives count.</summary>
    public void UpdateLives(int lives)
    {
        if (livesText != null)
        {
            livesText.text = "Lives: " + lives;
        }
    }

    /// <summary>Push the bomb charge count.</summary>
    public void UpdateBombs(int bombs)
    {
        if (bombsText != null)
        {
            bombsText.text = "Bombs: " + bombs;
        }
    }

    /// <summary>Show/hide the boss health bar (boss wave start / boss death).</summary>
    public void SetBossBarVisible(bool visible)
    {
        if (bossBarRoot != null) bossBarRoot.SetActive(visible);
    }

    /// <summary>Push boss HP as a 0..1 fraction of its max.</summary>
    public void UpdateBossHealth(float fraction)
    {
        if (bossHealthSlider != null)
        {
            bossHealthSlider.value = Mathf.Clamp01(fraction);
        }
    }
}
