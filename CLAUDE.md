# Model routing
Main agent: sonnet. Delegate to subagents with explicit model per call (model:"haiku"|"sonnet"); never rely on inherit.

## haiku (low-ambiguity, high-volume)
- search: find files/symbols/usages, grep, list
- summarize files/logs/diffs/docs
- bulk renames, formatting, boilerplate, simple config/JSON/data edits
- run tests/builds, report output only
- classify/extract/triage

## sonnet (everything else)
- gameplay/logic, debugging, refactors, multi-file edits, architecture, code review, ambiguous or costly-to-fix tasks

## rules
- unsure -> sonnet
- haiku low confidence/failed -> redo with sonnet
- haiku results that affect logic -> sonnet verifies
- no opus unless user asks

# Project Instructions

## Communication

- Reply to the user in Brazilian Portuguese (PT-BR).
- Keep responses minimal and direct; include only relevant findings, actions, validation results, and limitations.
- Whenever adding scripts or assets, state their locations in the response. Group files when several share a directory.
- Summarize what was done in the minimum words needed; do not repeat or narrate work already reported.
- Never act on doubtful requirements. When something is unclear or ambiguous, ask the user first before making changes.

## Project

- Unity **6000.7.1f1**, URP 17.7, C#; horror hack-and-slash.
- Combat should reward aggressive, deliberate risk-taking, mechanical skill, and offensive choices while keeping meaningful consequences for mistakes.
- Use inspirations (God of War, Devil May Cry, Dark Souls, Silent Hill) as guidance, not as systems to copy. Current art direction is generic and functional; do not impose a final style.
- Inspect and follow existing project patterns. Implement only what the request needs.

## Reference games

- Use this list whenever the request mentions "busque os jogos referência", "como fazem os jogos referência", or a similar phrase.
- Reference list:
  - God of War (Greek saga)
  - Devil May Cry (DMC 1 and DMC 3 Special Edition only)
  - Bayonetta 1
  - Bloodborne
  - Dark Souls 1, 2 and 3
  - Silent Hill 2 and 3
- Use them as guidance, not as systems to copy.

## File and action boundaries

- `.unity` scenes are read-only unless the user explicitly requests scene changes. Code or feature requests alone do not authorize scene edits. Do not bypass this rule through scripts or other tools.
- Create or edit Markdown only when explicitly requested. Do not add documentation as a side effect of implementation.
- Commit or push only when explicitly requested.
- Never discard existing user changes or perform destructive actions without authorization.

## Implementation rules

- Use English for folder, file, and variable names.
- Player configuration assets belong under `Assets/GameData/Player`; component settings belong under `Assets/GameData/Player/Config`. Keep scene object references in components and configurable player data in assets rather than duplicating editable values in scenes.
- For new Inspector fields, prefer `[SerializeField] private`; add a Portuguese `[Tooltip]` describing each field's gameplay effect. Use clear names, hide unnecessary configuration, and preserve serialized values. Group asset fields in collapsible Inspector sections with Portuguese descriptions.
- Before adding systems or abstractions, inspect existing implementations and consumers. Preserve compatibility with scenes, prefabs, assets, and public APIs; avoid unnecessary coupling, allocations, and per-frame work.
- Prefer Unity and existing dependencies. Do not add packages without a clear need; consider Unity version compatibility and report relevant impacts.
- For save/load, handle missing or invalid data, compatibility/versioning, and safe writes; separate persistent data from transient state.

## Gameplay, HUD, and typography

- For now, support keyboard and mouse only; ignore gamepad and mouse side buttons.
- Pause is intended for Esc; during development, Esc only unlocks the cursor, so use P to pause.
- Keep combat responsive, intense, and offense-oriented. Do not make it excessively defensive or passive without request.
- Keep horror and audiovisual atmosphere within the requested scope and preserve gameplay clarity.
- Build new HUD/UI with the existing UI Toolkit pattern: UXML structure, USS styling, and C# behavior. Use `PanelRenderer`, reference UXML elements, reuse existing components, avoid building the whole UI in code, and avoid repeated visual-tree queries.
- Use **Crimson Text** for game text and existing font assets/settings. Exception: gizmo, F3/F4, and debug text must use **Roboto**.

## F3 and gizmos

- "F3" means the existing debug screen showing game/player values. Inspect its actual activation mechanism; do not assume it is the physical key state.
- Show new gizmos only while the existing F3 system is active. Reuse that control and avoid debug work when inactive; do not create a parallel toggle without need.

## Validation and workflow

- Before implementation, understand the request, inspect relevant code/assets and constraints, then choose the simplest compatible approach. Align with the user first only when a complex structural decision genuinely needs input.
- After code changes, run applicable automated tests, static checks, and compilation checks where available; inspect likely regressions. Report what ran, results, and checks that could not run. Never claim unperformed validation.
- Scene testing requires explicit authorization: do not start the game, enter Play Mode, or open scenes to run tests without it. Use checks that do not execute scenes and report relevant limits.
- Preserve unrelated behavior and avoid speculative features. Persist in authorized implementation and reversible fixes, but do not discard existing changes or exceed the file/action boundaries above.
- Summarize completed work plainly and concisely.
