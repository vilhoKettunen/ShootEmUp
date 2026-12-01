Shoot ´em up -projekti
Jokainen aloittaa samasta Unity 6.5 (6000.5.6f1) URP 2D –projektipohjasta (kurssin Teams-tiimissä, ladattavissa alta löytyvästä linkistä), jossa on joitain valmiita skriptejä ja hieman toiminnallisuutta (joka tullaan kurssin aikana muuttamaan suurilta osin).

Shoot 'em up -projektin pohja
Skenaario

Start up -peliyrityksen toimitusjohtaja on nähnyt vakuuttavia reelsejä Claude Opus -kielimallin kyvyistä ja hän on irtisanonut yrityksen ensimmäistä shoot 'em up -peliä kehittäneen tiimin. Toimitusjohtajan wibe coding -yritykset eivät ole kuitenkaan johtaneet mihinkään järjellisiin tuloksiin, eikä hän ymmärrä riviäkään generoidusta koodista, joten hän suostuttelee nohevan insinööriopiskelijan viemään projektiin loppuun tarjoten lupauksia valoisasta tulevaisuudesta. Saatko sinä toteutettua sulavasti toimivan shoot 'em up -pelin 14 viikossa vai onko suorituksesti HYLÄTTY!? 

Tavoite

Tavoitteena on saada kurssin loppuun mennessä valmiiksi vertikaalisesti (tai horisontaalisesti, jos niin haluat) skrollaava 2D-räiskintäpeli. Pelissä ei varsinaisesti ole erillisiä tasoja (scenejä), vaan viholliset tulevat skriptatuissa aalloissa ja päättyy joko pelaajan kuolemaan tai jatkuu vaikeampana (esim. nopeampana) pelaajan päihitettyä loppuvihollisen, joka tulee 5-10 vihollisaallon jälkeen.

Oleellista peliprojektissa on sen ohjelmointi siten, että pelin lähdekoodi on helposti laajennettavaa, dynaamista, uudelleen käytettävää, selkeää sekä mahdollisimman vähän riippuvaista Unityn editorista (jos peli halutaan esim. kääntää toiselle alustalle tai pelimoottorille).

Peliprojekti

Pelimekaniikat noudattavat perinteisiä räiskintäpelien (esim. Raiden-sarja) kliseitä:

Alussa pelaajalla on kolme (3) elämää, lisäelämiä voi saada niin, että maksimi on viisi (5).
Erilaisia asetyyppejä on kolme (plus pommit) ja niissä jokaisessa on viisi tehokkuustasoa.
Em. kerätäään power-upeista, jotka tippuvat vihollisilta. Saman asetyypin kerääminen nostaa tehokkuustasoa ja eri tyypin kerääminen vaihtaa aseen, mutta säilyttää tehokkuustason.
Kuolema tulee osumasta viholliseen, sen ammukseen tai muuhun esteeseen. Kuolema tiputtaa aseen aloitustyyppiin ja tehoon.
Perusviholllisia on vähintään viittä (5) eri tyyppiä ja ne poikkeavat selkeästi liikkumiskuviollaan, nopeudellaan, ampumasuunnallaan ja kestollaan.
Pelissä on yksi pomovihollinen, joka poikkeaa toiminnaltaan sen verran ratkaisevasti, että on perusteltua kirjoittaaa Enemy-luokkaa laajentava BossEnemy-luokka.
Pelissä on in-game UI, joka näyttää pelaajan elämät, käytössä olevan aseen ja sen tason, pommit ja pisteet. Lisäksi pelissä on alkuvalikko, Game Over -näkymä ja Pause -näkymä.
Pelissä on äänet, musiikki ja visuaaliset efektit (ampuminen, alusten tuhoutuminen, power-uppien kerääminen). Näiden auraaliseen/visuaaliseen puoleen ei tarvitse panostaa, ne ovat oleellisia pelitilanteen hahmottamisen ja toteutustavan loogisuuden osalta.
Kurssin eri osioissa projektiin lisätään toiminnallisuutta osioissa annettujen tehtävien mukaisesti. Tehtävät, joissa lisätään peliin toiminnallisuutta on otsikoitu materiaaleissa seuraavalla otsikkotyylillä:

🕹️ pelitehtävät


Arviointi

Koko projektia koskeva ja arviointiin vaikuttava ohjeistus: 

