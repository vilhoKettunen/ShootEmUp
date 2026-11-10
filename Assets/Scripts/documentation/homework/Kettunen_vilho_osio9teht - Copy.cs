// Osio 9: kotitehtävät 1 ja 2 + peliprojektin osio 9 -koodi (yhdessä .cs-tiedostossa)
// Vilho Kettunen
//
// Tehtävä 1: delegaatti, joka ottaa ElapsedTime-metodin parametrit.
// Printer.PrintStuff() saa delegaatin parametrina ja kutsuu sitä tulostuksen
// lopussa kertomaan, kuinka kauan printtaukseen meni.
//
// Tehtävä 2: delegaatti, jonka parametri on InventoryItem ja paluuarvo bool.
// PrintInventory() saa toisena parametrina filtteridelegaatin (default null),
// jonka avulla vain oikean tyyppiset tavarat tulostetaan.
//
// Molemmissa ohjelmissa on oma Main() — koska yhdessä tiedostossa voi olla
// vain yksi Main(), ne on yhdistetty alle (Tehtävä 1 ensin, sitten Tehtävä 2).
//
// Tiedoston LOPUSSA on peliprojektin (Unity) osio 9 -koodi erillisenä osiona:
// SimpleSpriteAnimator, Effect ja ObjectPoolin laajennus väri-ID-haussa.
//
// KOKO tiedosto on #if-guardin sisällä (tunnus OSIO9_SUBMISSION, ei määritelty
// missään), joten se EI käännny Unity-projektissa eikä vaikuta peliin ollenkaan.
// Unity-osio (alla) on omassa guardissaan (OSIO9_UNITY_LISTING), joten opettaja
// saa console-ohjelman (Tehtävät 1 ja 2) käännettyä esim:
//   csc -define:OSIO9_SUBMISSION Kettunen_vilho_osio9teht.cs

#if OSIO9_SUBMISSION // <-- koko kotitehtävä-tiedosto pois Unityn käännöksestä

using System;
using System.Collections.Generic;

// ======== TEHTÄVÄ 1 ========
// Delegaatti, jonka signature (parametrit + paluuarvo) vastaa ElapsedTime-metodia:
// kaksi DateTime-parametria, ei paluuarvoa -> void.
delegate void ElapsedTimeHandler(DateTime startTime, DateTime endTime);

// ======== TEHTÄVÄ 2 ========
// Delegaatti, jonka signature vastaa PrintWeapons- ja PrintPotions-metodeja:
// yksi InventoryItem-parametri, bool-paluuarvo (filtteri).
delegate bool InventoryFilter(InventoryItem _item);

class Program
{
    static void Main()
    {
        // -------- Tehtävä 1 --------
        Printer printer = new Printer();
        // Delegaatti annetaan parametrina: PrintStuff kutsuu ElapsedTimea
        // tulostuksen lopussa.
        printer.PrintStuff(ElapsedTime);

        // -------- Tehtävä 2 --------
        List<InventoryItem> playersInventory = new List<InventoryItem>
        {
            new InventoryItem("Rags"),
            new InventoryItem("Mug"),
            new Weapon("Short Sword", 10f),
            new Weapon("Long Sword", 15f),
            new Potion("Oil", true),
            new Potion("Poison", true),
            new Potion("Health", false)
        };

        Console.WriteLine("-- All Items --");
        PrintInventory(playersInventory);                    // filteri = null -> kaikki
        Console.WriteLine("\n-- Weapons --");
        PrintInventory(playersInventory, PrintWeapons);      // vain aseet
        Console.WriteLine("\n-- Potions --");
        PrintInventory(playersInventory, PrintPotions);      // vain potionit
    }

    // Tehtävä 1: delegaatin kohde (target) — kertoo kuluneen ajan.
    static void ElapsedTime(DateTime startTime, DateTime endTime)
    {
        TimeSpan time = endTime - startTime;
        Console.WriteLine("Elapsed time: " + time.TotalMilliseconds + "ms");
    }

    // Tehtävä 2: filterit — delegaattien kohteet.
    static bool PrintWeapons(InventoryItem _item)
    {
        return _item is Weapon;
    }

    static bool PrintPotions(InventoryItem _item)
    {
        return _item is Potion;
    }

    // Tehtävä 2: toisena parametrina delegaattityyppinen filtteri,
    // default = null -> tulostetaan kaikki.
    static void PrintInventory(List<InventoryItem> _inventory, InventoryFilter _filter = null)
    {
        foreach (var item in _inventory)
        {
            // Kutsutaan filtteriä vain jos se ei ole null (delegaatti "ajetaan"
            // kutsumalla sitä aivan kuin normaali metodi).
            if (_filter == null || _filter(item))
                Console.WriteLine(item.Name);
        }
    }
}

