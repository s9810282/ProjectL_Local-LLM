# Stage 1 Boss Patterns and Unit Attack Inspection Implementation Plan

> For agentic workers, follow `superpowers:executing-plans` for inline execution or `superpowers:subagent-driven-development` if selected. Check off items only after collecting the corresponding evidence.

**Goal.** Give View the three Stage 1 boss patterns and their live values first. Then give deck and combat consumers a one-field regular/lobbed classification and the complete existing targeting and wall-policy details.

**Architecture.** Extend the current unit-range preview and owned-card snapshot. Core resolves the applicable attack profile and designated boss, and owns rules, source revisions and immutable results. View owns unit selection, labels, icons, input and presentation.

**Tech stack.** Unity 6000.0.73f1, C#, NUnit EditMode, ProjectL.Core.Contracts, ProjectL.Core.Application and ProjectL.Systems.

**Approved spec.** [Boss pattern and attack inspection design](../specs/2026-11-23-boss-pattern-and-unit-attack-inspection-design.md). The subsequent icon requirement adds the derived `UnitAttackMethodFacts.Kind` described in Phase C. [View handoff draft](../handoffs/2026-11-23-boss-pattern-and-unit-attack-inspection-core-view-handoff.md).

## Global constraints

- Phases A → B → C → D, with a report and a user review stop after each. The boss API is independently deliverable at B. The user handles commits and pushes.
- Edit Core and its publication path. Keep gameplay behavior, old public factories/constructors, Chapter 2 callers and existing result arms compatible. Use test-owned Core fixtures. The later View implementation, View tests, scenes and production stage activation belong to their respective owners.
- English documents, Korean code comments, matching Unity metadata for new C# files. Reuse the existing preview slot, Job and Buffer. Keep the existing assembly reference direction.
- File shorthand below: `Core/` = `Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/`; `CombatService/` = its sibling `CombatSystem/`; `Tests/` = `Assets/Tests/EditMode/`.

## Review focus

| Failure likely to reach the player | Owning check |
| --- | --- |
| Boss card disappears because the fixed boss returns `BasicAttackDisabled` | B1, through the real preview result |
| Opening the card rolls a warning, changes the consumed mask or queues another stomp | A1, B1, repeated reads and a two-threshold crossing |
| A pending answer belongs to a previous entity, battle or combat revision | B2, replacement, stale source and fresh retry |
| A unit without a current legal attack loses its method, or an older profile-less failure starts throwing | C2, temporary restriction versus missing definition |
| A deck card shows the wrong icon or splash rules for a non-default profile | C1–C2, compare both wall-policy axes, resolved instance and both read paths |

## Phase A — Stage 1 pattern facts and rule ownership

**A1. Make the numbers readable from their existing owners.** Work in `Core/Application/Combat/{SoundWaveWarning,SoundWaveImpact,Stage1BossSchedule,Stage1Debris,Stage1Roar}.cs`. Use `Core/Contracts/Combat/Stage1PatternState.cs` as the phase and mask owner.

- [x] Characterize the current rule boundaries with the existing `Tests/SoundWaveWarningTests.cs`, `Stage1DebrisTests.cs`, `Stage1RoarTests.cs` and `CoreIntegration/Stage1BossPatternCycleTests.cs`. Add a focused Core case where missing: with maximum HP 101, the 70% and 30% boundaries are HP 70 and 30. Test equality, recovery, and before/after snapshots with different maximum HP. Preserve the existing requirement that current HP decreases before a crossing can occur.
- [x] Name the normal/low wave column limits (2/3) and inclusive 50% boundary in the wave owner. Give the schedule one ordered definition of threshold percent and mask bit (70 → 1, 30 → 2). Execution and inspection must calculate crossing HP from that definition using wide integer arithmetic. Each side of a transition uses its own maximum HP. The card reads the current maximum HP. Preserve the coalesced stomp when one hit crosses both thresholds.
- [x] Share the maximum debris count (2), its hit durability (1) and the actual wave and knockback specs between the existing execution path and the reader. For Roar, reuse `CommonAttackDamage(..., ReactionAttack)` without an event sink and `BasicRange(input, boss)`; actual committed fan cells remain in the reservation. Check execution, its evidence validation and inspection still agree.