Projektissa on valmiina joitain luokkia kuten: ApplicationController, PlayerController, InputController, UIController, AudioController (ja näihin liittyviä luokkia). Nämä luokat pysyvät projektissa alusta loppuun samannimisinä ja mitään tarpeettomia luokkia ei lisätä hoitamaan niihin kuuluvia toiminnallisuuksia ja/tai niiden toiminnallisuus ei "valu" mihinkään muihin luokkiin. 
Pelin interaktiivisilla objekteilla on vain yksi skripti (lukuun ottamatta Unityn valmiita komponentteja).
Pelissä ei käytetä laisinkaan tageja, vaan asiat erotetaan toisistaan tyypeillä.
Vain ne luokat periytyvät MonoBehaviour-luokasta, joiden ehdottamasti tarvitsee.
Pelin voi käynnistää täysin virheettömästi mistä tahansa Unity scene-tiedostosta. Scene voi sisältää esim. skriptattuja tausta-animaatioita tms., mutta millään toiminnallisella osalla ei ole riippuvuksia näistä skripteistä.
Komponenttiviittauksia ei haeta toistuvasti pelin aikana, jos viittaus voidaan alustaa kerran.
Luokkien tulee noudattaa selkeää vastuujakoa - Esim. PlayerController-luokka ei käsittele ääniä, inputtia ja pelin tilaa.
Inspectorin käyttö minimoidaan (suuri osa objekteista instantioidaan prefabeista tarvittaessa) ja [SerializeField]-attribuuttia sekä public-tason muuttujia käytetään vain, jos niitä ehdottamasti tarvitaan.


Pelistä palautetaan (ja arvioidaan) kurssin puolivälissä toimiva build, jossa täytyy olla toteutettuna siihen mennessä tehtävän annoissa kuvatut toiminnot ja lopussa pelin (merkitykselliset) lähdekoooditiedostot koostetaan yhteen .pdf-tiedostoon, joka palautetaan Learniin. Pelin lähdekoodi esitetään opintojakson lopussa code review -esityksessä ja muut opiskelijat antavat siitä vertaisarvioinnin.


Projektiin liittyviä asioita
Kaikkea peliprojektiin liittyvää ei ehditä käsitellä omilla opetuskerroillaan tai ne tulevat tarpeelliseksi vasta, kun tietyt muut asiat on saatu toteutettua, joten tämän otsikon alle on kerätty erinäisiä projektiin liittyviä skriptejä ja assetteja, joita tulet tarvitsemaan. Toki voit tehdä kaikesta omat toteutukset ja näiden käyttö ei ole mitenkään vaadittua, mutta annan valmiita palikoita nopeuttamaan pelin kehitystyötä.

CameraHelper -luokka (osio 5)
Tämä on staattinen luokka, johon on koostettu erinäisiä kameraan liittyviä metodeja, joita pelissä tullaan tarvitsemaan ja joita käytetään esim. Osio 5 -esimerkeissä.

using UnityEngine;

public static class CameraHelper
{
    public static bool SpriteBoundsInCameraView(SpriteRenderer spriteRenderer, Camera camera)
    {
        Bounds bounds = spriteRenderer.bounds;

        //This could be done with WorldToViewportPoint, but it's pointless since we have ortographic camera and we can just use size
        float cameraHeight = camera.orthographicSize;
        float cameraWidth = cameraHeight * camera.aspect;

        Vector3 cameraPosition = camera.transform.position;

        if (bounds.max.x >= cameraPosition.x - cameraWidth &&
            bounds.min.x <= cameraPosition.x + cameraWidth &&
            bounds.max.y >= cameraPosition.y - cameraHeight &&
            bounds.min.y <= cameraPosition.y + cameraHeight)
            return true;
        else
            return false;
    }

