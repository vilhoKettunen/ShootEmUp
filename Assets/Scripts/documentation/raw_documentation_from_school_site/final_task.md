Final Task: Code Review
Pelin lähdekoodi esitellään opintojakson lopussa lyhyessä (5 min.) Code Review -esityksessä, jonka yhteydessä muut opiskelijat antavat projektista vertaisarvioinnin. Ja lisäksi koko peliprojektin lähdekoodi palautetetaan. Esitys on pakollinen "tentti" ja vedetään ne aakkosjärjestyksessä (poikkeuksena sovitut aikataulumuutokset).

Esityksen tavoitteena on osoittaa, kuinka olet soveltanut opintojaksolla käsiteltyjä ohjelmointitekniikoita, olio-ohjelmoinnin periaatteita ja ohjelmistoarkkitehtuurin suunnittelumalleja omassa peliprojektissasi.

Arvioinnissa ei keskitytä pelin graafiseen ulkoasuun tai viihdyttävyyteen, vaan erityisesti lähdekoodin laatuun, ohjelmistoarkkitehtuuriin, itsenäisesti toteutettuihin ohjelmointiratkaisuihin ja niiden ymmärtämiseen.

1. Esityksen valmistelu
Esityksen enimmäiskesto on 5 minuuttia. Tarkoituksena ei ole esitellä projektin koko lähdekoodia, vaan valita muutamia konkreettisia esimerkkejä, jotka osoittavat parhaiten omaa osaamistasi.

Valitse etukäteen esiteltävät skriptit, metodit ja ohjelmointiratkaisut.
Avaa tarvittavat skriptit valmiiksi koodieditorissa.
Varmista, että peli on käynnistettävissä ja esiteltävissä ilman ylimääräistä odottelua.
Valmistaudu perustelemaan tekemäsi ohjelmointiratkaisut.
Erottele opintojakson yhteinen projektipohja ja itse toteuttamasi toiminnallisuus.


Erillistä PowerPoint-esitystä ei välttämättä tarvita. Esitys voidaan toteuttaa suoraan Unityssä ja koodieditorissa. Jos teet PowerPointin, pidä huoli siitä, että lähdekoodi on TARPEEKSI ISOLLA FONTILLA.

2. Esityksen rakenne
Kesto	Aihe	Sisältö
30 s	Pelin esittely	Näytä lyhyesti valmis peli ja sen keskeiset ominaisuudet.
1 min	Ohjelmistoarkkitehtuuri	Esittele projektin keskeisiä luokkia, niiden vastuualueita ja järjestelmien välistä kommunikointia.
1 min	Olio-ohjelmointi ja koodin laatu	Näytä lähdekoodista konkreettisia esimerkkejä olio-ohjelmoinnin periaatteiden soveltamisesta, uudelleenkäytettävyydestä tai laajennettavuudesta.
2 min	Itsenäisesti toteutettu toiminnallisuus	Esittele 1–2 itsenäisesti toteuttamaasi ohjelmointiratkaisua. Selitä niiden toimintaperiaate ja perustele tekemäsi ratkaisut.
30 s	Kriittinen itsearviointi	Kerro, mikä lähdekoodissasi onnistui erityisen hyvin ja mitä tekisit seuraavassa projektissa paremmin.
5 min	Esityksen kokonaiskesto
Esityksen aikajako on suuntaa antava. Painota esityksessä erityisesti itsenäisesti toteuttamiasi ohjelmointiratkaisuja.


3. Esiteltävät ohjelmointiratkaisut
Voit valita esiteltävät koodiesimerkit esimerkiksi seuraavista opintojaksolla käsitellyistä aiheista:

