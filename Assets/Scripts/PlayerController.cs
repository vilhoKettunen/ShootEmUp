using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The player ship. A SpaceObject that can be damaged, and that owns the
/// weapon state + firing timing for the player.
///
/// Responsibilities (§2.7 — kept separated on purpose):
///   - MOVEMENT from input EVENTS (OnMove / OnFireDown raised by InputController).
///     PlayerController never touches InputSystem_Actions itself (§2.1: input
///     handling does not leak here).
///   - WEAPON STATE: the current weapon (SOWeaponSpecs) + a GLOBAL weapon level
///     that persists across weapon switches. Weapon pickups apply their payload
///     through Collect().
///   - FIRING TIMING: the player owns the fire timer — the weapon data asset
///     only supplies the interval number.
///   - OWN HIT RESPONSE: TakeDamage (via IDamageable) + Collect + OnCollision
///     (what touching each object type means for the player).
///
/// What lives ELSEWHERE on purpose (§2.7):
///   audio      → AudioController (player raises OnShotFired, AC plays it)
///   HUD        → UiViewHud (player raises events, the view listens)
///   game state → ApplicationController (lives/bombs/score/respawn; player
///                raises OnPlayerDied and goes quiet until Rebirth())
/// </summary>
public class PlayerController : SpaceObject, IDamageable
{
    [Header("Movement")]
    [SerializeField] private float moveSpeed = 8f;

    [Header("Weapon")]
    [Tooltip("The weapon the player starts with (e.g. MachineGun).")]
    [SerializeField] private SOWeaponSpecs defaultWeapon;
    [Tooltip("All weapon types the player can switch between (1/2/3 keys via InputController.OnWeaponSelect).")]
    [SerializeField] private List<SOWeaponSpecs> weaponSpecs = new List<SOWeaponSpecs>();

    [Header("Health")]
    [Tooltip("Player hit points PER LIFE. At 0 the player dies; ApplicationController owns lives + respawn.")]
    [SerializeField] private int startHitPoints = 50;

    private int hitPoints;
    private Vector2 moveInput;

    // Play-area clamp caches (§2.6: resolved lazily once, never re-found per frame).
    private UnityEngine.Camera playAreaCamera;
    private SpriteRenderer playAreaSprite;

    private Weapon currentWeapon;
    private int currentLevel = Weapon.MinLevel; // GLOBAL level — persists across weapon switches
    private float fireTimer;
    private bool isFiringHeld; // true while the fire key is held (performed..canceled)

    /// <summary>The player's current weapon state (read-only).</summary>
    public Weapon CurrentWeapon => currentWeapon;

    /// <summary>The player's global weapon level (1..max of current weapon).</summary>
    public int CurrentLevel => currentLevel;

    /// <summary>Static snapshot of the live player's position (Vector2.zero = no player / inactive).</summary>
    public static Vector2 CurrentPosition { get; private set; }

    /// <summary>Static snapshot of the live player's weapon name (null = no player / no weapon).</summary>
    public static string CurrentWeaponName => CurrentPlayer != null && CurrentPlayer.CurrentWeapon != null ? CurrentPlayer.CurrentWeapon.Name : null;

    /// <summary>Static snapshot of the live player's global level (0 when no player).</summary>
    public static int CurrentLevelSnapshot => CurrentPlayer != null ? CurrentPlayer.currentLevel : 0;

    /// <summary>The live player instance or null — NON-CREATING (§2.6: listeners never trigger singleton auto-creation).
    /// Set from OnEnable/OnDisable below rather than through a SingletonMono, because the ship is POOLED:
    /// several instances exist and Get/Return flip their active state (§2.7).</summary>
    public static PlayerController CurrentPlayer { get; private set; }

    #region Events (the ONLY way outsiders learn about player happenings)

    /// <summary>Raised after a bullet was fired: (weapon name, shoot clip). AudioController plays the sound (§2.7).</summary>
    public event Action<string, UnityEngine.AudioClip> OnShotFired;

    /// <summary>Raised on weapon change: (name, level).</summary>
    public event Action<string, int> OnWeaponChanged;