// ======== TEHTÄVÄ 1:n Printer ========
class Printer
{
    // PrintStuff saa delegaattityyppisen parametrin (default null, jotta
    // kutsu ilman delegaattia toimii kuten ennenkin).
    public void PrintStuff(ElapsedTimeHandler _callback = null)
    {
        DateTime startTime = DateTime.Now;

        for (int i = 0; i < 100000; i++)
        {
            Console.Write(i);
        }

        DateTime endTime = DateTime.Now;

        // Kun printtaus on valmis, delegaatti kertoo kuinka kauan meni.
        _callback?.Invoke(startTime, endTime);
    }
}

// ======== TEHTÄVÄ 2:n inventaarion luokat ========
class InventoryItem
{
    public string Name;
    public InventoryItem(string _name) { Name = _name; }
}

class Weapon : InventoryItem
{
    public float Damage;
    public Weapon(string _name, float _dmg) : base(_name) { Damage = _dmg; }
}

class Potion : InventoryItem
{
    public bool UseForDipping;
    public Potion(string _name, bool _dippable) : base(_name) { UseForDipping = _dippable; }

    //Just to explain UseForDipping's potential use :)
    public void Dip(Weapon _weapon)
    {
        if (UseForDipping)
            Console.WriteLine(_weapon.Name + " is now covered with " + Name);
        else
            Console.WriteLine("You can't dip " + _weapon.Name + " in " + Name);
    }
}

// ============================================================================
// PELIPROJEKTIN (UNITY) OSIO 9 -KOODI
// ============================================================================
//
// Tämä osio ON ERILLÄN console-ohjelmista (Tehtävät 1 ja 2) ja kuvaa osion 9
// luentotyön peliprojektissa:
//
//   1. SimpleSpriteAnimator (UUSI luokka) — korvaa Unityn Animator /
//      AnimatorController / Animation Clip -kuviot yksinkertaisissa
//      sprite-animaatioissa. Animaation JÄLKEINEN toiminta on delegaatti
//      (Action), koska:
//        * Sama skripti voi suorittaa erilaisia toimintoja animaation jälkeen.
//        * Skriptin ei tarvitse tuntea sitä käyttävän luokan toimintaa.
//        * Vältytään turhilta riippuvuuksilta luokkien välillä.
//        * Koodia ei tarvitse muuttaa, vaikka animaation jälkeinen toiminta vaihtuu.
//
//   2. Effect (UUSI luokka) — periytyy SpaceObjectista, efektit ovat omaa tyyppiään.
//
//   3. ObjectPool (MUUTETTU) — laajennus: haku väri-ID:llä (colorPrefabs-dictionary
//      + RegisterColor + GetSpaceObjectOfColor).
//
// Koodi on kopioitu peliprojektin oikeista tiedostoista:
//   Scripts/Helper/SimpleSpriteAnimator.cs
//   Scripts/GameObjects/Effect.cs
//   Scripts/Logic/ObjectPool.cs
//
// Oma #if-guard (OSIO9_UNITY_LISTING): tätä osiota ei käännetä — Unity-projektissa
// samat luokat ovat jo omilla tiedostoillaan (duplicate class would break
// compilation). Opettaja voi silti lukea koodin tästä tiedostosta.
#if OSIO9_UNITY_LISTING

using UnityEngine;
using System.Collections;

// ---------------------------------------------------------------------------
// 1. SimpleSpriteAnimator — UUSI luokka (Scripts/Helper/SimpleSpriteAnimator.cs)
// ---------------------------------------------------------------------------
/// <summary>
/// Minimal frame-by-frame sprite animator — replaces Unity's Animator /
/// AnimatorController / Animation Clip machinery for simple sprite sequences.
/// The AFTER-ANIMATION action is a DELEGATE (Action), so the animator never
/// needs to know the class using it and the code does not change when the
/// post-animation behavior changes.
/// </summary>
public class SimpleSpriteAnimator : MonoBehaviour
{
    [Tooltip("The sprites to play, in order.")]
    public Sprite[] Frames;

    [Tooltip("Playback speed in frames per second.")]
    public float FramesPerSecond = 12f;

    [Tooltip("Renderer to animate. Auto-found in children when left empty.")]
    public SpriteRenderer Target;

    // The one running playback coroutine (null when idle).
    private Coroutine routine = null;

    private void Awake()
    {
        if (Target == null)
            Target = GetComponentInChildren<SpriteRenderer>();
    }

    /// <summary>
    /// Start playback.
    /// loop             -> replay from the first frame after each full cycle.
    /// onAnimateComplete-> called after EVERY completed cycle (may be null).
    /// _destroyCallback -> called ONCE after the first completed cycle, then
    ///                     playback STOPS. One-shot effects return themselves
    ///                     to the pool through this delegate. The animator never
    ///                     assumes WHAT happens — it just invokes the delegate
    ///                     (that's the whole point of using one).
    /// </summary>
    public void Play(bool loop, Action onAnimateComplete = null, Action _destroyCallback = null)
    {
        if (routine != null) StopCoroutine(routine);
        routine = StartCoroutine(Animate(loop, onAnimateComplete, _destroyCallback));
    }

