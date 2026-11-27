# Lava Eruption — Phase 4 execution record

**Scope:** Task 6 of the [approved implementation plan](../plans/2026-11-17-new-stage-gimmicks-core-implementation-plan.md#task-6-warn-and-launch-characters-from-lava-eruption). Phase 5 and the held Smog phase are not included. No commit or push.

**Status:** Complete. Stopped at the Phase 4 review gate.

## Behavior and contracts

- Stage-local, opt-in `LavaEruptionGimmickAuthoring` supplies all eight tuning values through fresh immutable Data and Spec values. Default warning/activation boundaries are 1/3; each faction end remains one timing unit.
- `LavaEruptionGimmickState` owns the announced centers and schedule. Its derived five-cell warning crosses do not block movement or attacks. Invalid sites cancel in place, with no retargeting.
- Activation captures distinct original recipients before displacement. Legal landing candidates use the existing cell admission contract for every occupied cell, stay inside the authored square, exclude the source cross, and reserve accepted footprints. Another cross is a legal destination. No destination means stationary settlement.
- Existing arrival processing precedes direct maximum-HP percentage loss. Shield and numeric damage modifiers do not affect that loss. Existing lethal/Reconstruction and health execution records remain authoritative.
- `LavaEruptionAttackStatus` holds its authored multiplier/window, pending/active state, and remaining own-turn ends. It activates at the next own faction start and expires after the configured own turns. Reapplication replaces the previous window. The shared effective-stat arithmetic also feeds actual attack damage, including reactions; multiplication and intimidation floor once. Existing deferred Focus behavior remains disabled.
- `CombatLavaEruptionActivationEvent` publishes cancellation and the original target/source pairs. `CombatLavaEruptionLaunchEvent` publishes source, from/landing/final cells, HP loss, final HP/status, and landing RNG evidence. `CombatLavaEruptionEvent` publishes warning/skip/resolution and the state change. Event IDs are 66–68; existing IDs are unchanged.
- Accepted state remains under the existing combat Buffer. Publication validates schedule, original target capture, latest occupancy, RNG, direct loss, and status evidence before installation. Reapplying an already installed proposal follows the existing idempotent Buffer behavior and changes nothing.

## Verification evidence

Unity version: **6000.0.73f1**. Runs use the approved AppData-access batch path. Artifacts: `C:/Temp/ProjectL-Eruption-20261118/`.

| Check | Result | Artifacts |
|---|---|---|
| Entry: full Core | 6,124 passed; 0 failed; 12 existing opt-in skips | `entry-core.xml`, `entry-core.log` |
| Entry: the Phase 3 record's 15 CoreIntegration fixtures | 142 passed; 0 failed | `entry-integration.xml`, `entry-integration.log` |
| Initial new tests | Compilation failed on the not-yet-created Eruption contracts; this was not a runtime test verdict | `eruption-red.log` |
| Publication red | Wrong warning schedule and RNG were accepted before the dedicated validator | `publication-red.xml` |
| Actual reaction attack red | Active Eruption displayed increased Attack but actual reaction damage bypassed that path | `eruption-focused.xml` |
| Review reproduction | Two-target presence reconciliation first exposed a stale pre-reconciliation reference; after that fix, seed 10 reproduced rejection of an unchanged Eruption status carried by a Cohesion update | `review-red.xml`, `review-red2.xml` |
| Intermediate full Core | 6,163 passed; 2 registry-inventory failures; 12 skips. Added the new status key and three event samples without removing existing assertions | `core-final.xml`, `core-final.log` |
| Final full Core | 6,168 passed; 0 failed; 12 existing opt-in skips (6,180 total) | `core-final3.xml`, `core-final3.log` |
| Final selected CoreIntegration (26 fixtures) | 215 passed; 0 failed; 0 skipped | `integration-final.xml`, `integration-final.log` |

The selected integration set contains the entry gate's 15 fixtures plus `LavaEruptionPublicationTests`, `StatusEffectPublicationTests`, `TraitStatePublicationTests`, `TraitAttackGrantPublicationTests`, `CombatCommandPublicationTests`, `CombatCompletionPublicationTests`, `CombatRewardPublicationTests`, `PeriodicStatusPublicationTests`, `NewTraitAttackPublicationTests`, `TraitMovementAttackPublicationTests`, and `AttackSweepTransportTests`. It is not the entire CoreIntegration assembly. `core-final2.log` records a project-lock abort while the preceding completed batch was still shutting down; no test result is attributed to that attempt. The final run started after confirming the old process had exited.

The new tests cover default and non-default tuning, center/cardinal targets, insufficient sites, platform exclusion, fixed-site cancellation, full-footprint landing, destination reservations, another-cross landing without recapture, stationary settlement, shields, lethal loss/Reconstruction, both faction owners, refresh, two-turn windows, actual reaction attacks, single-rounding arithmetic, deterministic replay, forecast uncertainty, and atomic invalid publication. A combined fixture checks fresh Meteor flames before Eruption HP loss and subsequent Chain contact at the resulting location, including Chain passage through an eruption cross.

## Review and change locality

One independent read-only review found one Important publication-validator issue and no Critical/Minor findings. An unrelated status update carrying the same pending Eruption status must not be interpreted as another grant. The implementation preserves explicit same-value grants while distinguishing those other updates. Its reproduced failure is green in the final full Core run. No review finding remains open.

Static verification: `git diff --check` passed; all 11 new C# files have matching `.meta` files and LF line endings; the new pure Core/Data files have no Unity import. FMOD/font bytes match the saved entry baseline. The existing two registry/evidence fixtures are authored by GwonCheonmyeong; the new key and event samples extend their coverage without removing assertions.

Changing a stage's cross count or percentages requires authoring data only. Changing Eruption placement/launch rules requires its rule and evidence validator plus their tests; it does not require reading other gimmick rule bodies. Changing the Attack window requires the typed status, common lifecycle hooks, effective-stat arithmetic, and actual attack integration. Those shared contracts legitimately require health/status/attack and full Core regression coverage.

No Framework service, Job, Factory layer, or alternate runtime store was added. Composition only registers Eruption between Meteor and Chain. The D2 forecast contract gains the ability to carry displacement and HP loss in one outcome; Eruption owns the impact interpretation. Buffer remains the transaction owner. Read models derive from the recipient status and gimmick state.

## Working-tree separation and limits

The entry tree already contained the D2 forecast implementation/tests/documents and unrelated FMOD/font edits. Their snapshot and manifest are preserved at `C:/Temp/ProjectL-Eruption-20261118/baseline/`. No uncommitted Thorn Bomb files remained at entry. The shared D2 files touched by this phase are `StageGimmickComposition.cs` (Eruption registration) and `HazardImpact.cs` (combined displacement/loss outcome). Other new Eruption files and the authoring, state/evidence, lifecycle, effective-stat, and attack hooks belong to Phase 4.

No View implementation, scenes, production activation, or PlayMode/visual acceptance is included. Later View work must consume published full warning cells and actual launch/stationary results, and distinguish pending versus active Attack windows. The full five-gimmick handoff remains Phase 7.