    /// <summary>Raised whenever player HP changes: (current, max). Drives the HUD health readout.</summary>
    public event Action<int, int> OnHealthChanged;

    /// <summary>Raised once when HP reaches 0 with the ship that died as `sender`, so a pooled owner can
    /// tell which instance reported it (§2.3 identity by type/reference, never by tags).</summary>
    public event Action<object> OnPlayerDied;

    #endregion

    #region Unity lifecycle

    /// <summary>
    /// One-time setup: seeds HP from the prefab's default and initializes the
    /// starting weapon. Input arrives through events — subscribed in OnEnable so
    /// a pooled/respawned ship re-subscribes automatically (§2.1).
    /// </summary>
    private void Awake()
    {
        hitPoints = startHitPoints; // seed HP from the prefab's default
        InitializeWeapon();
    }

    /// <summary>Subscribes to InputController events while the ship is active.</summary>
    protected void OnEnable()
    {
        CurrentPosition = transform.position;
        CurrentPlayer = this; // this pooled ship is now THE live player

        if (InputController.Current != null)
        {
            InputController.Current.OnMove += HandleMove;
            InputController.Current.OnFireDown += HandleFireDown;
            InputController.Current.OnWeaponSelect += HandleWeaponSelect;
        }
    }

    /// <summary>Unsubscribes when the ship is deactivated (dead / pooled).</summary>
    protected void OnDisable()
    {
        if (InputController.Current != null)
        {
            InputController.Current.OnMove -= HandleMove;
            InputController.Current.OnFireDown -= HandleFireDown;
            InputController.Current.OnWeaponSelect -= HandleWeaponSelect;
        }

        CurrentPosition = Vector2.zero;
        if (CurrentPlayer == this) CurrentPlayer = null; // back in the pool: no live player
        isFiringHeld = false;
        moveInput = Vector2.zero; // +=/-= symmetry (§2.7 event discipline)
    }

    /// <summary>InputController.OnMove handler — remember the current vector.</summary>
    private void HandleMove(Vector2 input)
    {
        moveInput = input;
    }

    /// <summary>InputController.OnFireDown handler — held-fire state edges.</summary>
    private void HandleFireDown(bool down)
    {
        isFiringHeld = down;
    }

    /// <summary>InputController.OnWeaponSelect handler — index into weaponSpecs (guarded).</summary>
    private void HandleWeaponSelect(int index)
    {
        if (index >= 0 && index < weaponSpecs.Count)
        {
            SetWeapon(weaponSpecs[index]);
        }
    }

    /// <summary>
    /// Per-frame update:
    ///   1. Move the ship by the current input * speed * frame time.
    ///   2. While the fire key is held, try to fire (gated by the cooldown).
    /// No test hooks, no audio, no HUD — those all flow through events now.
    /// </summary>
    private void Update()
    {
        // FIXED 2026-12-07 round 11: only a ship that is actually IN PLAY may move, publish its position,
        // or fire. The pool keeps several instances alive (deactivated ones wait in their queue), and an
        // instance whose state was left inconsistent would otherwise drift across the screen and become the
        // aim target enemies read from CurrentPosition — visible as extra ships with their own behaviour.
        // IsActive/IsAlive are the shared SpaceObject play gates (§2.7 one rule for every object).
        if (!IsActive || !IsAlive) return;

        Vector3 movement = new Vector3(moveInput.x, moveInput.y, 0f);
        transform.position += movement * moveSpeed * Time.deltaTime;
        ClampToPlayArea(); // the ship never leaves the visible play area (see below)
        CurrentPosition = transform.position; // aim snapshot for enemies/boss

        // Continuous fire: while the key is held, try to fire every frame.
        // FireAtInterval() gates it with the fireTimer cooldown, so holding the
        // key auto-fires at the weapon's fire rate and spams can't exceed it.
        if (isFiringHeld)
        {
            FireAtInterval();
        }
    }

    #endregion

