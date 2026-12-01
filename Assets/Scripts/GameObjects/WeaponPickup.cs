using UnityEngine;

/// <summary>
/// A concrete collectable that represents a WEAPON PICKUP dropped by enemies.
/// It carries a reference to a specific SOWeaponSpecs asset (e.g. "MachineGun",
/// "Laser", "Spread") — that IS the pickup's payload.
///
/// The PAYLOAD RULES (same weapon → level up; different weapon → switch but
/// KEEP the global level) are applied by PlayerController.Collect(WeaponPickup)
/// — the player owns weapon state (§2.7). This class only:
///   • exposes WeaponSpecs (the payload),
///   • describes what collection WOULD do for logs/tests,
///   • recycles itself to the pool in Collect().
///
/// No FindObjectOfType anywhere (§2.6): the player reaches the pickup through
/// the collision callback, not the other way around.
/// </summary>
public class WeaponPickup : Collectable
{
    [Header("Payload")]
    [Tooltip("The weapon this pickup represents. The player switches to or levels up this specific weapon when collected.")]
    [SerializeField] private SOWeaponSpecs weaponSpecs;

    /// <summary>The weapon asset this pickup grants (read by PlayerController.Collect).</summary>
    public SOWeaponSpecs WeaponSpecs => weaponSpecs;

    /// <summary>
    /// Human-readable description of what this pickup does, computed from the
    /// player's STATIC current-weapon snapshot (PlayerController.CurrentWeaponName
    /// / CurrentLevel are static data — no scene lookup §2.6).
    /// </summary>
    public override string PayloadDescription
    {
        get
        {
            if (weaponSpecs == null)
            {
                return "NO WEAPON ASSIGNED";
            }

            string weaponName = weaponSpecs.WeaponName;

            // Compare with the player's current weapon to describe the outcome.
            string currentWeaponName = PlayerController.CurrentWeaponName;
            int currentLevel = PlayerController.CurrentLevelSnapshot;

            if (currentWeaponName != null)
            {
                if (weaponName == currentWeaponName)
                {
                    int nextLevel = Mathf.Min(currentLevel + 1, weaponSpecs.MaxLevel);
                    return "LEVEL UP " + weaponName + " from Lv." + currentLevel + " to Lv." + nextLevel;
                }
                else
                {
                    int clampedLevel = Mathf.Clamp(currentLevel, 1, weaponSpecs.MaxLevel);
                    return "SWITCH to " + weaponName + " at Lv." + clampedLevel + " (keeping global level " + currentLevel + ")";
                }
            }

            return "PICKUP: " + weaponName;
        }
    }

    /// <summary>
    /// The pickup ritual for a weapon pickup: log the payload briefly and
    /// recycle to the pool. The PLAYER's Collect(WeaponPickup) applies the
    /// actual weapon rules — this side only tidies itself up. NO base.Collect():
    /// that would Return a second time (§2.7 single-owner lifecycle).
    /// </summary>
    public override void Collect()
    {
        Debug.Log("[WeaponPickup] Collected: " + PayloadDescription);

        // Recycle to the pool (collectables are pooled, not destroyed).
        SingletonMono<ApplicationController>.CurrentSafe?.ObjectPool.Return(this);
    }
}
