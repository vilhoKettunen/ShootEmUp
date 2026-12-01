using UnityEngine;

/// <summary>
/// Collectable payload: +1 extra life (capped by ApplicationController.MaxLives).
/// One script per interactive object (§2.2); identity by TYPE in
/// PlayerController.Collect (§2.3 — no tags). The player applies the payload;
/// this class only carries it and recycles itself like every Collectable.
/// </summary>
public class ExtraLife : Collectable
{
    public override string PayloadDescription => "EXTRA LIFE (+1, max " + ApplicationController.MaxLives + ")";
}
