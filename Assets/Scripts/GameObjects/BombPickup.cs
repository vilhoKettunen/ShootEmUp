using UnityEngine;

/// <summary>
/// Collectable payload: +1 bomb (capped by ApplicationController.MaxBombs).
/// Bombs are controller STATE, not a GameObject (screen-clear is a rule, not an
/// object) — this pickup only grants the charge (§2.7: game state lives in
/// ApplicationController; identity by type §2.3).
/// </summary>
public class BombPickup : Collectable
{
    public override string PayloadDescription => "BOMB (+1, max " + ApplicationController.MaxBombs + ")";
}
