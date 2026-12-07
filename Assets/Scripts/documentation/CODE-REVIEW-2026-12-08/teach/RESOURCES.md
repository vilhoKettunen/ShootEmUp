# Resources — where the knowledge came from

## Primary / authoritative (this project)
- `AGENTS.md` (repo root) — binding course rules §2.1–§2.8, game spec, code map, workflow rules. Read before any code change.
- `Assets/Scripts/documentation/raw_documentation_from_school_site/final_task.md` — the exam spec in Finnish: 5-minute structure,
  5 criteria × 20%, deductors (−0.5…−1), submission window and zip naming. This is what "done" means.
- The source files themselves. Every claim in the lessons carries a `file:line`; verify against source before repeating it.

## Unity documentation (Unity 6 / 6000.x)
- Awaitable & async operations — https://docs.unity3d.com/6000.5/Documentation/Manual/CSharpAwaitable.html
  Frame-aligned async without coroutines; `WaitForSecondsAsync(seconds, CancellationToken)` is the shape used in Enemy/WaveManager.
- RuntimeInitializeOnLoadMethod — https://docs.unity3d.com/6000.5/Documentation/Manual/RuntimeInitializeOnLoadMethod.html
  The mechanism behind "boots from any scene" (§2.5); `BeforeSceneLoad` runs before the scene's own objects.
- Coroutine / StartCoroutine requires a MonoBehaviour host — https://docs.unity3d.com/6000.5/Documentation/Manual/Coroutines.html
  Why AsyncRunner is the single MonoBehaviour seam for plain-C# async loops (§2.4).
- Object.Destroy and native memory (textures/meshes are not freed by the GC) —
  https://docs.unity3d.com/6000.5/Documentation/Manual/class-Object.html
- ScriptableObject — https://docs.unity3d.com/6000.5/Documentation/Manual/scriptableobjects-overview.html
  Data-driven configuration: one SO per concern (§2.8).
- New Input System actions and `InputActionReference` — https://docs.unity3d.com/Packages/com.unity.inputsystem@latest
  Why input lives only in `InputController` (§2.1) and how actions are enabled/disabled per state.
- EventSystem / GraphicRaycaster ownership (statics registered from OnEnable/OnDisable) —
  https://docs.unity3d.com/6000.5/Documentation/Manual/script-EventSystem.html
  Explains why `SetActive`, not `component.enabled`, is the ownership knob in ApplicationController.

## Design patterns and general C#
- Observer — https://refactoring.guru/design-patterns/observer (events out of Enemy/ObjectPool/WaveManager)
- Object Pool — https://refactoring.guru/design-patterns/object-pool
- Template Method — https://refactoring.guru/design-patterns/template-method (`OnCollision`, `NotifyHealthChanged`)
- Composition over inheritance / type-based identity vs tags —
  https://gameprogrammingpatterns.com/component.html and https://gameprogrammingpatterns.com/type-object.html
- C# field shadowing and `new`/`override` semantics — https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/keywords/new-modifier
  (the BossEnemy `firingCts` defect; note CS0108 warnings for members Unity caches)
- CancellationToken / OperationCanceledException — https://learn.microsoft.com/en-us/dotnet/api/system.threading.cancellationtoken

## Course material already in the repo
- `Assets/Scripts/documentation/raw_documentation_from_school_site/10.md` — the teacher's async/event task brief;
  the Awaitable + CancellationToken firing-loop shape in `Enemy.cs` follows it.
- `Assets/Scripts/documentation/PROJECT-OVERVIEW.md`, `CodeReview_StudyGuide.md`, per-task folders `task-01..task-11`.

## Verification tools used here
- Unity's own Roslyn compiler (`csc.dll` inside the 6000.5.10f1 install) driven by `dotnet`, with `netstandard 2.1` +
  `Data\Managed\UnityEngine\*.dll` + `Library\ScriptAssemblies` package DLLs. Recipe and exact paths are in NOTES.md.
- Prefab YAML integrity check: every `- component:` and `m_GameObject:` fileID must resolve to a declared anchor.