    public static Vector2 GetSpawnPositionAbove(SpriteRenderer spriteRenderer, Camera camera, int index, int count)
    {
        float cameraHeight = camera.orthographicSize;
        float cameraWidth = cameraHeight * camera.aspect;

        Vector3 cameraPosition = camera.transform.position;

        float left = cameraPosition.x - cameraWidth;
        float right = cameraPosition.x + cameraWidth;

        //We can use linear interpolation from viewport's left edge to right edge in order to distribute objects evenly. 
        //Index + 0.5 offsets objects, so that they don't end up right to the edge of the left or right edge of the viewport.
        float x = Mathf.Lerp(left, right, (index + 0.5f) / count);

        //Sprite's bottom edge right above the viewport.
        float y = cameraPosition.y + cameraHeight + spriteRenderer.bounds.extents.y;

        return new Vector2(x, y);
    }
    public static Vector3 ClampSpriteToCameraView(SpriteRenderer spriteRenderer, Camera camera, Vector3 position)
    {
        Bounds bounds = spriteRenderer.bounds;

        float halfWidth = bounds.extents.x;
        float halfHeight = bounds.extents.y;

        float cameraHeight = camera.orthographicSize;
        float cameraWidth = cameraHeight * camera.aspect;

        Vector3 cameraPosition = camera.transform.position;

        float minX = cameraPosition.x - cameraWidth + halfWidth;
        float maxX = cameraPosition.x + cameraWidth - halfWidth;

        float minY = cameraPosition.y - cameraHeight + halfHeight;
        float maxY = cameraPosition.y + cameraHeight - halfHeight;

        position.x = Mathf.Clamp(position.x, minX, maxX);
        position.y = Mathf.Clamp(position.y, minY, maxY);

        return position;
    }
}
Timer ja/tai Interval (osio 6)
Peleissä tarvitaan usein "odotettavia" asioita. Heti jo siinä, kun halutaan lähteä testaamaan vihollisten ampumista/törmäyksiä olisi hyvä saada hetki orientoitua kontrolleihin. Myöhemmin pelissä odotetaan mm. seuraavaa vihollisaaltoa, vihollisten ampumisen/liikkeen aloittamista, mahdollisia cooldowneja jne.. Osalle Unityn coroutinet ovat tuttuja, eikä niissäkään varsinaisesti mitään vikaa ole, mutta ne tekevät helposti koodista sotkuista ja aiheuttavat mahdollisia bugeja (aloitetaan uudestaan jo käynnissä oleva coroutine, coroutine unohdetaan lopettaa jne.). Myöhemmissä versioissa Unity on kuitenkin esitellyt Awaitable-luokan, joka hyödyntää .NET:in async/await patternia (myöhemmillä opintojaksoilla lisää tästä ja multithreadingista) ja on huomattavasti "siistimpi" tapa toteuttaa erilaisia ajastuksia. Alla yksinkertainen ja käyttökelpoinen esimerkki sen syntaksista, jossa pelin alussa odotetaan kolme sekuntia ennen testivihollisten spawnaamista:

    public void StartNewGame()
    {
        Awaitable awaitable = NewGameSequence();
        //awaitable.Cancel(); <-- jos awaitable tarvitsee lopettaa, se voidaan tehdä Cancel-metodilla (tai tokenilla, mutta tämä on helpompi tapa)
    }
    private async Awaitable NewGameSequence()
    {
        for (int i = 3; i > 0; i--)
        {
            Debug.Log(i + "...");
            await Awaitable.WaitForSecondsAsync(1f);
        }
        //This is for testing purposes only! Later on we'll spawn waves of enemies with more sophisticated way
        SpawnTestEnemies(6);
    }
Muistettavaa tässä syntaksissa on async ja await -avainsanojen käyttö. Metodin, jossa odotetaan on oltava merkattu olevan async. Ja metodissa on myös pakko "odottaa" jotain threadilla tapahtuvaa (johon taas tulee await-avainsana). Tähän Unityn omassa Awaitable-toteutuksessa on valmiita metodeja, kuten WaitForSecondsAsync(), joka odottaa n-sekuntia ennen kuin suoritus async-metodin sisällä etenee (ja kuten yllä, tätä voi esim. loopata ihan normaalisti ja kutsua async-metodissa useita kertoja useissa kohdissa).

SimpleSpriteAnimator (osio 9)
Tämän tyyppisessä 2D-pelissä voi olla paljon animaatioita, jotka yksinkertaisesti a) pyörivättävät jatkuvasti samaa looppia b) pyöritetään kerran ja voidaan poistaa. Em. käyttötarkoituksiin on melko yliampuvaa käyttää Unityn Animator + AnimatorController + Animation Clip -kuviota, joten tarjotaan tässä valmiiksi pieni skripti, jolla sprite-animaatio onnistuu melko pienellä vaivalla. Samalla skriptillä voi animoida myös UI Imaget.

SimpleSpriteAnimator

/**
 *  Since AnimatorController/Animation workflow is tedious and error prone, it's
 *  easier to handle simple sprite animations with a simple animation class.
 */

using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