**A2. Define and project immutable facts.** Modify `Core/Contracts/Combat/BossPatternKey.cs` and `Core/Application/Combat/BossPatternFacts.cs`. Create `Core/Contracts/Combat/Stage1BossPresentation.cs` and `Core/Application/Combat/Stage1BossPatternFacts.cs`.

- [x] Add `SoundWave = 30`, `Stage1Stomp = 40`, `Stage1Roar = 50`. Keep Chapter 2 keys 10/20. The current base class is in Application while the preview result lives in Contracts. Define a Contracts-level `IBossPatternFacts` exposing `BossPatternKey Key { get; }`, and let the existing `BossPatternFacts` implement it. The three new sealed facts inherit that same base. Preserve the original Chapter 2 public type, namespace and `Patterns` signature. Application already has friend access to Contracts for construction.
- [x] Give `Stage1BossPresentation` read-only `BossId`, `Stage1RoarPhase Phase` and `IReadOnlyList<IBossPatternFacts> Patterns`. In each typed entry publish a fixed trigger identity and the exact members in the approved design. Return wave, stomp, roar in that order. Store threshold rows as immutable percent/health/consumed values.
- [x] Build those entries in an Application projection, `Stage1BossPatternFacts.Read(CombatCommandInput input, CharacterCombatFacts unit)`. Return no presentation for a different objective target, legacy Roar unit, Chapter 2 boss, dead/off-field unit or ended encounter. Use the admitted Sound Wave definition and designated entity. A deployed living boss is inspectable before the first warning, including while its phase state is empty. Do not execute the scheduler to identify it.
- [x] Add `Tests/Stage1BossInspectionTests.cs` for the full field contract, modified reaction damage and effective range, zero knockback, locked warnings, and absence cases. With identical input, two reads must leave phase, consumed mask, RNG, reservations and character facts unchanged. An active warning may contain zero columns. A pending cycle may consume another crossing without queuing another stomp.

**Review gate A.** Run the A filters below. Report the facts and rule parity, including the legacy boss and Chapter 2 regression results. Publication through the UI-facing preview is Phase B.

**Phase A verification, 2026-11-23.** The internal reader also works during deployment once the objective boss is on the field. Sound Wave columns and Roar fan cells stay in their existing reservations. The modified Roar case compares the card against the HP lost by an unarmored target and the depth of the committed fan. A one-hit debris piece uses the same durability for its definition, initial health and display. Unit-range publication is pending Phase B.

| Unity EditMode run | Result and local evidence |
| --- | --- |
| Pre-change Core and CoreIntegration | 8,185 total, 8,161 passed, 1 failed, 23 skipped. `SoulEaterAuthoringTests.RegistrationPreservesGravekeeperAndGrantsAcquisitionOnlyThroughRoster` found `Unit_SoulEater` in the starting roster. Exit 2. `C:/Temp/ProjectL-inspection-baseline-07cf374c-e268-40ed-beb5-28bc0b79d79c/results.xml` |
| Before implementation | 11 crossing cases passed. The missing Stage 1 projection failed the new inspection check. Exit 2. `C:/Temp/ProjectL-inspection-red-9718f7a6-84db-4a84-b631-15c79fe6f319/results.xml` |
| Final Phase A gate and related regressions | 143 passed, 0 failed, 0 skipped. Inspection 19, wave warning 9, wave impact 23, debris 7, Stage 1 Roar 9, thresholds 6, Stage 1 cycle 7, Chapter 2 publication 39, legacy boss Roar 21 and boss turn 3. Exit 0. `C:/Temp/ProjectL-inspection-gateA-final-2bcb97ad-a83c-4c17-b153-0cfc00fbd9b9/results.xml` |

Each evidence directory also contains the matching `editor.log`.

## Phase B — Publish and verify the boss selection API

**B1. Carry the presentation even when basic attack range is unavailable.** Modify `Core/Contracts/Results/UnitAttackRangeResult.cs` and `Core/Application/Combat/CombatAttackQueries.cs`. Reuse `CombatCommandCalculator.GetUnitAttackRange` and `CombatPreviewResult.ForUnitAttackRange`.