    /// <summary>
    /// Keeps the ship INSIDE the visible play area. Bounds come from camera + sprite bounds,
    /// measured lazily (§2.6: no Find/GetComponent per frame — Camera.main is a cached static
    /// and only re-read while null, the same pattern Enemy/Obstacle use; the sprite renderer is
    /// fetched once). Why clamp instead of wall colliders: the ship is POOLED and its motion is
    /// this class's own responsibility (§2.7), and the orthographic view rectangle is exactly
    /// what enemies/bullets recycle against too — one shared notion of "the play area".
    /// </summary>
    private void ClampToPlayArea()
    {
        if (playAreaCamera == null) playAreaCamera = Camera.main; // lazy once (§2.6)
        if (playAreaCamera == null) return;
        if (playAreaSprite == null) playAreaSprite = CameraHelper.FindSprite(gameObject); // once

        Vector3 center = playAreaCamera.transform.position;
        float halfH = playAreaCamera.orthographicSize;
        float halfW = playAreaCamera.orthographicSize * playAreaCamera.aspect;
        Vector2 ext = playAreaSprite != null ? playAreaSprite.bounds.extents : new Vector2(0.5f, 0.5f);

        Vector3 pos = transform.position;
        pos.x = Mathf.Clamp(pos.x, center.x - halfW + ext.x, center.x + halfW - ext.x);
        pos.y = Mathf.Clamp(pos.y, center.y - halfH + ext.y, center.y + halfH - ext.y);
        pos.z = 0f; // the gameplay plane: a pooled ship must never drift in depth
        transform.position = pos;
    }

    #region Firing (fireRate is the player's responsibility)

    /// <summary>
    /// Fire-rate gate: the player owns the timer, the weapon only supplies the
    /// interval number. Called every frame while the fire key is held — the
    /// fireTimer cooldown is what keeps the rate from exceeding the weapon's interval.
    /// </summary>
    private void FireAtInterval()
    {
        if (currentWeapon == null)
        {
            return;
        }

        fireTimer -= Time.deltaTime;
        if (fireTimer > 0f)
        {
            return; // still cooling down
        }

        fireTimer = currentWeapon.FireInterval;
        FireCurrentWeapon();
    }

    /// <summary>
    /// Fire ONE bullet from the current weapon:
    ///   1. Get a pooled Bullet.
    ///   2. Place it at the weapon's spawn offset from the player.
    ///   3. Mark the player as the bullet's OWNER + set the current level's
    ///      damage — the owner is what makes it a "player bullet" (§2.3).
    ///   4. Raise OnShotFired — AudioController plays the sound (§2.7: no audio here).
    /// </summary>
    private void FireCurrentWeapon()
    {
        if (currentWeapon.BulletPrefab == null)
        {
            Debug.LogError("[PlayerController] Weapon '" + currentWeapon.Name + "' has no BulletPrefab assigned.");
            return;
        }

        // Get a ready bullet from the pool (the pool keys on the GameObject
        // prefab and resolves the ROOT Bullet component internally).
        Bullet b = SingletonMono<ApplicationController>.CurrentSafe?.ObjectPool.Get<Bullet>(currentWeapon.BulletPrefab);
        if (b == null)
        {
            Debug.LogError("[PlayerController] ObjectPool.Get<Bullet> returned null — is the bullet prefab in PoolSpaceObjects?");
            return;
        }

        // Position it (the pool returns it at whatever position it was last at;
        // the spawner is responsible for placing it).
        b.transform.position = transform.position + new Vector3(currentWeapon.SpawnOffset.x, currentWeapon.SpawnOffset.y, 0f);

        // Set owner = player + damage = the current level's damage.
        b.SetOwnerAndDamage(this, currentWeapon.CurrentDamage);

        OnShotFired?.Invoke(currentWeapon.Name, currentWeapon.ShootAudioClip);
    }

    #endregion

    #region Weapon state + switching (global level)

    /// <summary>
    /// Sets up the player's starting weapon (the defaultWeapon asset).
    /// </summary>
    private void InitializeWeapon()
    {
        if (defaultWeapon == null)
        {
            Debug.LogWarning("[PlayerController] No defaultWeapon assigned — the player cannot fire.");
            return;
        }

        SetWeapon(defaultWeapon);
    }