Aihe	Esimerkki esiteltävästä ohjelmointiratkaisusta
Abstraktio ja kapselointi	Luokkien sisäisen tilan hallinta, näkyvyysmääreet, propertyt ja selkeästi määritellyt vastuualueet.
Periytyminen ja polymorfismi	Uuden pelimaailman olion toteuttaminen olemassa olevan kantaluokan pohjalta tai yhteisen rajapinnan hyödyntäminen.
SOLID-periaatteet	Vastuualueiden eriyttäminen, järjestelmien laajennettavuus tai luokkien välisten riippuvuuksien vähentäminen.
Geneerinen ohjelmointi	Geneeriset ja uudelleenkäytettävät luokat tai metodit.
Datalähtöinen ohjelmointi	ScriptableObjectien tai muun datan hyödyntäminen pelin toiminnallisuuden määrittelyssä.
Tapahtumapohjainen ohjelmointi	Delegaatit, eventit ja järjestelmien välinen kommunikointi.
Reaktiivinen ohjelmointi	UniRx, ReactiveProperty, observable-virrat ja niiden operaattorit.
Asynkroninen ohjelmointi	Awaitable, ajastukset, toistuvat toiminnot ja CancellationToken.
Suunnittelumallit	Object Pool, Singleton, Observer tai muu tarkoituksenmukainen suunnittelumalli.
Funktionaalisen ohjelmoinnin tekniikat	Puhtaat funktiot, lambda-lausekkeet ja LINQ.
Unityn ohjelmointirajapinta	Pelimoottorin ominaisuuksien hyödyntäminen ohjelmallisesti ja dynaamisesti.
Kaikkia edellä mainittuja aiheita ei tarvitse esitellä. Valitse sellaiset esimerkit, jotka osoittavat parhaiten omaa osaamistasi ja kykyäsi soveltaa opintojaksolla käsiteltyjä asioita.

Pyri vastaamaan jokaisen esiteltävän ohjelmointiratkaisun kohdalla seuraaviin kysymyksiin:

Mitä? Mitä toiminnallisuutta olet toteuttanut?
Miten? Miten toteuttamasi lähdekoodi toimii?
Miksi? Miksi olet päätynyt juuri kyseiseen ohjelmointiratkaisuun?
4. Arviointikriteerit
Projektia arvioidaan viiden arviointikriteerin perusteella. Jokainen osa-alue arvioidaan asteikolla 0–5.

Arviointikriteeri	Arvioitavat asiat	Painoarvo
Ohjelmistoarkkitehtuuri	Luokkien vastuualueet, järjestelmien välinen kommunikointi, riippuvuudet ja ohjelmiston rakenteen johdonmukaisuus.	20 %
Olio-ohjelmointi	Abstraktion, kapseloinnin, periytymisen, polymorfismin ja SOLID-periaatteiden tarkoituksenmukainen soveltaminen.	20 %
Koodin laatu	Lähdekoodin luettavuus, nimeäminen, johdonmukaisuus, ylläpidettävyys, uudelleenkäytettävyys ja laajennettavuus.	20 %
Soveltava ohjelmointi	Itsenäisesti toteutetut ominaisuudet, ongelmanratkaisukyky ja opintojaksolla käsiteltyjen ohjelmointitekniikoiden soveltaminen.	20 %
Koodin ymmärtäminen	Kyky selittää lähdekoodin toimintaa, perustella ohjelmointiratkaisuja ja tunnistaa niiden vahvuuksia sekä kehityskohteita.	20 %
Yhteensä	100 %
5. Arviointimatriisi
Alla oleva arviointimatriisi määrittelee arviointikriteerien osaamistasot arvosanoille 1, 3 ja 5. Arvosanoja 2 ja 4 käytetään, kun osoitettu osaaminen sijoittuu kuvattujen tasojen väliin.