    /// <summary>Stop playback without invoking any callback.</summary>
    public void Stop()
    {
        if (routine != null)
        {
            StopCoroutine(routine);
            routine = null;
        }
    }

    private IEnumerator Animate(bool loop, Action onAnimateComplete, Action _destroyCallback)
    {
        if (Frames == null || Frames.Length == 0 || Target == null)
        {
            Debug.LogError("[SimpleSpriteAnimator] No frames or no SpriteRenderer — nothing to animate on '" + name + "'.");
            yield break;
        }

        float frameTime = 1f / Mathf.Max(FramesPerSecond, 1f);

        bool finished = false;
        while (!finished)
        {
            foreach (Sprite frame in Frames)
            {
                Target.sprite = frame;
                yield return new WaitForSeconds(frameTime);
            }

            // One full cycle done: report through the delegates.
            onAnimateComplete?.Invoke();

            if (_destroyCallback != null)
            {
                // One-shot mode: hand control back to the caller once, then stop.
                _destroyCallback();
                finished = true;
            }
            else if (!loop)
            {
                finished = true;
            }
        }

        routine = null;
    }
}

// ---------------------------------------------------------------------------
// 2. Effect — UUSI luokka (Scripts/GameObjects/Effect.cs)
// ---------------------------------------------------------------------------
/// <summary>
/// A pooled visual effect (explosion, spark, ...). Derives from SpaceObject so
/// effects are their own type AND flow through the ObjectPool lifecycle.
/// The post-animation behavior is NOT decided here — the CALLER passes it as a
/// delegate into SpriteAnimator.Play(), keeping effect/pool/animator decoupled.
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

// ---------------------------------------------------------------------------
// 3. ObjectPool — MUUTETTU: väri-ID-haku (Scripts/Logic/ObjectPool.cs)
//    Alla vain MUUTETUT / LISÄTYT kohdat, ei koko luokkaa.
// ---------------------------------------------------------------------------
//
// LISÄYKSET ObjectPool-luokkaan:
//
//   // Väriviittaukset tulevat omaan uuteen Dictionaryyn Color32-avaimella:
//   private readonly Dictionary<Color32, SpaceObject> colorPrefabs = new();
//
// MUUTOS Register-metodiin: signature saa valinnaisen colorID:n ja väriviittaus
// rekisteröidään samalla kun prefabit rekisteröidään:
//
//   public void Register(GameObject prefab, int initialSize = 10, Color32 colorID = default)
//   {
//       ... ennallaan oleva prefabien poolaus ...
//       pools.Add(prefab, queue);           // <-- tämä meillä jo oli...
//
//       ... ja lisätään väriviittaus omaan Dictionaryyn samalla kun rekisteröidään:
//       if (colorID.a != 0)                 // alpha 0 = "ei väriä rekisteröidään"
//           RegisterColor(colorID, prefab.GetComponent<SpaceObject>());
//   }
//
// UUDET metodit ObjectPool-luokassa:

    public void RegisterColor(Color32 color, SpaceObject prefab)
    {
        color.a = 255;
        colorPrefabs.Add(color, prefab);
    }

    public T GetSpaceObjectOfColor<T>(Color32 color) where T : SpaceObject
    {
        color.a = 255;

        if (colorPrefabs.TryGetValue(color, out SpaceObject prefab))
            return Get(prefab as T);
        else
            return null;
    }

// ---------------------------------------------------------------------------
// 4. Käyttöesimerkki: kertaluontoinen räjähdysefekti poolista
// ---------------------------------------------------------------------------
// Kun efektistä, jolla on SimpleSpriteAnimator-komponentti, on tehty prefab,
// se voidaan hakea poolista, toistaa ja palauttaa sinne animaation pyörähdettyä:
//
//     Effect explosion = ObjectPool.GetSpaceObjectOfColor<Effect>(Color.orangeRed);
//     explosion.transform.position = position;
//     explosion.SpriteAnimator.Play(true, null, () => ObjectPool.Return(explosion));
//
// _destroyCallback-parametrina on ANONYymi funktio: delegaatin tyyppi on Action,
// joka ei ota yhtään parametria -> tyhjät sulkeet (). Sitten lambda => ja yksi
// rivi: kutsu ObjectPool.Return-metodiin. Kun pooli deaktivoi efektin GameObjectin,
// animaatiokoroutine pysähtyy samalla ja objekti on vapaana poolissa.
//
// Peliprojektissa rekisteröinti tapahtuu datasta käsin: PoolEntry-riviin
// (SOPoolSpaceObjects-asset) on lisätty valinnainen Color32 colorID (MUUTOS),
// ja ApplicationController.InitObjectPool() välittää sen Register-kutsuun:
//
//     ObjectPool.Register(entry.prefab, entry.initialSize, entry.colorID);

#endif // OSIO9_UNITY_LISTING (Unity-osio)

#endif // OSIO9_SUBMISSION (koko tiedosto)