[Serializable]
[RequireComponent(typeof(SpriteRenderer))]
public class SimpleSpriteAnimator : MonoBehaviour
{
    [Tooltip("List of sprites (animation keyframes) to use in the animation")]
    public List<Sprite> Sprites = new List<Sprite>();
    [Tooltip("Delay per frame")]
    public float AnimationFrameDelay = .1f;
    [Tooltip("Start from frame")]
    public int StartFromFrame = 0;
    [Tooltip("Set delay before animation starts")]
    public float SetStartDelay = 0f;
    [Tooltip("Random delay before animation starts (plus set delay)")]
    public float RandomStartDelay = 0f;
    [Tooltip("Set delay after every loop")]
    public float SetLoopDelay = 0f;
    [Tooltip("Random delay after every loop (plus set delay)")]
    public float RandomLoopDelay = 0f;
    [Tooltip("Don't start playing animation automatically")]
    public bool DontAutoPlay = true;
    [Tooltip("Play frames in random order")]    
    public bool PlayRandomFrames = false;
    [Tooltip("Play animation reversed")]
    public bool Reversed = false;
    [Tooltip("Disable GameObject after the last loop")]
    public bool DisableAfterLoops = false;
    [Tooltip("Destroy GameObject after the last loop")]
    public bool DestroyAfterLoops = false;
    [Tooltip("Stop animation to last frame after the last loop")]
    public bool StopToLastFrame = false;
    [Tooltip("Start the animation only after this sprite is visible to camera")]
    public bool StartWhenInCamViewport = false;
    [Tooltip("Destroy the animation object when it's no more visible to camera")]
    public bool DestroyWhenLeavesCamViewport = false;    
    [Tooltip("Dont' just animation on disable")]
    public bool IgnoreDisable = false;

    [Tooltip("Amount of loops to play. Zero = infinite")]
    public int Loops = 0;

    public bool IsAnimating { get; private set; } = false;
    public SpriteRenderer spriteRenderer => GetComponent<SpriteRenderer>();

    public Sprite CurrentSprite;

    private int totalFrames = 0;
    private int currentFrame = 0;
    
    private Image image;
    private int loopsPlayed;    
    private Dictionary<string, Sprite> currentRenderSpriteSheet;        //Current sprite sheet to render animation with

    //Values that need to be reset to initial values on Reset
    
    private bool initPlayRandomFrames;
    private bool initReversed;
    private bool initDisableAfterLoops;
    private bool initDestroyAfterLoops;
    private bool initStopToLastFrame;
    private bool initStartWhenInCamViewport;
    private bool initDontAutoPlay;    
    private int initLoops;
    
    private Action completedCallBack;
    private Action destroyCallback;

    private bool hasStarted = false;

    private void Start()
    {
        //set init values for reset
        
        initPlayRandomFrames = PlayRandomFrames;
        initReversed = Reversed;
        initDisableAfterLoops = DisableAfterLoops;
        initDestroyAfterLoops = DestroyAfterLoops;
        initStopToLastFrame = StopToLastFrame;
        initStartWhenInCamViewport = StartWhenInCamViewport;
        initDontAutoPlay = DontAutoPlay;        
        initLoops = Loops;

        //if GameObject has UI Image component, update image sprite:
        image = GetComponent<Image>();
        
        totalFrames = Sprites.Count;

        if (Reversed)        
            Sprites.Reverse(); //<-- reverse list, reverse animation            
        
        hasStarted = true;
    }

    public void ToggleReverse()
    {
        Reversed = !Reversed;
        Sprites.Reverse(); //<-- reverse list, reverse animation        
    }

    private void Initialize()
    {
        //Start coroutine in OnEnable, so that coroutine resets for PlatformerObjects that are disabled (e.g. Coin)
        if (!StartWhenInCamViewport && !DontAutoPlay)        
            Play(true);
        
        loopsPlayed = 0;
        currentFrame = StartFromFrame;
    }

    private void LateUpdate()
    {

        if (StartWhenInCamViewport && !IsAnimating && CameraHelper.SpriteBoundsInCameraView(GetComponent<SpriteRenderer>(), Camera.main))
            Play(true);

        if (DestroyWhenLeavesCamViewport && !CameraHelper.SpriteBoundsInCameraView(GetComponent<SpriteRenderer>(), Camera.main))
            destroyCallback?.Invoke();
        

        //Render sprite from current sprite sheet:
        if (currentRenderSpriteSheet != null)
        {            
            if (image == null)
                spriteRenderer.sprite = currentRenderSpriteSheet[spriteRenderer.sprite.name];
            else
                image.sprite = currentRenderSpriteSheet[spriteRenderer.sprite.name];   
        }
    }

    /**
    * Set new amount of loops to play. You can use this on runtime to stop continuous animation at some point.
    * @param _loops New amount of loops to play.
    * @param _resetToStartFrame Reset animation to StartFromFrame.
    */
    public void SetLoops(int _loops, bool _resetToStartFrame)
    {
        if (_resetToStartFrame)
        {
            currentFrame = 0;
            SetCurrentSprite();
        }
        loopsPlayed = 0;
        Loops = _loops;

        Play(true);
    }