Arviointikriteeri	1 - Tyydyttävä	3 - Hyvä	5 - Kiitettävä
Ohjelmistoarkkitehtuuri	Järjestelmä toimii pääosin, mutta luokkien vastuualueet ja niiden väliset riippuvuudet ovat osittain epäselviä.	Toiminnallisuus on jaettu loogisiin kokonaisuuksiin, joiden vastuualueet ja keskinäinen kommunikointi ovat selkeitä.	Arkkitehtuuri on johdonmukainen, modulaarinen ja helposti laajennettava. Järjestelmien väliset riippuvuudet ovat tarkoituksenmukaisia.
Olio-ohjelmointi	Hyödyntää pääasiassa projektipohjan valmiita olio-ohjelmointiratkaisuja. Itsenäinen soveltaminen on vähäistä.	Soveltaa olio-ohjelmoinnin periaatteita tarkoituksenmukaisesti omissa ohjelmointiratkaisuissaan.	Soveltaa olio-ohjelmoinnin periaatteita itsenäisesti ja johdonmukaisesti sekä osaa perustella niiden hyödyt projektin arkkitehtuurille.
Koodin laatu	Koodi on pääosin ymmärrettävää, mutta sisältää tarpeetonta toistoa, epäjohdonmukaisuuksia tai ylläpidettävyyttä heikentäviä ratkaisuja.	Koodi on selkeää, johdonmukaista ja ylläpidettävää. Luokkien ja metodien nimeäminen kuvaa niiden käyttötarkoitusta.	Koodi on selkeää, uudelleenkäytettävää, laajennettavaa ja tarkoituksenmukaisesti abstrahoitua ilman tarpeetonta monimutkaisuutta.
Soveltava ohjelmointi	Projektipohjaan on toteutettu vähäisiä itsenäisiä muutoksia tai yksinkertaisia lisäominaisuuksia.	Projektiin on toteutettu toimivia itsenäisiä ominaisuuksia hyödyntäen opintojaksolla käsiteltyjä ohjelmointitekniikoita.	Projektiin on toteutettu perusteltuja, itsenäisiä ja teknisesti onnistuneita ratkaisuja, joissa opittuja tekniikoita sovelletaan tarkoituksenmukaisesti.
Koodin ymmärtäminen	Osaa pääosin kuvailla, mitä esitelty lähdekoodi tekee.	Osaa selittää, miten ja miksi lähdekoodi toimii sekä perustella keskeiset ohjelmointiratkaisut.	Osaa perustella ratkaisujaan, arvioida vaihtoehtoisia toteutustapoja ja tunnistaa ohjelmiston arkkitehtuurin vahvuuksia sekä kehityskohteita.
Arvosana 0 (hylätty): Arvioitavasta osa-alueesta ei ole riittävää näyttöä tyydyttävän osaamistason saavuttamiseksi.

Arvosanaa alentavat tekijät
Arviointimatriisin perusteella muodostettua arvosanaa voidaan alentaa seuraavista syistä. Vähennyksen suuruus riippuu havaitun puutteen vakavuudesta ja laajuudesta.

Arvosanaa alentava tekijä	Perustelu	Vähennys
Lähdekoodin puutteellinen ymmärtäminen	Opiskelija ei kykene selittämään projektinsa keskeisen lähdekoodin toimintaa tai perustelemaan tehtyjä ohjelmointiratkaisuja.	-0,5 – -1
Kritiikitön tekoälyn tai ulkopuolisen koodin hyödyntäminen	Projektissa on käytetty tekoälyn tuottamaa tai muualta saatua lähdekoodia ilman sen riittävää ymmärtämistä, arviointia tai tarkoituksenmukaista sovittamista osaksi projektia.	-0,5 – -1
Opintojaksolla käsiteltyjen periaatteiden sivuuttaminen	Projektissa on jätetty hyödyntämättä opintojaksolla käsiteltyjä keskeisiä ohjelmointiperiaatteita ja tekniikoita ilman perusteltua syytä.	-0,5 – -1
Itsenäisen ongelmanratkaisun puuttuminen	Projektissa ei ole havaittavissa omaa suunnittelua, itsenäistä ajattelua tai opitun soveltamista, vaan toteutus perustuu lähes kokonaan valmiiden ratkaisujen kopioimiseen.	-0,5 – -1
Tarpeettoman monimutkaiset tai perustelemattomat ratkaisut	Lähdekoodi sisältää merkittävästi tarpeetonta monimutkaisuutta, päällekkäistä toiminnallisuutta tai arkkitehtuuria heikentäviä ratkaisuja, joita opiskelija ei kykene perustelemaan.	-0,5 – -1
Edellä olevia alentavia tekijöitä sovelletaan vain, jos jokin ym. on hyvin vahvasti esillä toteutuksessa. Arvioinnissa ei palkita tarpeettoman monimutkaisia ohjelmointiratkaisuja tai pelkästään toteutettujen ominaisuuksien lukumäärää. Yksinkertainen, toimiva ja hyvin perusteltu ratkaisu voi olla parempi kuin monimutkainen ratkaisu.