- [x] Add optional `Stage1BossPresentation Stage1Boss` to the result. In `UnitRange`, leave missing-unit and finished-battle returns first. Resolve the presentation for the selected unit independently of attack readiness. Carry it on the appropriate success or failure branch and keep move cells, range cells, reason and unit ID. Preserve public `Success` and `Failure` call shapes and defensive-copy semantics.
- [x] Add `Tests/CoreIntegration/UnitInspectionPublicationTests.cs`. Enter using the existing Sound Wave encounter fixture, submit `UnitAttackRange(bossId)` and read the published answer. Assert `!Succeeded`, `BasicAttackDisabled`, matching boss ID and three entries. Exercise the wave → stomp → warned roar → wave cycle and compare the returned phase, threshold consumption and numbers to actual events. Select another unit, legacy boss and Chapter 2 boss. None yields Stage 1 facts. Confirm Chapter 2's own presentation still reads both of its patterns.

**B2. Bind the answer to the publication that produced it.** Modify `CombatService/CombatPreviewService.cs` and `UnitAttackRangeResult.cs`. Follow `Core/Contracts/Results/MovementRangeResult.cs` for an unstamped calculator result and positive stamped revision.

- [x] Add `long SourceRevision` and `WithSourceRevision(long revision)` retaining every payload field and the already-owned cell arrays. Stamp every unit-range answer with the revision captured before assembly. Include this kind in the existing final revision/turn check while retaining battle identity and current request checks.
- [x] Verify success and failure stamps via the preview service. Cover superseded requests, revision/turn changes before publication and exit/re-entry. A stale attempt must not replace the current answer or advance its answered request number. A retry for the current source may publish. Use test-owned read-sink/fixture control to change the source deterministically, and keep preview metadata changes distinct from gameplay state changes.
- [x] Update the boss section of the handoff with actual signatures, key values, a verified failed-range example that still carries all patterns, and the XML/log evidence. Tell View which revision to compare and which reservations own live overlays.

**Review gate B.** Run the B filters and both Core assemblies. Report the independently usable boss API and current encounter activation status. Stop before starting the attack-method change.

**Phase B verification, 2026-11-23.** Deployment inspection published all three entries with `BasicAttackDisabled`. The integration fixture checked the four phases through actual previews and compared wave and Roar damage, warnings, threshold consumption and spawned debris with the combat events. The resumed low-health wave committed two columns under its three-column limit. Legacy Roar and Chapter 2 returned no Stage 1 entries, and Chapter 2 continued to publish keys 10 and 20.

The service discards a changed request, revision, turn or battle. Tests isolated a turn change at a fixed revision, exited during assembly, and re-entered with the same request number, revision and turn. The answer counter did not advance on a discarded calculation. A fresh request succeeded. Invalid definitions in the current battle still raise their original errors. The linked handoff documents the selection contract and operational stage wiring.

| EditMode run | Cases and exit code | Evidence directory under `C:/Temp/` (each contains `results.xml` and `editor.log`) |
| --- | --- | --- |
| Pre-B Core and CoreIntegration | 8,180 passed, 1 failed, 23 skipped. Exit 2. | `ProjectL-inspection-B-baseline-ced0aab7-582d-4f3a-b424-b875a82d6c32` |
| Before implementation | 3 expected failures for missing boss facts and stale revision/turn publication. Request replacement passed. Exit 2. | `ProjectL-inspection-B-red-f265da98-0415-47fc-abf4-e9d1b2af8e09` |
| Review regression before correction | Exit during assembly reproduced a roster consistency exception. Eight other cases passed. Exit 2. | `ProjectL-inspection-B-exit-red-eb61b179-b1cd-4c41-9002-70b64fcb9c83` |
| Final B filter | All 92 passed. Unit inspection publication 11, unit attack range 15, wave entry 16, wave publication 4, Stage 1 cycle 7, tail publication 39. Exit 0. | `ProjectL-inspection-B-final-626820b6-4d91-416c-8a3b-053129681a0b` |
| Final Core and CoreIntegration | Core 6,795 passed and 14 skipped. CoreIntegration 1,396 passed, 1 failed and 9 skipped. Exit 2. | `ProjectL-inspection-B-full-31870730-8796-4b66-a814-e3aa3f944476` |

All 8,204 pre-B case names and outcomes matched, including repeated case names. The 11 additional publication cases passed. The existing failure is `SoulEaterAuthoringTests.RegistrationPreservesGravekeeperAndGrantsAcquisitionOnlyThroughRoster`. The starting roster contains `Unit_SoulEater`.

## Phase C — Basic attack method for deck cards and combat units

