using UnityEngine;

/// <summary>
/// A pooled visual effect (explosion, spark, smoke puff, ...). Derives from
/// SpaceObject so effects are their own type AND flow through the ObjectPool
/// lifecycle (Init/ResetObject/Get/Return) like everything else.
///
/// The post-animation behavior is NOT decided here — the CALLER passes it as
/// a delegate into SpriteAnimator.Play(), so the effect/pool/animator stay
/// decoupled (see SimpleSpriteAnimator).
/// </summary>
public class Effect : SpaceObject
{
    [HideInInspector]
    public SimpleSpriteAnimator SpriteAnimator;

    protected virtual void Awake()
    {
        SpriteAnimator = GetComponentInChildren<SimpleSpriteAnimator>();
    }
}
