# Chapter 2 Tail Boss — Phased Implementation Plan

> **For agentic workers:** Use `superpowers:executing-plans` for authorized implementation. Implement one Phase at a time, verify it, and stop for review. Repository instructions override skill defaults. Do not commit or push.

**Goal:** Implement Chapter 2's stationary tail boss through a dedicated pattern while preserving Framework contracts, Buffer ownership, and existing combat settlement.

**Architecture:** One boss character owns HP, defense, statuses, death, and rewards. A dedicated immutable pattern state controls the Terrain Shatter warning and execution, tail exposure, retraction, and sweep reservations. Existing combat transitions and Buffer transactions publish all changes.

**Tech stack:** Unity 6000.0.73f1, existing C# Core/Systems assemblies, existing authoring and Buffer infrastructure. No new package or Framework service.

**Specification:** The Chapter 2 design approved in the originating conversation, summarized below. No separate design file has been saved. This plan incorporates the subsequent feature-change-locality review and the user's request to apply its three findings and change-scenario table.

**Status:** Core phases 0–7 complete on November 18, 2026. See the [integration map and baseline](2026-11-18-chapter2-tail-boss-phase-0-baseline.md), [final audit and verification](#phase-7-audit-against-the-delivered-code), and [View activation checklist](../handoffs/2026-11-18-chapter2-tail-boss-presentation-contract.md#unity-acceptance-checklist). Production activation is pending.

## 1. Approved behavior and global constraints

### Encounter rules

- Use a dedicated boss pattern, not separate traits or ordinary Utility/legacy AI action selection. Ordinary enemies retain their existing AI; Chapter 1 roar remains unchanged.
- The body is stationary and occupies 3×3 cells. Disable voluntary movement and basic attacks; grant forced-movement immunity and immunity to all `Debuff`-classified statuses. Buffs remain valid.
- Body and tail share one HP owner. Each can receive one contact per attack delivery; multiple body cells do not multiply hits. Existing multi-hit/extra-attack frequency remains unchanged.
- Tail hits use the owner's defense, immunity, and existing effect-frequency rules. Effects defined once per attack/owner remain once; effects defined per delivered hit retain that frequency.
- A Thorn Bomb attached by hitting the exposed tail detonates at that tail cell while exposed. After retraction it detonates at the boss's body anchor. The user confirmed this interaction during Phase 7.
- Pattern damage uses existing defense, shields, modifiers, and damage reactions. Only Terrain Shatter center damage and tail sweep damage are eligible to trigger Thorn Heart reflection. Surrounding fire is one-time damage and applies no Fire status.
- Combat alternates player and enemy turns continuously. There is no day/night reset.
- The first player turn starts with a warning. At the first enemy turn start, Terrain Shatter executes and exposes the tail if it succeeds. The second player turn preserves any exposure. At the second enemy turn start, retract any exposed tail and execute one pending sweep. The next player turn starts a new warning.
- If the locked center becomes ineligible before Terrain Shatter, cancel the entire pattern and keep the existing turn cycle. This includes walls, structures, moving platforms, solid gimmick occupancy, and a cliff that already opened at the center. Any pending sweep still resolves at the second enemy turn start.
- HP crossing 80%, 50%, 30%, or 10% of configured maximum HP consumes that threshold once. Multiple crossings merge into one pending sweep. Recovery does not restore consumed thresholds.
- Body/tail death or battle completion cancels later pattern work. Preserve existing outcome precedence and completion transactions.
- Deleted cells become ordinary cliffs. Existing filling rules remain available. Filling does not retract the tail; the exposed tail blocks landing, placement, summoning, and forced entry until retracted.
- Gameplay always selects Terrain Shatter centers automatically. Controlled positions belong in test fixtures.

### Initial configuration

| Setting | Initial value |
|---|---|
| Board | 15×15 |
| Body | Top-center 3×3; Core cells `x=6..8, y=12..14`, center `(7,13)` |
| HP / physical defense | 1000 / 0; defense 0 is the design's prototype default |
| Terrain Shatter center / surrounding fire / sweep base damage | 10 / 5 / 8 |
| Sweep radius / push distance | 6 / 2 |
| HP thresholds | 80%, 50%, 30%, 10% |
| Friendly fire | Disabled |
| Forbidden center rows | Display row 8 and bottom three rows: Core `y=7` and `y=0..2` |
| Automatic score | Center player unit: 4; each surrounding player unit: 1 |
| Equal-score order | Descending Core Y, then ascending X |

All combat values remain authorable. Convert simulator top-origin rows at authoring time. Center restrictions do not clip surrounding attack cells or restrict otherwise valid landing cells. Clip attacks only at board boundaries.

### Project constraints

- Preserve existing Core paths, Framework registration, Job scheduling, and transactional Buffer ownership.
- Implementation documents are English; code comments and XML documentation are Korean.
- New C# files require `.meta` files. Preserve existing asset GUIDs.
- Do not introduce independent tail HP, duplicate terrain state, View-owned pattern state, a second damage/evidence system, or per-pattern schedulers.
- General movable multi-cell units are outside scope. Do not activate special behavior solely from `CategoryKey.Boss`.
- View rendering, VFX, scene wiring, and View test authoring are outside this plan. Respect repository restrictions on existing test edits and combat View MSBuild.
- Core verification uses test-owned inputs, not mutable production assets. A required check that cannot run remains explicitly unverified.
- Unity verification must use the approved AppData-access execution route. Do not delete caches or upgrade Unity to address sandbox access failures.
- Stop after every Phase. No Phase grants automatic authorization for the next one. No commits or pushes.
- No production activation before Core integration and View consumption are both accepted.

## 2. Ownership and connection contracts

### 2.1 Persistent ownership

Add optional `TailBossPatternSpec` through combat-stage authoring and pure-data conversion. Bind it to the stage's designated victory-target boss at preparation and pin the definition for that battle. Body dimensions remain owned by the existing unit footprint definition.

Add optional immutable `TailBossPatternState` to `CombatCommandState` with bound boss ID, phase (`AwaitWarning`, `Warning`, `Exposed`, `Finished`), nullable locked center, consumed-threshold bitmask, pending-sweep flag, and last processed controller-turn-start sequence.

`CombatStateBuffer` remains the sole persistent pattern-state owner. HP/statuses remain on the character; cliffs/filling remain in environment facts; random progression remains in the existing environment RNG state. Calculators use transient projections. Derive tail presence from phase, locked center, and owner survival; derive body geometry from the character footprint. Never derive consumed thresholds from current HP.

The existing path remains: stage definition → battle preparation → input assembly → pure calculation → transition/evidence validation → existing Buffer transaction → View consumption.

### 2.2 Health observation and pattern execution order — review finding 1

**Owner:** `TailBossPatternCalculator` owns threshold consumption, reservations, phase progression, and cancellation. Existing combat coordinators own when that policy is invoked; other damage features do not implement boss thresholds.

**Inputs/outputs:** The policy consumes the current projected boss/pattern facts and the ordered health executions produced by preceding settlement. It returns pattern-state changes and their evidence within the same combat transition; it never publishes directly to Buffer.

The required sequence is:

1. Complete existing turn-start effects, their reactions/deaths, and reinforcement settlement in their current order.
2. Apply boss health observation and terminal cleanup for those settled executions to the projected pattern state.
3. Only then decide the boss action at this turn-start boundary.
4. Within a pattern, settle preceding damage/reactions/deaths and observe their boss health effects before deciding whether a later pattern step may run.
5. Finalize any remaining observation before transition publication. This final pass is a completeness check, not the only observation point.

For example, a turn-start thorn-bomb explosion crossing a threshold while the tail is exposed must reserve the sweep before that same enemy-start retraction decision. Observing only after the entire turn-start transition is complete is too late.

Observe actual ordered health executions, not only initial/final HP: a crossing followed by recovery must still consume the threshold. Composition must not process the same execution occurrence twice or restore an already consumed reservation. Any observation bookkeeping belongs to the transient calculation; do not create another persistent HP/event store.

Consume the current pending reservation before executing its sweep. New crossings produced by sweep reactions can reserve a later cycle. A terminal result cancels further work; rejected commands and preview queries publish no pattern mutations.

**Boundary benefit:** A future pattern-timing change requires the boss transition rules and this settlement contract, rather than the internal implementation of thorn bombs, every damage source, or every reaction feature. Initial integration must still inspect and verify those actual paths.

### 2.3 Attack contact boundary — review finding 2

**Boss responsibility:** Provide currently attackable part identities and their actual spatial facts. The boss pattern alone decides whether the tail is exposed, reserved, or retracted.

**Shared attack responsibility:** Consume contact identity, contact geometry, and HP-owner identity. Shared selection/delivery code must not interpret boss phases, HP thresholds, or tail-retraction conditions.

- Carry owner ID plus part identity through selection, direct/splash roles, delivery, piercing, follow-ups, previews, results, and evidence.
- Deduplicate body cells per delivery; the tail is a distinct contact. Use part geometry for range, walls, splash, piercing, and spatial protection checks, while using owner state for HP, defense, statuses, immunity, and rewards.
- Preserve direct/piercing delivery order. Equivalent-role ties resolve Body before Tail.
- Preserve each existing effect's frequency key. Separate contacts do not automatically double an attack-per-owner item/trait effect.
- Stop damaging a dead owner and settle one death/kill/reward. A follow-up must not silently replace a missing tail with the body.
- Tail occupancy is derived from the same exposed-part state. A tail is not an independent roster character or HP store.

Current EntityId-only role validation and piercing deduplication genuinely require shared-contract changes. That breadth is necessary for the approved gameplay; it is not automatically harmful coupling. Do not add a general part framework, registration system, or new interface hierarchy merely to make the change appear isolated.

**Boundary benefit:** Changing tail exposure conditions should affect pattern state/geometry and its relevant tests, not require phase-specific branches in splash, piercing, or item-effect implementations.

### 2.4 Calculation versus publication validation — review finding 3

**Calculation responsibility:** Select targets, calculate damage and movement, advance pattern state, and produce real execution/event evidence using existing settlement owners.

**Validation responsibility:** Before store installation, verify expected-state freshness, event/step ordering, legitimate contact and health ownership, evidence membership, allowed state changes, and agreement with the proposed final state.

- When calculation and validation need the same geometric or eligibility rule, use the same pure rule function with explicit inputs: area, direction, center eligibility, or fixed-body admission.
- Do not separately reimplement boss geometry or thresholds inside Buffer validation. Do not rerun a second combat simulation to reconstruct missing evidence.
- Sharing rules does not make producer output trusted. Validators must independently check evidence references, ordering, before/after values, and unsupported changes, and reject forged transitions.
- Extend `CombatChangeEvidenceReader`, health evidence validation, and existing environment validation. Do not create a second publication pipeline or weaken existing checks.
- Preserve atomicity: all affected stores prepare successfully before any install. Missing/mismatched evidence must leave stores unchanged.

**Boundary benefit:** A geometry-rule change updates its owning rule and focused checks rather than two independently maintained implementations. Evidence-contract changes still require shared publication regressions.

## 3. Representative change scenarios and expected locality

These are design targets, not demonstrated implementation improvements. Reassess them against the actual diff and test results at each affected Phase.

| Change scenario | Burden if the boundary is left implicit | Intended modification scope | Required understanding after the change | Required verification and its reason |
|---|---|---|---|---|
| Change Terrain Shatter damage values | Values/formulas can drift between pattern execution, authoring, and validation | Pattern configuration. A change to damage semantics also touches the shared damage rule. | Configured base damage and the existing defense/shield/damage contract | Configuration conversion, defense/shield outcomes, and health evidence |
| Change tail exposure/retraction timing | Implementer must rediscover when every damage source/reaction becomes visible to scheduling and occupancy | Pattern transitions and their state evidence; geometry/occupancy outputs follow that state | Turn-start settlement, health observation, cancellation, and contact/occupancy lifetime contracts | Cycle, same-boundary crossing, recovery, death, and attacks/occupancy before and after retraction; unrelated AI scoring internals need not change |
| Change body/tail duplicate-hit behavior | Role validation, piercing, effects, and results can each encode their own notion of target identity | Shared contact/delivery contracts and their affected consumers | Contact versus HP owner, role/piercing order, effect-frequency keys, and health evidence | Ordinary attacks plus body/tail, splash, piercing, multi-hit, effects, and rewards; this breadth follows the intentionally changed shared contract |

This table does not replace or reduce mandatory Core/CoreIntegration checks. Class/file counts are not success metrics. Normal assembly changes for new configuration or dependencies are allowed; existing coordinators may legitimately orchestrate execution. Keep boss rules out of assembly code without inventing per-feature Bootstrap/Factory/Job layers.

## 4. Review focus

| Risk | Required coverage |
|---|---|
| Tail is primary while body receives splash damage | Phase 2: part-aware selection, delivery, preview, and evidence |
| HP crosses and recovers within one command, or crosses immediately before retraction | Phases 3 and 6: ordered health observation before the next pattern decision |
| Landing becomes unavailable after warning | Phase 4: execution-time candidates and fall |
| A wall or structure blocks the locked center after warning | Phases 3–4 and 6: cancel Terrain Shatter before its effects and keep the turn cycle and sweep timing |
| Reflected damage kills the boss during its pattern | Phases 4–5: verify eligibility for center damage and sweep, exclusion of surrounding fire, terminal cancellation, and outcome precedence |
| A filled tail cell becomes occupied before retraction | Phases 2 and 6: shared occupancy rules and read-model consistency |

## 5. Phase 0 — Baseline and integration map

**Deliverable:** A verified extension-point map and baseline validation record.

- [x] Inspect worktree changes and preserve unrelated edits.
- [x] Trace stage authoring → preparation → assembly → calculation → evidence validation → Buffer installation.
- [x] Identify multi-cell rejection points, contact deduplication, status admission/derived-status paths, and terrain filling/occupancy checks.
- [x] Map actual health-producing paths, reaction completion, and publication entry points to the observation boundaries in §2.2. Record the existing order and terminal behavior.
- [x] Identify the owners and consumers of shared pure rules versus publication checks in §2.4; do not plan unrelated refactors.
- [x] Confirm required Core/CoreIntegration fixtures and record existing failures separately.

**Owning components:** `DatabaseBattleInitializationSource`, `CombatInputAssembler`, `CombatTransitionPublisher`, `BattleTransactions`, and `CombatStateBuffer`.

**Acceptance:** No unresolved ownership or observation-order question remains. Baseline failures are recorded without unrelated repairs. If actual contracts conflict with this plan, stop and ask before changing the design.

**Completion record:** The source audit established the extension points and observation order. The Unity 6000.0.73f1 EditMode baseline at `7d67f2661` recorded 6,169 Core and 1,204 CoreIntegration passes, zero failures, and 22 ignored cases. The user resolved Thorn Heart eligibility and blocked-center cancellation. See the [Phase 0 record](2026-11-18-chapter2-tail-boss-phase-0-baseline.md#phase-0-completion).

**Stop and report.**

## 6. Phase 1 — Pattern definition, state, and Buffer foundation

**Deliverable:** Optional inactive pattern definition/state flowing through preparation and publication without changing ordinary battles.

### Task 1.1 — Immutable contracts

- [x] Add `TailBossPatternSpec` and `TailBossPatternState` as defined in §2.1.
- [x] Preserve the existing owners of footprint, HP, terrain, and RNG; do not duplicate derived tail presence.
- [x] Validate authoring values and immutable collection ownership.

### Task 1.2 — Existing boundaries

- [x] Extend battle definition/preparation, `CombatBattleFacts`, `CombatCommandState`, assembly, and `CombatStateData`.
- [x] Preserve state through copy/composition and include it in equality/freshness checks.
- [x] Add pattern-state event evidence and expected/final-state validation through existing command preparation.
- [x] Keep absent pattern configuration as the compatibility default. Do not activate an unsupported body or partial pattern.
- [x] Establish the calculation/validation responsibility split in §2.4 before adding attack-specific validators.

**Validation:** Ordinary battles are unchanged; invalid definitions/owners/initial state are rejected; composition preserves immutable state; stale or unexplained mutations fail before installation.

**Acceptance:** Complete dormant data path, no enabled production stage, and no duplicated rules in Buffer.

### Phase 1 implementation record

The optional stage definition is converted to an immutable snapshot and pinned with the battle. Preparation binds the dormant state to the living enemy victory target. Command copies and composition preserve the state. Buffer preparation rejects a stale state, a different definition instance, and a final state without matching evidence. The evidence contract accepts terminal cleanup backed by the same transition's unique, earlier outcome event. Phase 1 has no runtime producer for pattern events.

The implementation uses the current command, automatic advance, and transaction paths. The new state contains no HP, terrain, RNG, or derived tail occupancy. Configuration tuning affects authoring and definition conversion. The current validation range includes ordinary frozen snapshots, authoring and ownership, state copies, and atomic rejection of stale or forged publication.

Unity 6000.0.73f1 compiled and ran both full EditMode assemblies through the approved AppData-access path. Core passed 6,178 cases with 13 ignored. CoreIntegration passed 1,215 cases with 9 ignored. The final run had zero failures, including the duplicate-outcome regression found during independent review. The existing frozen snapshots and their expected values were preserved. Their test serializer omits the two new optional properties when absent. PlayMode and visual acceptance remain unverified.

The verified report is `C:/CodexHome/visualizations/2026/11/17/01a1eac2-4bba-7b23-b651-fddc1ad2d353/tail-boss-phase-1/EditModeVerified.xml`.

**Stop and report.**

## 7. Phase 2 — Fixed body, tail contacts, and immunity

**Deliverable:** Shared combat contracts support one stationary 3×3 owner and a separate tail contact.

### Task 2.1 — Fixed-body admission

- [x] Define one shared admission rule for the supported fixed 3×3 body; use it in preparation, profile construction, combat entry, attack validation, and affected environment checks.
- [x] Require the pattern-bound owner, valid nonoverlapping ordinary-floor footprint, and disabled voluntary/basic/forced movement.
- [x] Preserve unsupported multi-cell movement restrictions and allow other units' ordinary attacks while the boss is present.

### Task 2.2 — Contact identity and ownership

- [x] Apply §2.3 to `ResolvedAttackSelection`, `AttackTargetRoleValidation`, `DeliveredAttackHit`, piercing/follow-up consumers, previews, results, and evidence.
- [x] Make shared code compare contact identities and consume geometry rather than inspect boss phase/threshold rules.
- [x] Deduplicate body cells, preserve separate tail contact, direct/splash roles, delivery ordering, and existing effect-frequency keys.
- [x] Keep death/kill/rewards on the owner once; reject silent missing-tail substitution.

### Task 2.3 — Immunity and occupancy

- [x] Extend immutable unit capabilities with debuff immunity, default false.
- [x] Apply one admission policy to directly applied and derived debuffs, including taunt; preserve buffs and existing forced-movement immunity.
- [x] Derive tail blockers from exposed-part facts for landing, placement, summoning, and forced entry.
- [x] Permit cliff filling during exposure without removing the blocker before retraction.

**Validation:** Body deduplication; body-plus-tail contacts; tail-primary/body-splash; piercing and multi-hit; spatial protection; shields and owner-scoped effects; single death/rewards; all debuff paths and valid buffs; filled-tail-cell blocking; rejection of forged part/owner evidence. Include ordinary single-cell attack regressions.

**Acceptance:** Fixed-body and synthetic exposed-tail fixtures pass without scheduling activation. Shared attacks have no knowledge of exposure timing or HP thresholds.

### Phase 2 implementation record

Battle preparation admits the full 3×3 footprint only for the designated pattern owner on unoccupied ordinary floor. The unit definition supplies the four required capabilities. Combat entry and attack queries use the same admission rule. Both enemy controllers can still select other enemies to act.

Selection and delivery now distinguish a contact by its owner and body part. The hit ledger retains one health row per actual recipient. Tail-primary/body-splash, piercing and bent Magic Bullet paths preserve their contact geometry and order through preview and resolution. A lethal first hit ends further delivery to that owner. The existing reward settlement records one kill. Pull continuation retains the selected part.

The shared status classification gates direct and derived debuffs. Occupancy queries read the exposed tail from pattern state and the living owner. Filling the underlying cliff changes the terrain independently. Publication checks intermediate entries as well as final occupancy. Health evidence binds delivered contacts to their owner, part and index, including instant defeat. The bound boss's debuff immunity is checked even if a submitted command substitutes ordinary unit profiles.

Changing exposure now changes the geometry supplied to attack and occupancy consumers. Changing hit frequency still requires reviewing the shared delivery, owner-level effects and settlement. Phase 2 exercises synthetic exposure. Warning, retraction and sweep scheduling remain in later phases.

Unity 6000.0.73f1 compiled the project and ran both complete EditMode assemblies on November 18, 2026. Core passed 6,245 cases with 13 ignored. CoreIntegration passed 1,216 with 9 ignored. There were zero failures. Coverage includes tail-primary splash and shield consumption, one kill reward, ordinary attacks and both AI paths, spatial protection, exposed-cell filling and entry, rejection of forged instant-defeat contacts, projectile impact geometry, and atomic rejection of a debuff submitted with substituted profiles. PlayMode and View rendering were outside this verification.

Local NUnit report: `C:/CodexHome/visualizations/2026/11/17/01a1eaec-1779-76e0-9c11-c91d5401df16/Phase2Verified.xml`.

**Stop and report.**

## 8. Phase 3 — Turn sequence, HP reservations, and cancellation

**Deliverable:** Deterministic scheduling and health observation, tested before runtime activation.

### Task 3.1 — Pattern transitions

- [x] Add `TailBossPatternCalculator` with the cycle in §1 and ownership in §2.2.
- [x] Use controller-turn-start sequence for duplicate prevention. Preserve the cycle when no center is selected or a wall or structure blocks the locked center at execution. Keep pending sweeps on the normal second enemy turn start.
- [x] Keep scheduling independently testable; defer live integration until both attacks are complete.

### Task 3.2 — Ordered health observation

- [x] Consume actual ordered health executions using configured maximum HP and integer-safe threshold comparisons.
- [x] Persist consumed thresholds through recovery; merge additional crossings into one reservation.
- [x] Define composition-safe observation so the same execution is not applied twice and already consumed reservations are not restored.
- [x] Make observation callable before pattern decisions and after relevant sub-step settlement; final publication observation alone is insufficient.
- [x] Consume the current reservation before sweep execution; allow reaction-generated crossings to reserve a later cycle.
- [x] Cancel exposure and subsequent actions on owner death or battle completion.

**Validation:** Duplicate boundaries; `85% → 45%` consumes 80/50 and reserves once; crossing then recovery; crossings while pending; crossing before same-boundary retraction; crossing during sweep reactions; no double observation after composition; death via either part or reactions. Verify rejected/preview work cannot publish state.

**Acceptance:** Rules and observation ordering are complete with no placeholder damage handler exposed to gameplay.

### Phase 3 implementation record

The detached calculator observes settled health steps in event order, then by each occurrence's evidence ordinal. Thresholds use the authored unit maximum HP with integer-safe comparisons. The consumed mask persists across recovery. One transient set of step references prevents reobservation when child results are merged. A rejected composition preserves the calculator for a valid retry.

The calculator produces decisions for warning, Terrain Shatter, retraction, and sweep. Missing or blocked centers preserve the scheduled cycle. A sweep clears the reservation before its reactions can create another one. Exposure requires a new unsupported cliff confirmed by the Terrain Shatter settlement from the projected turn-start state. Owner death or a terminal outcome clears exposure and the pending sweep before later actions.

Only the detached calculation and its test fixtures changed in this phase. The existing publication validator continues to gate nonterminal pattern evidence while damage and runtime integration are pending. The tests use ordered health executions, a synthetic cliff settlement, and actual lethal attacks against each contact part. The Phase 2 attack, occupancy, and damage paths supply the facts without acquiring pattern timing or threshold logic.

Unity 6000.0.73f1 compiled and ran both complete EditMode assemblies on November 18, 2026. Core passed 6,255 cases with 13 ignored. CoreIntegration passed 1,216 with 9 ignored. There were zero failures. Both independent-review regressions passed after reproducing each issue in the focused run. PlayMode and active pattern execution remain unverified.

Local NUnit report `C:/CodexHome/visualizations/2026/11/17/01a1eac2-4bba-7b23-b651-fddc1ad2d353/tail-boss-phase-3/EditModeVerified.xml`.

**Stop and report.**

## 9. Phase 4 — Warning and Terrain Shatter

**Deliverable:** A Terrain Shatter transition with valid damage, relocation, terrain, RNG, and tail evidence, plus an effect-free cancellation when the locked center is blocked.

### Task 4.1 — Warning selection

- [x] Implement the scoring and deterministic tie order in §1.
- [x] Enforce center restrictions against current terrain and occupancy; body, walls, cliffs, structures, and solid environmental occupancy cannot be centers.
- [x] Require at least one empty ordinary-floor landing cell on the outer 5×5 ring (16 cells).
- [x] Lock the center and expose separate center/fire geometry; do not retarget after player movement or consume RNG during queries.
- [x] With no candidate, preserve cycle progression without Terrain Shatter or tail exposure.

### Task 4.2 — Terrain Shatter settlement

- [x] Before snapshotting victims, recheck the locked center against the settled board. Cancel the entire pattern if it is no longer eligible under §1. Publish the scheduled progression while retaining any pending sweep. Cancellation applies no center or surrounding damage, relocation, cliff creation, tail exposure, or pattern RNG change.
- [x] Snapshot victims and apply center/fire base damage through existing modifiers, defense, shields, reactions, and `CombatDamageApplication`. Route only the center damage through the existing Thorn Heart reaction contract and preserve its trigger and evidence rules.
- [x] Finish eligible damage/deaths before central relocation, honoring the terminal boundaries in §2.2.
- [x] Recompute the ring against resulting state; exclude special terrain, structures, units, body/tail blockers, and other solid occupancy.
- [x] Use stable candidate order and the existing RNG to choose uniformly only for an actual landing selection.
- [x] Relocate directly, ignoring intermediate obstacles and knockback immunity, with no ordinary movement cost; reuse existing arrival/fall/death contracts.
- [x] Fall if no candidate remains; skip relocation for a damage-killed center victim.
- [x] Create an ordinary cliff and expose the tail after relocation. With friendly fire off, a central enemy still relocates/falls; structures block the pattern center.
- [x] Validate attack and terrain evidence through the existing publication path. The typed cliff event records either a new source or the ground it replaced. Calculation and validation share the geometry rules.

**Validation:** Verify each center invalidation after warning, including cancellation of all Terrain Shatter effects, unchanged pattern RNG, and preserved cycle. Verify center-only Thorn Heart reflection and terminal cancellation after reflected death. Cover locked warning, board clipping, damage freeing a landing, late occupancy removing all landings, central damage death, immunity bypass, enemy center with friendly fire off, deterministic seed, preview purity, ordinary cliff filling, and forged terrain/RNG/health evidence.

**Acceptance:** Terrain Shatter atomically publishes the expected damage, terrain, and tail changes when executed. Cancellation publishes the scheduled state progression only. Shared rules and independent evidence checks satisfy §2.4.

### Phase 4 implementation record

- The explicit pattern turn-start entry point composes a settled controller start, warning or damage, forced arrival or fall, and terrain exposure into one proposal. Phase 5 moves this entry point to `TailBossPatternCalculator.AfterTurnStart`. The ordinary automatic-turn coordinator takes it in Phase 6.
- `TerrainShatterGeometry` supplies center scoring and eligibility, clipped fire cells, and executable landing candidates to both calculation and publication validation. Damage capture and the settled center occupant serve different purposes. Damage uses the original snapshot, and relocation uses the occupant still at the locked center after deaths and reactions.
- The existing damage application owns defense, shields, and HP settlement. The center hit alone can trigger Thorn Heart in this pattern, including a hit fully absorbed by a shield. Each attempted hit carries its actual health loss and origin. Arrival, fall, and cliff records link the pattern to the existing environment and character changes.
- The landing ring is evaluated after damage settlement. The forced arrival reserves the locked center through environmental entry reactions. A nested Tornado throw records its separate RNG draw within the same projection. The ordinary cliff is installed after successful arrival settlement, reusing a weak or filled ground source when present. The ordinary filling rule remains available.
- The existing atomic Buffer transaction checks warning geometry, damage execution, landing selection and published position, reachable RNG progress, and cliff allocation. HP, terrain, RNG progress, and pattern state remain in their current stores.

Unity 6000.0.73f1 completed the full EditMode run on November 18, 2026. Core passed 6,276 cases with 13 skipped. CoreIntegration passed 1,221 cases with 9 skipped. Both assemblies reported zero failures. The Buffer publication fixture rejected corrupted cliff, RNG, health execution, hit, and landing proposals before installing any store.

**Stop and report.**

## 10. Phase 5 — Retraction and tail sweep

**Deliverable:** Retraction/sweep transition using existing forced-movement settlement.

- [x] Retract any exposed tail first, then execute the consumed reservation if one exists. Preserve this scheduled sweep boundary after a canceled Terrain Shatter.
- [x] Use squared Euclidean distance for the circular area and exclude the body. Walls obstruct displacement only.
- [x] Snapshot victims and directions using body-relative left/right/below/lower-left/lower-right regions before damage.
- [x] Apply eligible damage before survivor movement, with the existing Thorn Heart reaction contract for sweep damage and terminal handling from §2.2. Settle any reflected damage and resulting deaths before continuing.
- [x] Move survivors by descending squared distance, then ascending creation ID, retaining their initial directions.
- [x] Reuse stepwise forced displacement. Diagonals count as one step. Current walls, body/tail blockers, structures, units, and board edges stop movement without chain pushing.
- [x] Preserve per-cell terrain effects, falls, restored-floor behavior, and immunity. Earlier movement affects later victims. Each captured target receives one sweep hit at most.
- [x] Publish occurrence, damage, movement, and health evidence through existing contracts and shared geometry rules.

**Validation:** Walls block displacement but not damage; damage deaths free occupancy; immune survivors remain blockers; stable survivor ordering; diagonal steps; current occupancy; cliff/fill behavior; no repeated hits; no-reservation retraction; scheduled sweep after canceled Terrain Shatter; Thorn Heart reflection, reflected boss death, and single completion; new reservation from sweep reactions.

**Acceptance:** Retraction and sweep publish with complete evidence; geometry changes have one rule owner rather than separate execution/validation formulas.

### Phase 5 implementation record

- The explicit turn-start entry point settles the retraction state before creating any sweep events. It consumes the pending reservation at the scheduled boundary even after a canceled Terrain Shatter. A reaction that crosses a fresh HP threshold can reserve the next sweep.
- The sweep uses the center of the boss footprint and squared Euclidean distance. The five displacement directions follow the columns and rows of the footprint. Both calculation and evidence validation use the same geometry. The captured farthest-first and creation-ID order also makes the damage pass deterministic.
- The boss-pattern damage helper uses the existing damage, defense, shield, and Thorn Heart contracts. The sweep observes damage and death settlement before it attempts any survivor movement. The existing forced-displacement executor owns per-cell occupancy, falls, and entry effects.
- Sweep evidence ties the reservation, attempted hits, and forced steps to the same transaction. Publication checks the HP thresholds settled before retraction, the damage claim for every hit including zero loss, and the current blockers, immunity, and cliff-fall evidence for forced steps. The ordinary automatic-turn coordinator will activate this entry point in Phase 6.

Unity 6000.0.73f1 completed the full EditMode run on November 18, 2026. Core passed 6,295 cases with 13 skipped. CoreIntegration passed 1,226 cases with 9 skipped. Both assemblies reported zero failures. The integration fixture published a reserved sweep after a canceled Terrain Shatter, rejected missing retraction, hit, zero-loss claim, and push evidence without changing the stores, and published one completion for a terminal sweep. Review regressions also reject a reservation deferred past its retraction and a forced path through an unsupported cliff without a fall.

**Stop and report.**

## 11. Phase 6 — Runtime integration, authoring, and read model

**Deliverable:** Complete Core encounter in controlled fixtures, authoring, and a documented View contract.

### Task 6.1 — Completed runtime sequence

- [x] Integrate the explicit sequence in §2.2 after existing turn-start processing/reinforcements and before player input or ordinary enemy decisions.
- [x] Connect health observation at actual decision/settlement boundaries and at finalization; do not add threshold rules to individual damage features.
- [x] Preserve existing end-side gimmick order and ordinary AI behavior.
- [x] Cover accepted calculation/publication paths for health reservations and terminal cleanup, including obstacles and reaction-driven damage where applicable.
- [x] Demonstrate that a start-of-turn hit can reserve the sweep consumed by that same retraction, and that a reaction kill prevents later steps.

### Task 6.2 — Authoring and dedicated content

- [x] Connect `CombatStageData`, `CombatStageDetail`, and the database battle source to the optional pinned definition.
- [x] Prepare a dedicated Chapter 2 boss and configuration using §1. Preserve Chapter 1 and shared field assets.
- [x] Keep production activation pending View acceptance; no partial-pattern operational configuration.

### Task 6.3 — Read-only presentation contract

- [x] Expose owner/body cells, tail cell, warning center/fire cells, sweep cells/directions, pending reservation, and consumed thresholds through the existing combat Buffer read path.
- [x] Derive geometry from the same Core rules as execution. Do not add View-side rule calculations or state ownership.
- [x] Document event order, cancellation, refresh boundaries, and standard player attack input for tail cells. View never submits a boss-advance command.
- [x] Identify result consumers requiring new-event support before activation. Preserve existing event IDs; append new identifiers.

**Validation:** Complete cycles with ordinary enemies, including one canceled Terrain Shatter and the next warning on schedule. Verify existing gimmick and start-effect order, same-boundary threshold and retraction, matching read and execution geometry, pure queries, filling/exposure/retraction occupancy, and Chapter 1 and ordinary battle compatibility.

**Acceptance:** Core integration is complete, ordering is contractual rather than inferred, and View implementation remains separate.

### Phase 6 implementation record

- The existing command, automatic advance, and standalone obstacle settlement paths apply ordinary reactions, then observe the settled health executions and run the eligible tail pattern before publication. The moving-platform prelude retains its own boundary and ordinary enemies retain their decision path. The same completion transaction clears pattern state on abandonment.
- Pattern attack contacts use the existing Thorn Bomb hit notification, including zero-loss contacts. Landing reactions and newly armed legacy roars settle before cliff creation. Their forced movement respects the same transient center reservation, and the existing once-per-transition roar limit still applies.
- The production adapter and battle preparation accept the dedicated 3×3 `Unit_Chapter2TailBoss` and the standalone `Combat_Chapter2_TailBoss_Draft.asset` with the configuration in §1. The draft reuses the shared field, roster, and economy assets. Stage 2299 retains its existing combat detail pending activation review.
- The combat Buffer read model joins the bound boss's published character facts to the pattern and pinned definition. Execution, evidence validation, and presentation share the fire and sweep geometry. The [presentation contract](../handoffs/2026-11-18-chapter2-tail-boss-presentation-contract.md) records ordered events, the standard tail-cell attack input, and the View consumers required for activation.
- A timing change now touches the pattern calculator and the shared turn-settlement boundary. Verification covers automatic turns, ordinary AI, existing environment effects, threshold observation, and transactional completion. Individual damage features only supply existing health evidence. A presentation-only change uses the read contract and ordered results.

Unity 6000.0.73f1 completed the full EditMode run on November 18, 2026. Core passed 6,300 cases with 13 skipped. CoreIntegration passed 1,231 cases with 9 skipped, including all 27 `DataBaseAssetTests`. Both assemblies reported zero failures. The tests covered uninterrupted turn progression after a skipped shatter, fixed-center blockers, platform prelude order, same-boundary threshold and retraction, lethal start effects, standalone obstacle settlement, abandonment, and matching immutable presentation geometry. Reaction regressions verified the center reservation during forced movement, a zero-loss hit detonating a Thorn Bomb, and a mine-triggered roar settling before cliff creation. PlayMode and View acceptance remain pending.

**Stop and report.**

## 12. Phase 7 — Regression, evidence audit, and handoff

**Deliverable:** Reviewable Core delivery and explicit activation checklist.

- [x] Run focused checks from every Phase and required Core/CoreIntegration regressions for attacks, forced movement, terrain, health evidence, turn advancement, enemy AI, Chapter 1 roar, and battle completion.
- [x] Reject forged contacts, stale state, reused thresholds, unsupported terrain changes, and unexplained RNG/health progression; prove failed preparation leaves every store unchanged.
- [x] Verify preview purity and deterministic supported-input replay.
- [x] Include `DataBaseAssetTests` for authored asset changes.
- [x] Audit §2.2 observation completeness/order, §2.3 shared-code knowledge limits, and §2.4 calculation/validation separation.
- [x] Reassess the three scenarios in §3 against the actual diff: record modification, understanding, and verification scope, necessary dependencies, and any remaining avoidable coupling.
- [x] Review SSOT, SOLID, Framework contracts, and registration/lifetime responsibilities without using file/interface counts as proof of improvement.
- [x] Prepare the View handoff with fields, ordered events, warning/tail behavior, cancellation, and user Unity checks.
- [x] Record passed, failed, blocked, and unverified checks separately. Preserve unrelated failures rather than masking them.

**Acceptance:** No unresolved failure introduced by this feature remains in required verification. Expected locality improvements are claimed only where actual inspection/verification supports them.

**Activation condition:** Production connection is a separate reviewed action after View consumes and displays warnings, tail contacts, attacks, cancellation, and completion. Core tests alone do not establish visual or PlayMode acceptance.

### Phase 7 audit against the delivered code

| Change scenario | Modification and understanding scope found in the implementation | Necessary verification |
|---|---|---|
| Tune pattern damage | Change the stage's authored center, fire or sweep value. The adapter builds the immutable `TailBossPatternSpec`. Both executors send the configured value through `TailBossPatternDamage` and existing combat damage settlement. Changing a number requires no edits to an attack formula, Job or View consumer. Changing reflection eligibility does require understanding the hit and reaction sequence. | Check authored conversion, defense, shields and eligibility for reflection. CoreIntegration checks the draft's actual values separately from test-owned combat fixtures. |
| Change exposure or retraction timing | The turn coordinator settles existing effects and reactions first. `TailBossPatternCalculator` advances the phase and consumes threshold reservations. A timing change also needs matching publication checks and event-order expectations. Attack selection and occupancy ask for the currently exposed cell. The presentation snapshot derives its geometry from the same rules. | Verify same-turn crossings, recovery, cancellation, death and abandonment. Exercise targeting and landing on both sides of the timing boundary, including a filled cliff. Run ordinary enemy and Chapter 1 regressions because the coordinator is shared. |
| Change hit multiplicity | Shared selection, piercing and delivery now distinguish owner and part. Result contacts retain their part, cells and delivery index while HP and rewards remain owner-scoped. A change in multiplicity still requires inspecting follow-ups, redirection, effect-frequency keys and the corresponding evidence. Target selection alone cannot change that behavior safely. | Verify tail-primary/body-splash, ordered piercing, ordinary multi-hit, shields, spatial protection, preview parity, one death and one reward. Reject a result that relabels a genuine damage occurrence. |

The Framework registration and Job lifecycle remain on the existing combat path. The pinned definition supplies rules, the combat Buffer owns pattern state, character storage owns HP and statuses, and the environment owns terrain and RNG. Under FW-004, `BattleTransactions.Apply` prepares affected stores and validates the query revision before installation. `MovementProjection` and the pattern calculator hold temporary settlement data. The evidence validators inspect the ordered proposal using shared geometry and threshold arithmetic. They must still understand when those rules apply, particularly which health steps precede retraction. These are source-inspection findings. No editing-time or runtime performance improvement was measured.

One remaining maintenance cost is visible in `TerrainShatterEvidenceValidator.SupportsPatternChange`. It checks general turn, threshold and terminal transitions as well as shatter-specific transitions. A future change to the cycle must review that method and `TailSweepEvidenceValidator.ValidateRetraction` together. The independent check against actual health executions is necessary. The location of the general transition checks inside the shatter validator is incidental.

The final audit added an independent replay through the normal command, preview and automatic-advance services. One run requested a tail attack preview and the other did not. The test compares each result's ordered event kinds, warning centers, landing choice and RNG, sweep hits and paths, and the next cycle's reservation, health and positions. Adversarial publication cases use a snapshot of all affected stores before rejection, then publish the genuine proposal from the same source state.

| Review finding | Correction and regression |
|---|---|
| A substituted maximum HP could create or suppress a reservation. Removing the start event or moving retraction ahead of start damage could skip the scheduled action. | Preparation retains the bound unit definition. Publication checks its configured maximum, matches the start event to the actual turn boundary, and enforces the retraction boundary. Tests cover both directions of maximum-HP substitution and reuse of a spent crossing. |
| A missing landing, an unexplained RNG change or unrelated weak-ground progress could leave apparently consistent final positions. | Shatter checks the settled center occupant's relocation or fall even with one candidate. Pattern turn-start validation follows declared draws, including target selection and tornado reactions. Ground changes require matching evidence on pattern transitions. |
| An empty zero-loss claim could replace a real pattern hit. A sweep reflection could be moved after the first push. | The existing damage application records each actual pattern attempt, including configured zero and full absorption. Validators match its occurrence, recipient, origin and base damage, and check reflection order across the transition. |
| Ordinary rockfall could collapse the living boss's footprint to its anchor. Some attack consumers lost the struck part. | Stationary damage preserves all nine cells. Impact Bolt uses actual struck geometry. Recipient HP remains shared while contacts carry their own damage details. Tail-attached Thorn Bombs identify their original exposure and fall back to the body anchor after it ends. |

**Final verification, November 18, 2026.** Unity 6000.0.73f1 compiled the working tree based on `7d67f2661` and exited with code 0. The full EditMode run discovered 7,582 tests. Core passed 6,315 with 13 ignored. CoreIntegration passed 1,245 with 9 ignored, including all 27 `DataBaseAssetTests`. Total: 7,560 passed, zero failed, 22 explicitly ignored. The final run includes the repaired ordinary attack snapshot and resumption cases, the supported-input replay, and all three original-exposure, retraction and later-exposure bomb cases.

No required Core check is blocked. The draft database test verifies the 15×15 board, configured boss, and existing stage 2299 binding. View integration, scene playback, visual acceptance, and production activation remain open. The FMOD scan catalog and dynamic TMP atlas changed during Unity execution and were restored to their pre-run contents.

Local NUnit report: `C:/CodexHome/visualizations/2026/11/17/01a1eaec-1779-76e0-9c11-c91d5401df16/Phase7Verified.xml`.

**Stop and report.**

## 13. Phase report and evidence levels

Each Phase report states:

1. The delivered behavior and affected contracts.
2. Checks actually run and their results; explicitly mark compilation or Unity playback unverified when not performed.
3. Any unrelated files/behavior touched and why.
4. The representative change, cause of scope expansion, necessary versus avoidable dependencies, minimal adjustment, and expected/observed before-and-after scope.
5. Remaining risks, next Phase, and prerequisites.

Distinguish **design expectation**, **code inspection**, **execution verified**, and **unverified**. A Phase is not complete solely because code exists. Necessary investigations and mandatory integration/regression checks are not waived by a locality claim.

## References and review basis

- User-provided pattern: `C:/Users/권천명/Downloads/message.txt` and `C:/Users/권천명/Downloads/tail-boss-simulator (4).html`. These describe pattern behavior; later user decisions in §1 take precedence.
- Review criteria: `D:/My_ProjectWork/학교 관련 문서/졸업작품_프로젝트L/2학기 내용/AI 관련 문서/feature-change-locality-guidelines.md`, particularly §§2–6. The guideline does not itself authorize implementation.
- Existing project contracts: `Assets/ProjectL/Script/Systems/Documentation/framework-programmer-guide.md` and `framework-architecture.md` (repository-relative references for the implementer).
- Code inspected during design/review: existing turn-start settlement, command/obstacle finalization, EntityId-based attack role/piercing checks, and Buffer command preparation. No execution evidence was produced during document preparation; Phase 0 must verify the implementation baseline again.
