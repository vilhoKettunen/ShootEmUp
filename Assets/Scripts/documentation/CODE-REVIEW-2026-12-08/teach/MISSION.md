# Mission

## Learner
Vilho Kettunen, student in "Soveltava ohjelmointi" (Applied Programming), Unity shoot 'em up course project.

## Why they want to learn this
Tomorrow (Dec 8, 2026) is the **mandatory 5-minute Code Review presentation** ("tentti"), pulled in alphabetical order,
plus peer review of classmates. **This is the hard deadline tonight.**

The source-code zip submission OPENS Dec 8 08:00 and closes **Sunday Dec 13 00:00** — five days of slack. So code
cleanup and the zip are NOT tonight's problem; being able to present and explain in under 5 minutes IS.

The grade is NOT about the game being fun or pretty. From `final_task.md`:

> "Arvioinnissa ei keskitytä pelin graafiseen ulkoasuun tai viihdyttävyyteen, vaan erityisesti lähdekoodin laatuun,
> ohjelmistoarkkitehtuuriin, itsenäisesti toteutettuihin ohjelmointiratkaisuihin ja niiden ymmärtämiseen."

> "Hyvä ohjelmoija ei ainoastaan osaa toteuttaa toimivaa ohjelmistoa, vaan ymmärtää myös, miksi ohjelmisto
> kannattaa toteuttaa tietyllä tavalla..."

## The real risk
The game already runs end-to-end (menu -> waves -> boss -> endless harder laps; respawn x3 -> game over).
So functionality is not the problem. **Explanation is.** Five deductors (-0.5 to -1 each) fire when the student
cannot explain their own code, or cannot justify why it is built that way:

| Deductor | Trigger |
|---|---|
| Lähdekoodin puutteellinen ymmärtäminen | Cannot explain core code or justify decisions |
| Kritiikitön tekoälyn tai ulkopuolisen koodin hyödyntäminen | AI/foreign code without understanding, evaluation, or deliberate adaptation |
| Opintojaksolla käsiteltyjen periaatteiden sivuuttaminen | Course principles unused without a justified reason |
| Itsenäisen ongelmanratkaisun puuttuminen | No own design thinking visible |
| Tarpeettoman monimutkaiset tai perustelemattomat ratkaisut | Unjustified complexity or duplicated functionality |

## Grading criteria (5 x 20%, scale 0-5)
1. Ohjelmistoarkkitehtuuri - responsibilities, inter-system communication, dependencies, coherence
2. Olio-ohjelmointi - abstraction, encapsulation, inheritance, polymorphism, SOLID
3. Koodin laatu - readability, naming, consistency, maintainability, reusability, extensibility
4. Soveltava ohjelmointi - independently implemented features, problem solving, applied course techniques
5. Koodin ymmärtäminen - explain how/why, justify decisions, identify strengths AND development targets

Level 5 requires: justify decisions, **evaluate alternative implementations**, name strengths and weaknesses.

## Presentation structure (mandatory shape)
| Time | Topic | Content |
|---|---|---|
| 30 s | Game intro | Show the finished game briefly |
| 1 min | Software architecture | Key classes, responsibilities, inter-system communication |
| 1 min | OOP + code quality | Concrete source examples of OOP principles / reuse / extensibility |
| 2 min | Independently implemented functionality | 1-2 own solutions: how it works + justify the choice |
| 30 s | Critical self-assessment | What went especially well; what to do better next project |

Also required: **separate the shared course template from own work**, and open the scripts in the editor beforehand.

Every presented solution must answer: **Mitä? (what) / Miten? (how) / Miksi? (why)**.

## Learning priorities (in order)
1. **Wave system + Awaitable + CancellationToken** - learner's self-declared weakest area, and it is the
   centerpiece "independent solution" (procedural wave generation is a deliberate deviation from the teacher's
   authored-texture approach, so it WILL be questioned).
2. Object Pool internals + SpaceObject inheritance/collision spine.
3. Events & game-state ownership in ApplicationController (+ unsubscribe symmetry).
4. InputController Instance vs Current; UI view stack.

## Constraints
- ~45 minutes of study time tonight before sleep. Short, high-retention lessons only.
- Docs written to `Assets/Scripts/documentation/` as `.txt`, English, max 158 chars/line (VS 2022 Unity mode has no wrap).
- Course rules AGENTS.md §2.1-§2.8 are binding and must be named in explanations.