**C1. Publish the simple icon discriminator and detail values on an owned card.** Create `Core/Contracts/Snapshots/UnitAttackMethodFacts.cs`. Modify `Core/Contracts/Snapshots/AttackPatternSnapshot.cs` and `Core/Application/Roster/OwnedCharacterStatsCalculator.cs`. Reuse `Contracts/Commands/{TargetingMethodSpec,AttackOcclusionSpec}.cs` under `Core/`.

- [x] Add immutable `UnitAttackMethodFacts(TargetingMethodSpec method, AttackOcclusionSpec occlusion)` with `Method`, `Occlusion` and derived `BasicAttackKind Kind` (`Regular`, `Lobbed`). For the gameplay icon, `Delivery == IgnoreWalls` means Lobbed and `RequireClear` means Regular. Propagation is an independent detail under both kinds. Classify the definition once in Core. Terrain-induced bypass, character category, projectile graphics and localized labels are separate inputs to other systems.
- [x] Add `AttackPatternSnapshot.AttackMethod` and forward its existing `Method` property to the same immutable method. Keep the three-argument constructor and historical default wall policy. Supply `profile.Method` and `resolved.Occlusion` on the real owned-card path. Preserve sorting, range cells and splash offsets. Expose shape, choice mode, choice angle, width, splash shape/percentage, delivery and propagation through the two existing specs. Existing stats still supply movement and attack range.
- [x] In `Tests/OwnedCharacterStatsCalculatorTests.cs`, exercise all four wall-policy pairs, player cannon splash 70%, a regular shot, unchanged baseline cells/offsets, a legacy constructor and a resolved owned card. Use independently constructed policies to catch reference-equality mistakes. Verify detailed fields are available even when the UI uses only `Kind`.

**C2. Publish the same information on combat selection.** Extend `UnitAttackRangeResult.AttackMethod` and `CombatAttackQueries.UnitRange`. The profile lookup is owned by `Core/Contracts/Combat/CombatCommandInput.cs`.

- [x] On the normal path, use the profile already selected for range. On a temporary attack restriction, expose the method when an applicable definition permits a basic attack. Missing unit, ended battle or a definition without basic attack yields no method. A profile-less early return that was previously valid remains valid. If lookup needs factoring, share exact owned ID + definition key and permitted base fallback with `RequiredProfile`. Preserve its existing errors on required paths and never substitute a base profile for a grown unit requiring its own. Preserve both optional payloads during revision stamping.
- [x] Extend `Tests/UnitAttackRangeQueryTests.cs` and the B publication fixture. Compare a player cannon (70%) with an enemy cannon (50%), a non-cannon using the same delivery policy, a regular shot gaining elevation bypass, an independently chosen propagation policy, a disarmed unit, a basic-attack-disabled unit, an exact owned profile, and a missing profile on both tolerated and required paths. Compare the same owned cannon across deck and combat. Validate existing legal ranges, including cannon adjacent-cell restrictions, and keep the boss facts available on a boss with no basic attack.

**Review gate C.** Run the C filters and both Core assemblies. Show one icon-only read and one detailed read for each context. Review that changing a unit's method or wall policy requires one definition change and no View-side mapping by unit ID.

**Phase C verification, 2026-11-23.** The owned-card snapshot and the revision-stamped unit-range answer publish the same immutable method and two-axis wall policy. The legacy deck constructor uses `RequireClear` and `FromImpact`. The tests exercised the four wall-policy pairs, a regular shot with elevation bypass, an exact owned profile, a disarmed unit and profile-less inputs. The fixed boss still publishes its three patterns on `BasicAttackDisabled` with an absent attack method.

| Context | Icon-only read | Detail read and observed fixture values |
| --- | --- | --- |
| Owned deck card | `card.AttackPattern.AttackMethod.Kind` | `card.AttackPattern.AttackMethod.Method.SplashPercent` returned 70. The deck diagram included the adjacent cell. |
| Combat selection | `answer.UnitRange?.AttackMethod?.Kind` on the matching, stamped answer | `answer.UnitRange?.AttackMethod` contained the same owned cannon method and wall rules (`IgnoreWalls`, `FromImpact`). The adjacent cell was excluded. The enemy cannon had the same wall rules and 50% splash. |

The previous read contracts exposed the deck method and the combat cells, with the wall policy held by the unit definition. A content change to targeting or wall policy can now be made at its owning definition and read through both existing contracts. View can bind the icon to `Kind` without a unit-ID mapping. Deck and combat projection remain the verification points for authored data. Rule changes also require the affected legal-cell or wall regressions. The existing service registration, preview slot and state publication contracts are reused.