    /// <summary>
    /// Switches the player's weapon and KEEPS the player's global level
    /// (clamped to the new weapon's max). Raises OnWeaponChanged for the HUD.
    /// </summary>
    public void SetWeapon(SOWeaponSpecs specs)
    {
        if (specs == null)
        {
            return;
        }

        currentWeapon = new Weapon(specs, currentLevel);
        fireTimer = 0f;

        OnWeaponChanged?.Invoke(currentWeapon.Name, currentLevel);
    }

    /// <summary>Level up (clamped to the current weapon's maxLevel).</summary>
    public void IncreaseLevel()
    {
        SetLevel(currentLevel + 1);
    }

    /// <summary>Level down (clamped to 1). Kept for balance testing.</summary>
    public void DecreaseLevel()
    {
        SetLevel(currentLevel - 1);
    }

    /// <summary>
    /// Changes the player's global weapon level (clamped to the weapon's
    /// range) and rebuilds the current Weapon at the new level. Raises
    /// OnWeaponChanged so HUD stays in sync.
    /// </summary>
    public void SetLevel(int newLevel)
    {
        if (currentWeapon == null)
        {
            return;
        }

        currentLevel = Mathf.Clamp(newLevel, Weapon.MinLevel, currentWeapon.MaxLevel);
        currentWeapon = new Weapon(currentWeapon.Specs, currentLevel);

        OnWeaponChanged?.Invoke(currentWeapon.Name, currentLevel);
    }

    /// <summary>Reset the global level to 1 (used by death respawn: weapon resets to start type + power).</summary>
    public void ResetLevel()
    {
        SetLevel(Weapon.MinLevel);
    }

    #endregion

    #region SpaceObject / IDamageable / Collectable hooks

    /// <summary>
    /// The player's own hit response: reduce HP, raise the event for the HUD,
    /// and at 0 HP call Die(). Lives/respawn are ApplicationController's job (§2.7).
    /// </summary>
    public void TakeDamage(int amount)
    {
        if (!IsAlive) return; // ignore hits while dead (also covers invulnerability windows: AC can simply not route hits)

        hitPoints -= amount;
        Debug.Log("[Player] Took " + amount + " damage → HP: " + hitPoints);

        // FIXED 2026-12-07 round 8: announce a CLAMPED value and never a negative one. The HUD used
        // to render whatever arrived here, so the killing blow printed "HP: -1"; the clamp keeps the
        // internal subtraction honest while presentation stays legal (§2.7 presentation boundary).
        OnHealthChanged?.Invoke(Mathf.Clamp(hitPoints, 0, startHitPoints), startHitPoints);

        if (hitPoints <= 0)
        {
            hitPoints = 0;
            Die();
        }
    }

    /// <summary>Refill HP to the prefab's start value and announce it (respawn path).</summary>
    public void RestoreHealth()
    {
        hitPoints = startHitPoints;
        OnHealthChanged?.Invoke(hitPoints, startHitPoints);
    }

    /// <summary>Max HP per life — HUD bar denominator.</summary>
    public int MaxHitPoints => startHitPoints;

    /// <summary>Current HP of this ship. Read-only snapshot for the hub's HUD push (§2.7: the HUD
    /// is driven by ApplicationController, so it needs the value, not write access). FIXED 2026-12-07
    /// round 8: before this existed the hub could only show MaxHitPoints, so a damaged ship read as
    /// full and a dead one kept its negative leftover on screen.</summary>
    public int CurrentHitPoints => hitPoints;

    /// <summary>
    /// Invulnerability window (respawn grace): true = shots/contact pass through.
    /// ApplicationController arms it after respawn/wave edges and counts it down
    /// (§2.7: the window is GAME STATE — AC owns timing, we only honor the flag).
    /// </summary>
    public bool IsInvulnerable { get; set; }