6. Vertaisarviointi
Jokainen opiskelija osallistuu muiden opiskelijoiden Code Review -esitysten vertaisarviointiin. Vertaisarvioinnin tavoitteena on harjoitella lähdekoodin, ohjelmointiratkaisujen ja ohjelmistoarkkitehtuurin kriittistä arviointia.

Arvioi jokainen esitys edellä esitetyn arviointimatriisin perusteella asteikolla 0–5 seuraavien arviointikriteerien mukaisesti:

Ohjelmistoarkkitehtuuri
Olio-ohjelmointi
Koodin laatu
Soveltava ohjelmointi
Koodin ymmärtäminen
Muista
Code Review -esityksen tarkoituksena ei ole osoittaa, kuinka paljon koodia olet kirjoittanut, vaan kuinka hyvin ymmärrät toteuttamaasi lähdekoodia ja osaat soveltaa opintojaksolla käsiteltyjä ohjelmoinnin periaatteita.

Hyvä ohjelmoija ei ainoastaan osaa toteuttaa toimivaa ohjelmistoa, vaan ymmärtää myös, miksi ohjelmisto kannattaa toteuttaa tietyllä tavalla ja miten tehtyjä ratkaisuja voidaan ylläpitää ja laajentaa tulevaisuudessa.


Code reviewTyöpaja
Vertaisarvioi vähintään 5 opiskelijan Shoot 'Em Up -peliprojekti seuraavilla osa-alueilla.

Projektia arvioidaan viiden arviointikriteerin perusteella:

Arviointikriteeri	Arvioitavat asiat	Painoarvo
Ohjelmistoarkkitehtuuri	Luokkien vastuualueet, järjestelmien välinen kommunikointi, riippuvuudet ja ohjelmiston rakenteen johdonmukaisuus.	20 %
Olio-ohjelmointi	Abstraktion, kapseloinnin, periytymisen, polymorfismin ja SOLID-periaatteiden tarkoituksenmukainen soveltaminen.	20 %
Koodin laatu	Lähdekoodin luettavuus, nimeäminen, johdonmukaisuus, ylläpidettävyys, uudelleenkäytettävyys ja laajennettavuus.	20 %
Soveltava ohjelmointi	Itsenäisesti toteutetut ominaisuudet, ongelmanratkaisukyky ja opintojaksolla käsiteltyjen ohjelmointitekniikoiden soveltaminen.	20 %
Koodin ymmärtäminen	Kyky selittää lähdekoodin toimintaa, perustella ohjelmointiratkaisuja ja tunnistaa niiden vahvuuksia sekä kehityskohteita.	20 %
Yhteensä	100 %

SPO - Shoot 'em up -pelin lähdekoodin palautusTehtävä
Palautettavissa alkaen: tiistaina 8. joulukuuta 2026, 08.00
Palautettava viimeistään: sunnuntai 13. joulukuuta 2026, 00.00
Palauta kaikki pelin (itse kirjoittamasi) lähdekoodi .zip-paketissa (jos sinulla on lähdekoodi esim. Unityssa Scripts-kansiossa ja sen alikansioissa, pakkaa se kokonaisuus kansioineen). Nimeä paketti Sukunimi_Etunimi_shootemup.zip ja lataa paketti Learniin.
