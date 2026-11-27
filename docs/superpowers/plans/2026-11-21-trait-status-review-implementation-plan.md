# Combat Trait Fixes and Refactoring Implementation Plan

**Status.** All four implementation phases are complete. Unity compiled the Phase 2 HUD changes, and HUD and combat playback acceptance remain pending. The final Core regression found no new failures or skips. CoreIntegration retains the pre-existing Soul Eater loadout assertion failure. The original Phase 1 full checkout baseline was blocked before test discovery, and the final regression used the pre-Phase 4 checkout and the available Phase 1 reports for comparison. [Design and review evidence](../specs/2026-11-21-trait-status-review-design.md) · [Core/View handoff §78](../handoffs/2026-09-24-view-core-data-boundary-handoff.md#78-trait-status-review-requests--2026-11-21)

## Implementation reviews

| Phase | Owner | Decision at review |
|---|---|---|
| 1. Combat and status corrections | Core | Do actual contacts, status reads and reserve events match the corrected rules? |
| 2. Status descriptions | Combat View | Can the player identify the shield and each Bleeding contributor in Unity? |
| 3. Trait ownership | Core | Can Acceleration and Cohesion each be changed in their own rule boundary while replay and combat results remain equivalent? |
| 4. Allocation and final regression | Core, with View acceptance recorded separately | Do all 34 registrations reuse their stateless rule, do unit-specific results stay independent, and do the measured paths and full regressions meet their checks? |

The earlier plan had nine stops. Its baseline belongs before the first edit and its full regression belongs after the final edit. Several other stops had the same owner and acceptance decision. Each task below still has its own comparison, so a failed case identifies the affected change. Pause after each numbered phase and report evidence before starting another authorized phase. The user handles commits and pushes.

Phase 2 can use today's published snapshots. The View owner can start when ready and report scene acceptance independently of later Core work. Phase 4 uses Phase 1’s corrected read model. Core publishes through the existing transition and Buffer transaction. View consumes the public values. [Transition publisher](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CombatSystem/CombatTransitionPublisher.cs) · [Buffer transaction](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/BufferSystems/Core/BattleTransactions.cs)

## Why these changes improve locality

The following cases apply sections 2–6 of `feature-change-locality-guidelines.md`. The current call sites are verified in source. The change in maintenance effort is an expectation to check after implementation. [Project locality criteria, §4.6](../handoffs/2026-09-30-combat-view-design-session-handoff.md#46-기능-변경의-독립성--조립과-기능-구현-분리)

| Change case | Current edit and knowledge required | Proposed edit boundary | Verification that remains necessary |
|---|---|---|---|
| Change how Acceleration consumption is reported | The scope spends the held amount. A maintainer must also read Hunter's finish wrapper to find event emission and the guard for reselection. | Put the spend and its evidence together in the scope. The executor owns the order between completion and Hunter selection. Subsequent changes to the consumption amount or event use the scope contract. | Multi-hit, nested attacks, preview and the relative order of Hunter events share the same attack completion. |
| Change Cohesion's authored configuration | The trait factory and common physical-defense calculator each construct the definition from the same four fields. | Both callers use the Cohesion factory's typed conversion. A field-mapping change has one implementation. | The projected board and profile-read contract still affect defense, shield eligibility and stale-read detection. |
| Bind the same trait for two different units | In 34 rows the registry creates a rule once, but the factory constructs another at each binding. The maintainer must distinguish rule lifetime from the unit's configuration and current state. | Change those 34 rows in `TraitRegistry.CreateDefault`. Capture each registration's existing rule. The resolved definition, effect wrapper and expected state remain binding-specific. | Check all 34 construction sites, exercise different ranks and current states under preview and actual execution, and run both full Core suites. |

## Phase 1 — Correct direct contacts and published status feedback

- [ ] **Capture the baseline before editing.** Record the revision and local changes. Run the two full Core assemblies sequentially as described below, or reuse matching XML for the same source state and selection. Keep totals, skips and failing fullnames/messages for Phase 4. Use fixture inputs for 0% splash, a fully absorbed contact, mixed Bleeding and a zero attack grant.
- [x] **Direct hits.** Pin the two reproduced failures through accepted commands. A report-only splash target retains its result row and HP, receives no Intimidation and gains no Roar count. Exercise the source-traced Thorn Heart branch with a report-only ally as the only reflection-eligible candidate. In direct delivery, use `hit.Landed` for inclusion in `deliveredVictims`, Roar hit counting and consideration of reflection. Retain the actual recipient ID for Intimidation and the original contact ID for Roar. A positive splash and a landed hit absorbed by a shield still qualify. Check Sacrifice redirection, Lava Cannon's footprint, reflection opportunity/group ordering, attack completion and preview input immutability. [AttackDirectDamageCalculator](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Application/Combat/AttackDirectDamageCalculator.cs) · [CombatAttackDelivery](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Application/Combat/CombatAttackDelivery.cs) · [ThornHeartAttackScope](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Application/Artifact/ThornHeartAttackScope.cs)
- [x] **Bleeding removal.** Return a unit through the placement boundary to Hand and EnemyWaiting. For stacks from A and B, emit one existing `StatusRemoved` per distinct contributing trait origin in the current sorted event order. For two stacks from A, emit one. At the five-stack cap, a sixth applier who only refreshes the timer contributes no removal. Read the ordered stacks at cleanup, then use the existing distinct/sort pass. Check the shared timer, frozen per-stack damage, lethal-stack credit, shield history, equipment and the final published state. [CombatPlacementCalculator](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Application/Combat/CombatPlacementCalculator.cs) · [CombatReserveReturnCleanup](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Application/Combat/CombatReserveReturnCleanup.cs) · [BleedingStatus](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Contracts/CombatEffects/BleedingStatus.cs)
- [x] **Zero-valued attack grants.** In `Capture`, calculate the applied attack total once and admit the row when the applied or held amount is positive. In the same reserve cleanup pass, omit zero-valued attack grants when collecting removal origins. Keep canonical zero entries, their timers and other eligible status families. Exercise zero alone, zero plus positive from the same origin, separate positive/zero origins and zero plus held Acceleration. Verify prior snapshots remain immutable. Retain meaningful zero-magnitude Taunt events and existing zero-percent Armor Breaker/Recon contributions. [StatusEffectReadModel](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Application/Combat/StatusEffectReadModel.cs) · [typed status snapshots](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Contracts/Snapshots/StatusEffectSnapshot.cs)

**Exit evidence.** For each correction, record the baseline assertion and the passing result separately. Include ordered events, recipient/source identity and the public read in the relevant case. Each task uses its own focused selection below.

### Phase 1 execution record — 2026-11-21

**Review status.** The three corrections passed independent Core verification. The checkout also passed the four Phase 1 CoreIntegration fixtures. The pre-edit full checkout baseline remains unavailable.

**Starting state.** `feature/Cheon/Core/NewCombatSytem` at `a484a74891dcda2c128af291866ba9768e949d06`. Core and its tests had no local edits. The plan and design were untracked. The handoff, FMOD catalog/cache/DLL metadata, PostFX/UI banks, font assets, render pipeline assets and project settings already had local changes.

| Correction | Before the production edits | After the edits |
|---|---|---|
| Direct contacts | With 0% radial splash, a full-HP secondary target acquired Intimidation from actor 1, the shielded Roar holder gained one hit, and the only eligible player in the splash of a structure hit triggered one Thorn Heart reflection. | The accepted attack preserved rows 2/3/4 with damage 20/0/0 and only unit 2 received Intimidation. At 70% the same rows dealt 20/14/14. Preview matched damage and preserved the input. A fully shielded landed splash advanced Roar once at zero HP loss. A structure primary triggered reflection only through a landed player splash, with ally 3 and a later reflection group. On Sacrifice, Intimidation followed the guardian and Roar counted the protected contact. Lava Cannon kept its surviving footprint targets. |
| Bleeding removal | Stacks applied by 9 then 7 produced a removal for 9 only on both return paths. With five distinct owners, cleanup reported only the first. | Both Hand and EnemyWaiting emitted `Returned`, then `StatusRemoved` for 7 and 9 in that order targeting unit 20, then the final trait state with Bleeding cleared. Two stacks from 9 produced one removal. At the cap the removals named owners 1–5. The sixth application refreshed the timer to 3 and preserved the five stored damage values. Existing periodic, equipment and shield-history controls passed. |
| Zero attack grants | A zero-only Vanguard grant produced an Attack Increase row and removal for owner 90. With a positive grant from 91, cleanup also named 90. | A zero-only grant retained its canonical timer (2 → 1) and produced neither feedback. A positive grant from the same or a different owner produced one removal for the positive owner. Held Acceleration 3 still produced a row with applied amount 0. Prior snapshots retained their original timers. Zero-percent Armor Breaker/Recon and zero-magnitude Taunt removal remained visible. |

**Unity runs.** All runs used 6000.0.73f1 with AppData access. Both full checkout baselines exited 1 before test discovery at `CombatSceneEventPresenter.cs(304,10): CS1513`. The post-edit checkout selection for the four Phase 1 CoreIntegration fixtures stopped at the same error. None produced XML. After the authorized syntax repair, Unity compiled the checkout and exited 0. Moving the declaration of `Bind(FieldGridMapper)` next to its body restored `SpawnEffects` and `BindChapter` to class scope. The same four fixtures passed all 18 cases with zero skips: NewTraitAttackPublicationTests (2), PeriodicStatusPublicationTests (3), ReserveReturnPublicationTests (4) and StatusEffectPublicationTests (9). [View compilation site](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/ViewSystem/Combat/Playback/CombatSceneEventPresenter.cs#L304)

The isolated Unity project used the three Core assemblies, the complete Core fixture assembly, the frozen reference data and Test Framework 1.6.0. Final source and assembly-definition hashes matched the checkout for 1,240 production files and 471 test files. The full-assembly XML comparison found all baseline cases, 20 added cases and the same 14 skipped fullnames. Both full isolated runs exited 0.

| Independent Core selection | Selected | Passed | Failed | Skipped |
|---|---:|---:|---:|---:|
| Full baseline | 6,707 | 6,693 | 0 | 14 |
| New reproductions and controls on unchanged Core | 18 | 8 | 10 | 0 |
| Contact fixtures, final full-run selection | 102 | 102 | 0 | 0 |
| Reserve/read fixtures plus PeriodicStatusTurnTests | 119 | 119 | 0 | 0 |
| Full final | 6,727 | 6,713 | 0 | 14 |

**Local evidence for Phase 4.** Under `C:\Temp\ProjectL-trait-phase1-`, use the following suffixes as part of the directory name. Each directory contains the assembly-named `.log` and, when discovery succeeded, `.xml`. The baseline XML retains skip reasons and the reproduction XML retains each failing fullname and assertion.

| Run | Directory suffix |
|---|---|
| Checkout baseline, Core | `baseline-88c552ef-46a8-454e-9dff-0324a03cd4a8` |
| Checkout baseline, CoreIntegration | `baseline-integration-ec177c32-b23b-4d68-9375-ab81ffb923ce` |
| Isolated Core baseline | `isolated-baseline-5cdd345d-ff4f-49dd-be25-b39a6e8079d7` |
| Reproductions before fixes | `red-verified-38548fe3-16dd-437e-bcef-fd25d5dbec7f` |
| Isolated reserve/read selection | `green-status-4a7a1103-da87-4b49-93ba-8deba276f8e9` |
| Isolated full Core, including final contact fixtures | `final-core-f86e888c-76ff-4f29-9296-1abfd1ef8b8b` |
| Checkout Phase 1 CoreIntegration before syntax repair | `checkout-integration-focused-3567ea69-4964-47a7-ad7a-d6295b996bc8` |
| Checkout Phase 1 CoreIntegration after syntax repair | `checkout-syntax-fix-da301369-c665-48bb-a93c-340d76d437c3` |

## Phase 2 — Correct the two HUD descriptions

**Edit surface.** Both fixes belong to `CombatStatusDescriptionFormatter`. Core already publishes the shield origin and ordered Bleeding stacks. The terrain activation owns the physical vent identity. The existing Bleeding summary owns the total damage and one remaining-turn count. [CombatStatusDescriptionFormatter](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/ViewSystem/Combat/Display/Unit/CombatStatusDescriptionFormatter.cs) · [terrain shield origin](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Application/Combat/FumaroleSettlement.cs) · [Bleeding formatter binding](../../../Assets/ProjectL/Script/Systems/Factory/Runtime/InGame/View/CombatUnitStatusFactory.cs) · [Bleeding summary template](../../../Assets/ProjectL/DataBaseSO/ViewGroup/UnitStatusVisual/Item/UnitStatusVisual_Bleeding.asset)

- [x] Format the known `EffectOwnerKind.Terrain` / `StaticTerrainKind.Fumarole` shield as Fumarole. Its aggregate origin uses instance 0. Omit that instance suffix and preserve current formatting and error handling for other origins.
- [x] For `BleedingEffectSnapshot`, group the actual stacks by their complete origin in first-application order. Append each contributor's count and damage subtotal to the existing summary. Skip the generic first-source line. Leave the shared timer in the summary.
- [ ] **Exit evidence from the View owner in Unity.** Check a positive Fumarole shield alone, beside a trait shield, after partial absorption and after depletion. Check one Bleeding row for A(1) + B(3) and A(1) + A(1) + B(3), with totals 4 and 5 and one timer. Record HUD refresh, compilation and playback separately. If using an existing fixture or preview, identify the surface actually observed. Follow the combat View policy: no new View tests or MSBuild run. Report **컴파일 미확인** until confirmed in Unity.

### Phase 2 execution record — 2026-11-21

Implemented both display changes in `CombatStatusDescriptionFormatter`. The aggregate terrain shield source reads `분기공`. The Bleeding description uses `GroupBy` with the full `EffectOriginKey`, so contributor lines follow first appearance in the ordered published stacks. The existing HUD summary and the contributor subtotals use the same damage-sum helper. Each contributor line contains its stack count and damage subtotal. The summary carries the shared remaining-turn count.

Source review traced the typed snapshots through the existing factory, description template and HUD entry creation. The edit requires the public origin equality and stack order contracts plus the existing summary binding. Core and Buffer continue to own state and timing. The existing View formatter owns both text conversions and uses the current HUD bindings. `git diff --check` passed for the formatter. [HUD entry creation](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/ViewSystem/Combat/Display/Unit/CombatUnitStatuses.cs) · [Effect origin equality](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Contracts/CombatEffects/EffectOriginKey.cs)

**Unity checks for the View owner**

- [x] **Compilation — passed on 2026-11-21.** Unity 6000.0.73f1 recompiled `ProjectL.Systems.dll` in batch mode and exited 0 with no compiler errors. Local log `C:/Temp/ProjectL-phase2-compile-17f7c254b99148d38c389a8fafd2739b/editor.log`.
- [ ] **HUD refresh — pending.** On a surviving unit with a positive Fumarole-only shield, open its status tooltip and confirm that the list refreshes and the source reads `분기공` without `출처 #0`. Repeat with a trait shield present, then absorb damage while some of the Fumarole balance remains. Verify the separate source lines and updated budgets. Deplete the shield and check that the row hides when the combined eligible budget reaches zero, or remains visible while the trait shield still has an eligible balance.
- [ ] **Bleeding tooltip — pending.** For A(1) + B(3), expect one row with 2 stacks, total damage 4 and one timer. The contributor lines show A with 1 stack and damage 1, then B with 1 stack and damage 3. For A(1) + A(1) + B(3), expect one row with 3 stacks, total damage 5 and one timer. The contributor lines show A with 2 stacks and damage 2, then B with 1 stack and damage 3. After a turn-start tick, confirm the shared timer refreshes once.
- [ ] **Combat playback — pending.** After live shield and Bleeding events, check that the HUD reflects the committed balances and stacks. The current map mapper has no Fumarole terrain mapping, and the event table routes unregistered events such as `CombatFumaroleEvent` to `Skip`. Live Fumarole acceptance depends on those existing integration tasks. If a fixture or preview is used for the tooltip check, record the exact surface observed and leave live playback pending. [Terrain mapping](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/ViewSystem/Combat/Display/Map/EnvironmentVisualKinds.cs) · [Playback routing](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/ViewSystem/Combat/Playback/Ordering/CombatEventTypeTable.cs) · [Terrain View handoff](../handoffs/2026-11-20-chapter-terrain-core-view-handoff.md)

## Phase 3 — Localize Acceleration completion and Cohesion conversion

- [x] **Acceleration and Hunter.** Characterize repeated hits, nested scopes, repeated completion, a terminal attack, and an actor with both traits. Move actual spend calculation and its two ordered events beside the spend in `AttackTraitScope.Finish`. Return whether the call completed the scope for the first time, including a first finish with zero consumption. At the sole executor call site, finish a started attack, then reconcile Hunter only on first completion with no active ancestor and a nonterminal projection. Remove the obsolete Hunter wrapper. Keep the current observation point, damage origin, subsequent Intimidation cleanup, other Hunter entry paths and non-owning per-hit scope copies. Compare held attack, event order and targets, Hunter RNG/rewards and preview immutability. [AttackTraitScope](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Application/Combat/AttackTraitScope.cs) · [HunterApplication](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Application/Combat/HunterApplication.cs) · [AttackDeliveryExecutor](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Application/Combat/AttackDeliveryExecutor.cs)
- [x] **Cohesion.** Have the existing factory expose a typed conversion for defense per adjacent ally, shield amount per ally, radius and reset interval. Use it from `BuildDefinition(TraitSpec)` and `CohesionDefenseBonus`. Preserve null/wrong-type validation, profile-read tracking, checked arithmetic and the caller’s projected character list. Compare different ranks, an ally entering/leaving/dying, and overlapping shield sources including spend and reset. [CohesionTraitDefinitionFactory](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Application/Combat/Traits/CohesionTraitFactories.cs) · [CombatEffectiveStatsCalculator](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Application/Combat/CombatEffectiveStatsCalculator.cs) · [TraitPresenceReconciler](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Application/Combat/TraitPresenceReconciler.cs)

**Exit evidence.** Show the two equivalence results independently and the resulting call sites. The first task changes attack-completion ownership. The second changes definition construction. Their code and focused tests can be reviewed separately within this phase.

### Phase 3 execution record — 2026-11-21

**Acceleration and Hunter.** `AttackTraitScope.Finish` now deducts the smaller of the captured and currently held amounts, emits `StatusConsumed` followed by the before/after trait state with the same damage origin, and reports first completion even when it spends zero. `AttackDeliveryExecutor` finishes the started scope at the existing observation point and then reconciles Hunter only for an outermost, nonterminal completion. Per-hit scope copies remain calculation-only. Changing consumption evidence now requires editing the scope alone. The executor owns its order relative to Hunter and Intimidation.

With 6 captured and 3 or 8 available at completion, the actor spent 3 or 6 and retained 0 or 2. Neither a nested scope borrowing no attack nor a repeated finish emitted extra evidence. In the combined command, actor 1 killed marked target 2, earned +2, and selected target 3 with RNG advancing from 1 to 1015568748. Positive consumption preceded reselection. Zero consumption still allowed reselection. A victory on the same kill spent the held attack and left RNG at 1. Preview preserved the input target, held attack, Run bonus and RNG.

**Cohesion.** The registered `CohesionTraitDefinitionFactory.BuildDefinition` and projected `CombatEffectiveStatsCalculator.CohesionDefenseBonus` both use `CohesionTraitDefinitionFactory.FromSpec`. The four authored fields now map to the definition at one production site. The calculator still records the resolved profile and passes the caller's projected characters to the rule. For defense/radius pairs 3/1 and 7/2, the projected bonuses were 3 and 14. Removing a living ally through projected death reduced them to 0 and 7. The recorded profile belonged to the holder in both cases. The range, overlapping shield budgets, spend, reset and publication cases also passed.

| Phase 3 selection | Before | After |
|---|---:|---:|
| Attack completion · Core | 119/119 | 119/119 |
| Attack completion · CoreIntegration | 17/17 | 17/17 |
| Cohesion · Core | 135/135 | 135/135 |
| Cohesion · CoreIntegration | 16/16 | 16/16 |

Unity 6000.0.73f1 ran the two assemblies sequentially in the checkout. Both runs used the focused selections listed below. All four editor invocations exited 0. The before/after XML comparison found identical names and outcomes for all 287 cases, with zero skips. Seven parameterized cases were added before changing production code. The nested-scope test was then updated to assert the new first-completion return value directly. Full-assembly regression remains scheduled for Phase 4.

Local XML and editor logs are named by assembly in `C:\Temp\ProjectL-trait-phase3-before-a6105193-a984-4547-b8a7-406f3b60f5c2` and `C:\Temp\ProjectL-trait-phase3-after-f961aa9d-10a1-47d3-a50f-78bd9f0b5b22`.

## Phase 4 — Measure allocation changes and close regression

- [x] **Measure each path on entry.** Use identical before/after runtime, fixture and delegate configuration. Warm 1,000 calls and measure thread-local allocated bytes over 10,000 calls. The design recorded 20,000,072 bytes for a traitless empty status capture and 480,000 bytes for a Stationary Fire reset on stats without that trait under .NET 10.0.14. For the third path, measure 10,000 Cohesion wrapper constructions with the same resolved definition. The design records the registry comparison. Take fresh before/after measurements on the implementation revision.
- [x] **Reuse all 34 registered rules.** In `TraitRegistry.CreateDefault`, follow the existing Focus pattern for every row in the [reviewed inventory](../specs/2026-11-21-trait-status-review-design.md#3-reuse-the-registered-rule-when-constructing-an-effect-binding). Construct each concrete stateless rule once per registry and pass that same instance to its effect factory. Continue creating each effect wrapper from the definition supplied at binding and capturing the current state for its owner. [Registry wiring](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Application/Combat/Traits/TraitRegistry.cs#L146) · [Binding site](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Application/Combat/CombatCommandEffects.cs#L151)
- [x] **Verify coverage and isolation.** Compare the 34 named rows before and after. Phase 4 requires 34/34 to use their registered rule, zero duplicate rule constructions inside those factories, and unchanged trait key/type validation. Alternate previews for two owners of the same trait with different resolved ranks and current values. Execute a command and check the correct owner's values and ordered activations against the pre-change baseline. Record the Cohesion allocation comparison separately from the behavior results.
- [x] **Empty status capture.** After argument validation, return a shared immutable empty result only when status entries and trait snapshots are empty and derived Cohesion defense is zero. Verify nonempty and derived-only Acceleration, Rampage and Cohesion reads, the Phase 1 zero-grant cases and stable row order. Keep the existing View cache. [StatusEffectReadModel](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Application/Combat/StatusEffectReadModel.cs) · [View cache](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/ViewSystem/Combat/Presentation/Effects/CombatStatusEffectSource.cs)
- [x] **Stationary Fire reset.** Inspect the existing span. Return the input stats when no moved flag needs clearing, and keep the existing rebuild on a real own-turn reset. Check movement undo and unchanged neighboring trait values. Record before/after bytes per call for each optimization. Use Unity profiler data from the same populated fight for any frame-time claim. [StationaryFireTraitRule](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Domain/Traits/Rules/StationaryFireTraitRule.cs)
- [x] **Final Core regression.** Run both complete assemblies sequentially. Compare failures, skips and selection against the pre-edit checkout and the available Phase 1 reports. Report XML and log locations, 34/34 coverage, owner-isolation results, focused results and allocation deltas.
- [ ] **Overall acceptance.** Record the View owner's Phase 2 HUD and combat playback confirmation.

### Phase 4 execution record — 2026-11-21

The registry constructs each of the 34 reviewed stateless rules once and passes that instance to its effect factory. The source audit found zero rule constructions inside those factories and identical key/type validation and registration order. The managed audit found 0/34 shared instances before and 34/34 after. For marker wrappers that only validate the constructor argument, the source audit verifies the argument and the managed audit verifies its captured reference. The definition and owner-state snapshot still enter through the existing binding path. [Binding site](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Application/Combat/CombatCommandEffects.cs#L151)

The empty status result is shared only for empty stored entries, empty trait snapshots and zero derived Cohesion defense. Stationary Fire returns the input stats when the moved flag needs no clearing. A real reset uses the existing rebuild, and an invalid default snapshot still raises `ArgumentNullException` for `category`. The two local paths depend on the published status facts and trait snapshots. Their regression coverage includes derived-only reads, zero attack grants, row order, own-turn reset and movement undo with neighboring traits.

#### Managed allocations

Both runs used the same typed-delegate probe on .NET 10.0.12 x64 with tiered compilation disabled, the same fixture and 1,000 warm-up calls before each 10,000-call thread-local measurement. The Cohesion measurement uses one resolved definition and a previously constructed registry. These figures measure managed allocations for the named calls.

| Path | Before / after, bytes per 10,000 calls | Before / after, bytes per call |
|---|---:|---:|
| Empty status capture | 19,680,000 / 0 | 1,968 / 0 |
| Stationary Fire reset without the trait | 480,000 / 0 | 48 / 0 |
| Cohesion effect wrapper construction | 560,000 / 320,000 | 56 / 32 |

#### Owner isolation and regression

The rank-1 and rank-2 Rampage holders started with kill bonuses 2 and 7. Four previews alternated between them and returned damage 46 and 48 against their surviving targets in both implementations. Executing the rank-1 holder's command left the survivor at 54 HP, raised that owner's kill bonus to 16 and emitted its ordered `AttackGranted` magnitudes 8 then 6. The rank-2 holder's facts, including its kill bonus of 7, matched its input.

The pre-edit checkout was `a484a74891dcda2c128af291866ba9768e949d06` with the Phase 1–3 and other existing worktree changes. Both full assemblies ran sequentially in Unity 6000.0.73f1 with AppData access. The XML comparison found zero removed or changed cases, six added Core passes and the same skip reasons. All 6,727 cases from the Phase 1 Core reference and all 18 cases from the Phase 1 focused CoreIntegration reference retained their results. Phase 1's full checkout reports were unavailable because compilation stopped before discovery.

| Assembly | Run | Selected | Passed | Failed | Skipped | Unity exit |
|---|---|---:|---:|---:|---:|---:|
| Core | Before | 6,734 | 6,720 | 0 | 14 | 0 |
| Core | After | 6,740 | 6,726 | 0 | 14 | 0 |
| CoreIntegration | Before | 1,421 | 1,411 | 1 | 9 | 2 |
| CoreIntegration | After | 1,421 | 1,411 | 1 | 9 | 2 |

The same CoreIntegration failure and message appeared in both runs. `ProjectL.Tests.CoreIntegration.SoulEaterAuthoringTests.RegistrationPreservesGravekeeperAndGrantsAcquisitionOnlyThroughRoster` expects the starting loadout to exclude `Unit_SoulEater`, which the current production loadout includes. The earlier terrain review recorded the same authoring failure. [Earlier baseline](2026-11-19-chapter-2-terrain-core-plan.md#final-cross-phase-code-review)

| Focused results extracted from the final full XML | Core | CoreIntegration |
|---|---:|---:|
| Definition, binding and ordered activation | 76/76 | 6/6 |
| Status reads, Stationary Fire and movement undo | 77/77 | 16/16 |
| Reserve cleanup and shield behavior | 68/68 | 20/20 |

The pre-edit focused run reproduced three failures for empty-result sharing and unchanged Stationary Fire snapshots. It passed the derived-only and two-owner controls. Independent review identified the default-stats validation regression in the first candidate. The managed check reproduced it, and the final code and new Unity assertion preserved the original exception. The final run passed all six added cases.

Evidence root is `C:/Temp/ProjectL-trait-phase4-5844b114367245fc91cd2729b417de57`. The `baseline-full`, `red-controls` and `accepted-full` folders contain assembly-named XML, logs and exit codes. The root also contains `xml-comparison.txt`, `managed-before.txt`, `managed-after.txt`, `registry-source-audit.tsv` and `registry-runtime-comparison.tsv`.

Phase 2 HUD refresh and combat playback confirmation remain pending.

## Focused Core verification

Use the row for the task being changed. Extend existing Core fixtures when their assertions miss a specified case. Follow project test ownership rules before modifying another contributor’s failing test. Run the full assemblies at the start and finish even when an edit is local.

| Changed behavior | `ProjectL.Tests.Core` | `ProjectL.Tests.CoreIntegration` |
|---|---|---|
| 1 · Landed contacts | IntimidationAttackTests, BossRoarTests, ThornHeartReflectionCommandTests, SacrificeTraitTests, LavaCannonTraitTests | NewTraitAttackPublicationTests |
| 1 · Reserve and attack-buff reads | ReserveReturnEffectResetTests, StatusEffectReadModelTests, TraitActivationOutcomeTests, PeriodicStatusRulesTests, BleedingTraitTests | ReserveReturnPublicationTests, PeriodicStatusPublicationTests, StatusEffectPublicationTests |
| 3 · Attack completion | TraitMovementAttackTests, HunterTraitTests, TraitActivationOutcomeTests, IntimidationAttackTests | HunterPersistenceTests, TraitActivationPublicationTests |
| 3 · Cohesion conversion | TraitDefinitionContractTests, TraitShieldTests, SacrificeTraitTests | TraitShieldPublicationTests |
| 4 · Allocation paths | StatusEffectReadModelTests, TraitMovementAttackTests, RampageTraitTests, MovementUndoLifetimeTests | StatusEffectPublicationTests, NewTraitCombinedIntegrationTests |
| 4 · All 34 registry bindings | TraitDefinitionContractTests, EnemyPreviewPreparationTests and existing trait-specific binding cases | TraitActivationPublicationTests |

Launch Unity 6000.0.73f1 through the approved AppData-enabled path. From the repository root, the example selects the Phase 1 contact fixtures. For a full assembly, leave the filter empty. Check the exit code, XML, actual selection and assertions. A missing XML, setup failure or zero selected cases leaves the check unverified.

```powershell
$traitAssembly = 'ProjectL.Tests.Core'
$traitFilter = 'IntimidationAttackTests;BossRoarTests;ThornHeartReflectionCommandTests;SacrificeTraitTests;LavaCannonTraitTests'
$traitEditor = 'D:/Program Files/Unity/Hub/Editor/6000.0.73f1/Editor/Unity.exe'
$traitDir = Join-Path ([IO.Path]::GetTempPath()) ('ProjectL-trait-review-' + [guid]::NewGuid())
[void][IO.Directory]::CreateDirectory($traitDir)
$traitXml = Join-Path $traitDir 'results.xml'
$traitLog = Join-Path $traitDir 'editor.log'
$traitArgs = '-batchmode -nographics -runTests -testPlatform EditMode -projectPath "' +
    (Get-Location).Path + '" -assemblyNames "' + $traitAssembly + '"'
if ($traitFilter) { $traitArgs += ' -testFilter "' + $traitFilter + '"' }
$traitArgs += ' -testResults "' + $traitXml + '" -logFile "' + $traitLog + '"'
$traitRun = Start-Process -FilePath $traitEditor -ArgumentList $traitArgs -WindowStyle Hidden -Wait -PassThru
if (!(Test-Path -LiteralPath $traitXml)) { throw "Missing result XML. Inspect $traitLog" }
$traitResult = ([xml](Get-Content -Raw -LiteralPath $traitXml)).'test-run'
$traitResult | Select-Object result,total,passed,failed,skipped
$traitResult.SelectNodes('.//test-case[@result="Failed"]') | ForEach-Object {
    [pscustomobject]@{ Name = $_.fullname; Message = $_.failure.message.InnerText }
}
Write-Output "Exit $($traitRun.ExitCode) | XML $traitXml | Log $traitLog"
```

## Deferred and conditional work

- **Armor Breaker.** Preserve the current compatibility write. The design probe found different ordered facts for Bind + Fire at both 0% and 25%, even when the legacy projections agreed. Any revision must preserve ordered evidence for direct hits, Kill Chain, Sacrifice simulation, replay and movement undo, or obtain a separate decision on that contract.
- **Optional visibility.** Steadfast Will immunity, Stationary Fire readiness, Defense Override and Barrier Charge remain product decisions. If a row is selected, plan its Core read, View formatter and visual registration together. An exact Stationary Fire percentage also needs the resolved definition value in its published snapshot. No existing ownership or visibility policy changes as part of the four phases.