    /// <summary>
    /// Pool "Return" hook: a ship leaving play loses its grace window. FIXED 2026-12-07 round 12
    /// (verifier D2): the countdown coroutine used to be the only place that cleared this flag, and it
    /// exits early when the ship is no longer the live one — so an instance could go back into the queue
    /// still immune and come later as an unkillable ship (shots and contact pass through it). Per-life
    /// state belongs to the object, and the pool's Return hook is the one place that ends a life (§2.7;
    /// no new class §2.1, no Inspector field §2.8).
    /// </summary>
    public override void ResetObject()
    {
        IsInvulnerable = false;
    }

    /// <summary>
    /// The player's death ritual: mark dead + raise OnPlayerDied once, with THIS instance as sender.
    /// ApplicationController decides what a death MEANS (life lost, respawn or game over) and owns the
    /// retirement of the ship (§2.7); passing `this` is what lets it retire the RIGHT instance when the
    /// ship is pooled and several copies exist.
    /// </summary>
    public override void Die()
    {
        base.Die(); // sets IsAlive = false + logs
        Debug.Log("[Player] Player has died.");
        OnPlayerDied?.Invoke(this);
    }

    /// <summary>
    /// Respawn ritual (called by ApplicationController after a death, once the
    /// respawn delay elapsed): alive again, full HP, weapon reset to the start
    /// type at level 1 (spec: death resets weapon + power). Placement is the
    /// controller's job — it puts us at the bottom-center spawn point.
    /// </summary>
    public void Rebirth()
    {
        IsAlive = true;
        RestoreHealth();
        SetWeapon(defaultWeapon);
        ResetLevel();
        fireTimer = 0f;
        isFiringHeld = false;
        moveInput = Vector2.zero;
    }

    /// <summary>
    /// Collectable hook — the player owns the "what do I gain" logic
    /// (separation of responsibilities). The collectable points the player at
    /// itself; we apply the payload by TYPE (§2.3):
    ///   WeaponPickup → same weapon: level up; different weapon: switch, keep level
    ///   ExtraLife / BombPickup → raise the event ApplicationController counts (§2.7)
    /// The collectable's own Collect() handles its pool Return — we never call back.
    /// </summary>
    public void Collect(Collectable collectable)
    {
        Debug.Log("[Player] Picked up collectable: " + collectable.GetType().Name
            + " (payload: " + collectable.PayloadDescription + ")");

        if (collectable is WeaponPickup pickup && pickup.WeaponSpecs != null)
        {
            if (currentWeapon != null && currentWeapon.Specs == pickup.WeaponSpecs)
            {
                IncreaseLevel(); // same weapon → level up
            }
            else
            {
                SetWeapon(pickup.WeaponSpecs); // different weapon → switch, global level kept
            }
        }
        else if (collectable is ExtraLife)
        {
            OnExtraLifeCollected?.Invoke();
        }
        else if (collectable is BombPickup)
        {
            OnBombCollected?.Invoke();
        }
    }

    /// <summary>Raised when an ExtraLife was collected — ApplicationController adds a life (capped).</summary>
    public event Action OnExtraLifeCollected;

    /// <summary>Raised when a BombPickup was collected — ApplicationController adds a bomb (capped).</summary>
    public event Action OnBombCollected;

    /// <summary>
    /// What it means for the PLAYER to touch something:
    ///   Enemy       → player takes the enemy's CONTACT DAMAGE (typed data read, §2.3).
    ///   Obstacle    → player takes the obstacle's contact damage.
    ///   Collectable → the COLLECTABLE handles its own side (it calls
    ///                  player.Collect(this) for the gain + pool Return).
    ///                  We do NOT react here — that would double-Return.
    ///   Bullet      → the bullet handles its own side (it damages us through
    ///                  our public TakeDamage and returns itself to the pool).
    /// </summary>
    protected override void OnCollision(SpaceObject other)
    {
        if (IsInvulnerable) return; // respawn grace window: contact passes through

        if (other is Enemy enemy)
        {
            TakeDamage(enemy.ContactDamage);
        }
        else if (other is Obstacle obstacle)
        {
            TakeDamage(obstacle.ContactDamage);
        }
        // Collectables + Bullets handle THEIR OWN side — they call our public
        // APIs (Collect / TakeDamage) when they touch us.
    }

    #endregion
}