| Unity EditMode run | Result | Evidence directory under `C:/Temp/` (each contains `results.xml` and `editor.log`) |
| --- | --- | --- |
| Pre-C Core and CoreIntegration | 8,191 passed, 1 failed, 23 skipped. Exit 2. | `ProjectL-inspection-C-baseline-d801f39f-8547-4924-b15f-4d3484304658` |
| Before implementation | 62 passed, 10 expected failures for absent attack-method facts. Exit 2. | `ProjectL-inspection-C-red-c5256dcc-7f1f-4df2-975a-387f7b2fe138` |
| Final C filter | 135 passed. Owned character stats 38, run deck contract 9, unit attack range 22, unit inspection publication 12, wall attack admission 45 and wall attack effects 9. Exit 0. | `ProjectL-inspection-C-gate-16d00cf0-aa6f-4ccd-8e64-7a00fcd2fb7a` |
| Final Core and CoreIntegration | Core 6,806 passed and 14 skipped. CoreIntegration 1,397 passed, 1 failed and 9 skipped. Exit 2. | `ProjectL-inspection-C-full-64d02aca-de45-4835-8cc5-ec23f5a80085` |

The comparison matched all 8,215 baseline case names and outcomes, including duplicate names. Twelve additional cases passed. The existing failure is `SoulEaterAuthoringTests.RegistrationPreservesGravekeeperAndGrantsAcquisitionOnlyThroughRoster`. The starting roster contains `Unit_SoulEater`.

Independent review found no blocking issue. The exact-profile tests distinguish method and definition key. A same-key competing owned ID with a distinct wall policy remains an additional coverage case. The publication fixture uses test-owned cannon definitions. Production asset wiring and UI behavior are outside this verification.

## Phase D — Core verification and View handoff

- [x] Compare focused and full EditMode XML to a current baseline. Record exact fixtures/counts, skipped or failed cases and evidence paths. Identify any remaining failure by test name and impact. Recheck enum compatibility, old constructors and source stamp through actual production entry points.
- [x] Finalize the [View handoff](../handoffs/2026-11-23-boss-pattern-and-unit-attack-inspection-core-view-handoff.md) with implemented identifiers, evidence, limitations and operational activation status. Cover selection before hover, switching pinned units across revisions, hidden/absent data, deduplicating Sound Wave, two wall stages and the basic icon. Record Unity UI/playback acceptance as View-owned.
- [x] Deliver the handoff locally and report each API's status. Core delivery ends with these read contracts, regression evidence and the handoff document.

**Phase D verification, 2026-11-23.** Reused the pre-C baseline for the outcome comparison and ran a fresh combined inspection filter and both Core assemblies on the current checkout. The final 294 focused cases match their full-run counterparts. All 8,215 pre-C case names and outcomes were retained, including duplicate names. The 12 additional cases passed and the final outcomes match the Phase C full run.

| Unity 6000.0.73f1 EditMode run | Passed | Failed | Skipped | Exit | Evidence |
| --- | ---: | ---: | ---: | ---: | --- |
| Pre-C full baseline | 8,191 | 1 | 23 | 2 | [XML](<C:/Temp/ProjectL-inspection-C-baseline-d801f39f-8547-4924-b15f-4d3484304658/results.xml>) · [Log](<C:/Temp/ProjectL-inspection-C-baseline-d801f39f-8547-4924-b15f-4d3484304658/editor.log>) |
| D combined focus | 294 | 0 | 0 | 0 | [XML](<C:/Temp/ProjectL-inspection-D-focused-cfa24d4b-8546-4b9e-9423-9b714f752a8c/results.xml>) · [Log](<C:/Temp/ProjectL-inspection-D-focused-cfa24d4b-8546-4b9e-9423-9b714f752a8c/editor.log>) |
| D full Core and CoreIntegration | 8,203 | 1 | 23 | 2 | [XML](<C:/Temp/ProjectL-inspection-D-full-79eebc27-309b-4e4c-a667-a444c0d2fa68/results.xml>) · [Log](<C:/Temp/ProjectL-inspection-D-full-79eebc27-309b-4e4c-a667-a444c0d2fa68/editor.log>) |