    /**
    * Start or stop playing animation.
    * @param _play Play or stop the animation.
    */
    public void Play(bool _play, int _startFromFrame = 0, bool _resetLoops = false)
    {
        IsAnimating = _play;
        currentFrame = _startFromFrame;
        
        if (_resetLoops)
            loopsPlayed = 0;

        if (IsAnimating && gameObject.activeInHierarchy)
        {
            StopAllCoroutines();
            StartCoroutine(Animation());
        }
        else
            StopAllCoroutines();
    }

    /**
    * Start or stop playing animation and set if started, set completedCallBack.
    * @param _play Play or stop the animation.
    * @param _completedCallback Action to call after animation is finished.
    */
    public void Play(bool _play, Action _completedCallback, Action _destroyCallback, int _startFromFrame = 0, bool _resetLoops = false)
    {
        //If externally started (true) with Play, set completedCallBack value:
        if (_play)
        {
            completedCallBack = _completedCallback;
            destroyCallback = _destroyCallback;
        }
        else
        {
            completedCallBack = null;
            destroyCallback = null;
        }

        Play(_play, _startFromFrame, _resetLoops);
    }

    /**
    * Switch sprite sheet in runtime. Continue rendering the animation with changed sprite sheet.
    */
    public void SwitchRuntimeSpriteSheet(Dictionary<string, Sprite> _newSpriteSheet)
    {
        currentRenderSpriteSheet = _newSpriteSheet;
    }

    IEnumerator Animation()
    {
        //Set delay in start
        yield return new WaitForSeconds(SetStartDelay);
        //Random delay in start
        yield return new WaitForSeconds(UnityEngine.Random.Range(0, RandomStartDelay));

        while (Loops == 0 || loopsPlayed < Loops)
        {
            totalFrames = Sprites.Count;

            if (PlayRandomFrames)
            {
                currentFrame = UnityEngine.Random.Range(0, totalFrames);
            }
            else
            {
                if (currentFrame < totalFrames - 1)
                {
                    currentFrame++;
                }
                else
                {
                    loopsPlayed++;
                    
                    if (loopsPlayed < Loops || (!StopToLastFrame && !DestroyAfterLoops && !DisableAfterLoops))
                        currentFrame = 0;
                }
            }

            SetCurrentSprite();

            if (currentFrame == 0)
            {
                //Set delay after every loop
                yield return new WaitForSeconds(UnityEngine.Random.Range(0, SetLoopDelay));
                //Random delay after every loop
                yield return new WaitForSeconds(UnityEngine.Random.Range(0, RandomLoopDelay));
            }

            if (loopsPlayed == Loops && (StopToLastFrame || DestroyAfterLoops || DisableAfterLoops))
                yield return null;
            else
                yield return new WaitForSeconds(AnimationFrameDelay);
        }

        //Call completed callback Action, if set in Play        
        completedCallBack?.Invoke();

        if (DisableAfterLoops)
            gameObject.SetActive(false);
        else if (DestroyAfterLoops)
            destroyCallback?.Invoke();
    }

    public void JumpToFrame(int _frameIndex)
    {
        currentFrame = _frameIndex;
        SetCurrentSprite();
    }

    public int GetCurrentFrameIndex()
    {
        return currentFrame;
    }

    private void SetCurrentSprite()
    {
        //Update and notify current sprite
        try
        {
            CurrentSprite = Sprites[currentFrame];
        }
        catch (Exception e)
        {
            Debug.LogError("Excetion: " + e.Message + " | Gameobject " + gameObject.name);
        }

        if (image == null)
        {
            if (spriteRenderer != null)            
                spriteRenderer.sprite = CurrentSprite;            
            else            
                Debug.LogError(gameObject.name + " is missing SpriteRenderer!");                
        }
        else
            image.sprite = CurrentSprite;
    }

    public void ResetState(int setFrame = -1)
    {
        //No need to reset, if object is Destroyed after n loops
        //also don't try to reset objects that have never been enabled:
        if (DestroyAfterLoops || !hasStarted)
            return;

        Play(false);

        PlayRandomFrames = initPlayRandomFrames;
        
        //If reversed in runtime, restore state
        if (Reversed != initReversed)
            ToggleReverse();

        //TODO: obsolete, but check that nothing relies on this bug:
        //Reversed = initReversed;
        DisableAfterLoops = initDisableAfterLoops;
        DestroyAfterLoops = initDestroyAfterLoops;
        StopToLastFrame = initStopToLastFrame;
        StartWhenInCamViewport = initStartWhenInCamViewport;
        DontAutoPlay = initDontAutoPlay;
        Loops = initLoops;

        if (setFrame >= 0)
            JumpToFrame(setFrame);

        Initialize();
    }
}
