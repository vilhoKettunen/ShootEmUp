# Notes — teaching notes for this workspace

## Reader
Vilho Kettunen, Unity shoot-'em up course student. Reads English docs; the exam spec itself is Finnish.
Time pressure: code review presentation Mon 8 Dec 2026 (in class), source zip opens same day 08:00 and closes Sun 13 Dec 00:00.

## Standing constraints when teaching or editing here
- AGENTS.md §2.1–§2.8 are binding for any code change; check them before proposing anything.
- Questions to the user go ONLY through `ask_user_question`, batched, recommended option first with "(Recommended)".
- Task docs are `.txt`, English, ≤158 chars per line (VS 2022 in Unity mode has no word-wrap).
- Grading ignores graphics and fun. Never spend his time on visuals before the review.
- Level 5 needs justification + an alternative that was rejected + one strength and one weakness per example.

## What already exists (do not re-derive)
- `Assets/Scripts/documentation/CODE-REVIEW-2026-12-08/` — START-HERE, PRESENTATION-SCRIPT, REVIEW-Q_AND_A,
  REMAINING-WORK, AUDIT-FINDINGS (F1–F33 with file:line), plus a `teach/` mirror of this workspace.
- This workspace (`teach/`) sits OUTSIDE the git repo root (`D:\git\unity\shoot em up`). The repo copy is the pushed one;
  keep both in sync, or edit the repo copy and re-mirror.
- Lessons 0001–0003 + cheat sheet + glossary are written and self-consistent with the code as of 2026-12-07.

## Verified facts worth reusing (checked against source, not guessed)
- Unity version installed: 6000.5.10f1 (project states 6000.5.6f1). `Awaitable` exists; `.Coroutine()` does NOT — hence AsyncRunner.
- Compile check recipe that works without opening Unity (useful for verifying edits):
  csc from `C:\Program Files\Unity\Hub\Editor\6000.5.10f1\Editor\Data\DotNetSdk\sdk\8.0.318\Roslyn\bincore\csc.dll`,
  run via `dotnet <csc.dll>`, referencing `Data\NetStandard\ref\2.1.0\netstandard.dll`, every DLL in
  `Data\Managed\UnityEngine\*.dll`, plus `Library\ScriptAssemblies\{Unity.InputSystem,Unity.TextMeshPro,UnityEngine.UI}.dll`,
  and all `Assets\Scripts\**\*.cs` + `Assets\Settings\InputSystem_Actions.cs`. Pass paths as direct quoted args
  (a response file breaks on spaces in this path). Last run: exit 0, zero errors.
- Enemy stat spread: Vulture 30HP/100pts · Falcon 60/150 · Zigzag 25/200 · Dropper 40/250 (GuaranteesDrop) · Tank 120/300 · Boss 800/2000.
- `Assets/Resources/PoolSpaceObjects.asset` is the ONLY asset under a real Resources folder; audio mixers/playlists live elsewhere (§F1).

## Fixes applied 2026-12-07 night (compiled clean, NOT yet opened in Unity)

**Committed and pushed as `c731165` on `origin/master`.** Everything below is already in git, so any
revert is one command: `git checkout c731165^ -- <path>` restores the pre-fix version of that file.

- EnemyZigzag uses cached `mainCamera`; BossEnemy no longer shadows `firingCts` (base owns it via protected accessors);
  WaveManager destroys procedural wave textures after play; `bossLike()` is type-only;
  dead `UiMainMenuButton` deleted + stripped from 4 view prefabs; UI button fields → `[SerializeField] private`;
  `UiView.DefaultState` now set BEFORE `base.Awake()` in three views (it was dead code before).
- Prefab integrity re-checked: no dangling `component` or `m_GameObject` fileIDs after the block removals.

## Open risks to watch
- Unity has not imported these edits yet. First thing tomorrow: open Unity, confirm zero console errors, then play-test (Phase A of REMAINING-WORK.txt).
- If a prefab edit misbehaves in Unity, revert that file with git rather than fixing at the podium.
- Phase C items (enemy weapon variety, player weapon stat spread, docs §5 compliance) are AFTER the presentation — do not start them before Dec 8.

## Teaching habits that worked
- Teach by pointing at real file:line in his own project; abstract explanations did not stick.
- Quiz with equal-length options and immediate feedback (`assets/quiz.js`, `.q[data-answer]` + `.opt[data-id]`).
- Give him exact sentences to say out loud, plus the rejected alternative for each example.