- Boss rules and projection. `Stage1BossInspectionTests` 19, `SoundWaveWarningTests` 9, `SoundWaveImpactTests` 23, `Stage1DebrisTests` 7, `Stage1RoarTests` 9, `Stage1BossPatternCycleTests` 7, `SoundWaveBossEntryTests` 16 and `SoundWavePublicationTests` 4.
- Publication and compatibility. `UnitInspectionPublicationTests` 12, `TailBossPatternPublicationTests` 39, `TailBossPatternCalculatorTests` 9, `OwnedCharacterStatsCalculatorTests` 38 and `RunDeckContractTests` 9.
- Range and wall policy. `UnitAttackRangeQueryTests` 22, `WallAttackAdmissionTests` 45, `WallAttackEffectsTests` 9 and `AttackElevationTests` 17.

The full run reports Core 6,806 passed and 14 skipped. CoreIntegration reports 1,397 passed, 1 failed and 9 skipped. The existing `SoulEaterAuthoringTests.RegistrationPreservesGravekeeperAndGrantsAcquisitionOnlyThroughRoster` failure still flags `Unit_SoulEater` in the starting roster, which violates the authored acquisition-only expectation.

The source comparison confirmed the prior `BossPatternKey` values 0, 10 and 20, the Chapter 2 list signature, the three-argument `AttackPatternSnapshot` constructor and both legacy range factories. Integration fixtures exercised the real deck stats query, battle entry, preview service and read sink for positive revision stamps on success and failure. The closing handoff records the serialized stage activation status and the remaining View-owned Unity Play Mode acceptance. [Core → View handoff](../handoffs/2026-11-23-boss-pattern-and-unit-attack-inspection-core-view-handoff.md)

## Verification recipe for implementation

Capture a pre-change baseline. For new contracts, run the focused case before implementation and record the expected failure, then rerun after implementation. Use the project's approved AppData-capable Unity launch. The following PowerShell invocation runs from the checkout, waits for the hidden editor and uses a fresh output directory. Set `$inspectionSelection` to a row's arguments from the table.

```powershell
$inspectionSelection = '-assemblyNames "ProjectL.Tests.Core;ProjectL.Tests.CoreIntegration"'
$inspectionEvidence = Join-Path ([IO.Path]::GetTempPath()) ('ProjectL-inspection-' + [guid]::NewGuid())
[void][IO.Directory]::CreateDirectory($inspectionEvidence)
$inspectionXml = Join-Path $inspectionEvidence 'results.xml'
$inspectionLog = Join-Path $inspectionEvidence 'editor.log'
$inspectionArgs = '-batchmode -nographics -runTests -testPlatform EditMode -projectPath "' + (Get-Location).Path + '" ' + $inspectionSelection + ' -testResults "' + $inspectionXml + '" -logFile "' + $inspectionLog + '"'
$inspectionRun = Start-Process -FilePath 'D:/Program Files/Unity/Hub/Editor/6000.0.73f1/Editor/Unity.exe' -ArgumentList $inspectionArgs -WindowStyle Hidden -Wait -PassThru
if (!(Test-Path -LiteralPath $inspectionXml)) { throw "Missing Unity results. Inspect $inspectionLog" }
([xml](Get-Content -Raw -LiteralPath $inspectionXml)).'test-run' | Select-Object result,total,passed,failed,skipped
Write-Output $inspectionEvidence
```

| Gate | Unity selection |
| --- | --- |
| A | `-testFilter "Stage1BossInspectionTests;SoundWaveWarningTests;SoundWaveImpactTests;Stage1DebrisTests;Stage1RoarTests;Stage1BossPatternCycleTests;TailBossPatternPublicationTests"` |
| B | `-testFilter "UnitInspectionPublicationTests;UnitAttackRangeQueryTests;SoundWaveBossEntryTests;SoundWavePublicationTests;Stage1BossPatternCycleTests;TailBossPatternPublicationTests"` |
| C | `-testFilter "OwnedCharacterStatsCalculatorTests;RunDeckContractTests;UnitAttackRangeQueryTests;UnitInspectionPublicationTests;WallAttackAdmissionTests;WallAttackEffectsTests"` |
| Full | `-assemblyNames "ProjectL.Tests.Core;ProjectL.Tests.CoreIntegration"` |

Check the process exit code, case names and XML together. A focused gate needs executed cases for each named fixture and passing feature assertions. For a full run report its actual status and compare failures to the baseline. A pre-existing failure still belongs in the report.
