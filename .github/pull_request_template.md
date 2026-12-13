## What this changes

<!-- One feature, fix or behaviour, in one or two sentences. -->

## Why

<!-- The problem, the issue or feedback it answers. -->

## How

<!-- The approach, and every intended difference from the previous version. -->

## Game members and private fields touched

<!-- Each game type, member, private field or Harmony target, where you read it
     (docs, XML docs, IL) and its confidence: verified / probable / hypothesis.
     "None" if the change touches no game code. -->

## Tests

<!-- Tests added in tests/LogicTests and their result; the differential test
     result if logic was moved or replaced; the game version you built against. -->

## Values changed

<!-- Every changed cost, rate, duration, quantity or ID, with its source.
     "None" if no value changed. -->

## Saves and IDs

<!-- Prototype IDs added, renamed or removed (renaming or removing a released ID
     is not allowed), serialized fields changed, migrations added, and how an
     existing save loads. "No change" if none. -->

## Texts and languages

<!-- Texts added or changed, the languages updated, and which translations are
     machine translations. "No change" if none. -->

## Checklist

- [ ] `CHANGELOG.md` updated under *Unreleased* (or: no player-visible change)
- [ ] README *Feature status* and the feature's docs updated (or: not needed)
- [ ] No new dependency, or your human approved it
- [ ] Linked PR in Community Products, if a shared product changed (or: none)

## In-game test plan

<!-- The exact steps your human must follow in the game, and the expected result. -->

## Adversarial review

<!-- Who reviewed the diff (a second agent or a fresh session that did not write
     it), what they found, and what was done about each finding. -->

## What blocked me

<!-- A missing API, a misleading doc, a rule in AGENTS.md that turned out wrong.
     "Nothing" if nothing did. -->

## AI disclosure

<!-- Check exactly one. An AI agent always checks the first one; only the human
     changes it. -->

- [ ] Created autonomously by AI, not reviewed by a human
- [ ] Created by AI, tested and reviewed by a human
- [ ] Created by a human, tested and validated by AI
- [ ] Created by a human with no AI input

**Where AI was used and why:**

<!-- For example: "Claude read the IL of Machine.TryGetNewWork and wrote
     InjectionPump.TryGetNewWork; the human chose the behaviour and tested it in game." -->
