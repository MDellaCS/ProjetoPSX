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
