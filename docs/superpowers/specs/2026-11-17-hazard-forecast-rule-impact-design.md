# D2 — Hazard Forecast Impact Supplied per Gimmick Rule (Core Design)

- Date: 2026-11-17
- Status: **Implemented and verified on 2026-11-17.** See the [execution record](#12-execution-record) and [D2 plan](../plans/2026-11-17-hazard-forecast-rule-impact-plan.md).
- Origin: [code review D2](2026-11-17-shortest-move-meteor-chain-code-review.md#d2--forecast-impact-supplied-per-rule) (finding F5). The review recommended option B. This design re-evaluates the options and recommends A (section 4).
- Gate: the [new gimmicks plan](../plans/2026-11-17-new-stage-gimmicks-core-implementation-plan.md) requires an approved D2 design before Phase 4 (Lava Eruption).
- Criteria: [feature-change locality guideline](<C:/Users/hyeon2-400/Downloads/feature-change-locality-guidelines.md>), SSOT, SOLID, JMH Framework contracts, change impact, and the user's preference for the correct structure over compatibility layers.
- Confirmation level: the "current" behavior in the design sections describes the pre-D2 code by **source inspection**. Section 12 records the executed checks.

## 1. Purpose and hard constraints

The enemy AI's hazard forecast (`StageHazardForecast`) is built from facts that each gimmick rule enumerates. The shared evaluator loop then interprets those facts with per-gimmick branches. D2 moves every gimmick-specific meaning into the gimmick's own rule. The evaluator keeps only the gimmick-independent accumulation rules.

Hard constraints:

1. **Identical AI behavior.** Every `HazardExposure`, `EntryGaps`, `CanDesignateAt` answer, and enemy decision stays the same for every valid input, and every input that throws today still throws. Section 6 lists the only intended differences. None of them changes an exposure or a decision.
2. Forecasts never advance the live RNG and never mutate input.
3. No gameplay rule changes. The forecast is a read-only AI estimate and is used only by enemy AI. View does not read it (verified: no `HazardCellFact`/`HazardExposure` reference outside `Application/Combat/StageGimmicks` and `Application/Combat/EnemyAi`).
4. Out of scope: modeling hazards the forecast ignores today (Meteor flames/Fire damage over time, Thorn Bomb detonations, moving-platform transport, pillar crush threat). D2 makes each of them a rule-local addition. Whether to add them is a separate AI-behavior decision (section 9.3).

## 2. Current structure (source inspection)

### 2.1 Fact shape

`HazardCellFact` (`StageHazardForecast.cs:15-47`) holds the common fields `Id`, `Key`, `BoundaryCount`, `Cell`, `Gaps`. It also holds **nine per-gimmick fields**: `InstantDefeat` (Railway), `Rockfall`, `Meteor`, `MeteorFootprint`, `MeteorFlame`, `TornadoSourceId`, `HaboobRegion`, `HaboobPhase`, `HaboobNextBoundaryCount`. Every new gimmick so far has added fields here.

### 2.2 Builder routing (`StageHazardForecast.Builder.Prepare`, `:386-467`)

| Step | Gimmick knowledge in the shared code |
|---|---|
| Validation of current-boundary facts (`:417-422`) | Allowed only if `TornadoSourceId`, `HaboobRegion`, or `MeteorFlame` is set |
| Position-unknown representatives (`_damageGroups`, `:442-444`) | Meteor: first cell of each footprint. Otherwise the first fact of an (Id, Boundary) group, when that fact has a cell and is `InstantDefeat`, `Rockfall`, or `Key == LavaChain` |
| Current-boundary routing (`:446-450`) | `TornadoSourceId` → path-entry index. `HaboobRegion` → targeting region |
| Unknown-cell routing (`:456-460`) | `Key == Haboob` → targeting becomes unknown at that boundary |

### 2.3 Evaluator branches (`EvaluateFixed`, `:174-259`)

| Branch | Meaning |
|---|---|
| `TornadoSourceId` (`:206-213`) | Skip the fact entirely for a forced-movement-immune actor. Otherwise the position becomes unknown and possible loss becomes the full remaining HP |
| `Key == LavaChain && Cell.HasValue` (`:216-225`) | Position becomes unknown, possible loss becomes full HP. The `Cell.HasValue` guard was added today after its absence made every unwarned chain mark the whole board as possibly lethal |
| `InstantDefeat` / `Rockfall` / `Meteor` (`:226-250`) | Damage: remaining HP, `RockfallGimmickRule.HealthLoss`, or `MeteorGimmickRule.HealthDamage`. Bind duration only for Rockfall. Meteor is never "known". Dedup site = `MeteorFootprint.Ordinal` or 0 |
| Path entry (`Evaluate`, `:149-158`; `EntryGaps`, `:112-114`) | A current Tornado footprint entered by the path adds throw gaps unless the actor is immune |
| `CanDesignateAt` (`:116-122`) | Calls `HaboobTargetingRules.CanDesignate` on the current Haboob region |

### 2.4 Freshness (`ReadSet`, `:285-350`)

`ReadSet` compares the inputs the forecast read. It special-cases the chain: `_chainBlockers` is captured only when a `LavaChainGimmickState` exists (`:312-313`) and is compared with `SetEquals` (`:338-339`).

### 2.5 Consumers

Production consumers are the enemy AI only: `EnemyActionCandidates`, `EnemyDecisionSession`, `EnemyDecisionContext`, and `EnemyDecisionSideCache`. They read `HazardExposure` members, `EntryGaps`, `CanDesignateAt`, and `LastBoundaryCount`. None of them reads `HazardCellFact` fields. Tests read removed fields in three places: `EnemyHazardForecastTests.EncodeFacts` (`:300-302`, also called by `EnemyAssessmentMeasurements.cs:115`), `MeteorGimmickTests:41` (`f.Meteor`), and `EnemyStageBehaviorCorpus:1046` (`HaboobRegion`). `LavaChainGimmickTests:151` reads only `Cell`, which survives. `HaboobPhase` and `HaboobNextBoundaryCount` are set only at `HaboobGimmickRule.cs:63-64` and have **no production reader**.

### 2.6 Time validation ownership

Rockfall, Haboob, and Tornado reject their own state when its next boundary is not after the current one. Meteor (`MeteorGimmickRule.cs:243-263`) and Lava Chain (`LavaChainGimmickRule.cs:217-237`) do not; for them only the builder's per-kind whitelist (`:417-422`) rejects such a state today. Railway derives its boundaries from the count and cannot produce one.

## 3. Representative changes and current burden

| Change case | Current edit scope | Current understanding scope | Current verification scope | Judgment |
|---|---|---|---|---|
| **Phase 4 Lava Eruption forecast**: warned crosses, 10% direct HP loss, random landing in 7x7 | New `HazardCellFact` field(s), an evaluator branch, a builder representative condition, possibly a `ReadSet` special case for cross revalidation inputs | The whole evaluator loop: Tornado immunity skip, chain position loss, the meteor "never known" rule, the dedup site, cutoffs, representatives | All forecast tests for all six gimmicks, because the shared loop changed | Unnecessary coupling. The rule must teach the shared loop its meaning |
| **Phase 8 Volcanic Smog** (on hold): band cells; stacks and execution risk | The same three places plus fields for the band | The same | The same | Same. Its real effects (received-damage multiplier, execution) are not cell HP loss at all (section 5.8) |
| **Change one gimmick's forecast meaning**, for example Meteor becoming "known" or Rockfall bind | The branch for that gimmick inside the shared loop | The interaction with every neighboring branch, which shares local variables | All forecast tests | Unnecessary coupling. Today's chain bug is direct evidence: a gimmick branch in the shared loop silently applied to a fact kind the gimmick also emits |

The **necessary** shared contract is the accumulation policy: boundary order, terminal cutoffs, the known-versus-possible rules, bind accounting, and position-unknown handling. Each gimmick's meaning is not shared.

## 4. Options

| Option | Content | Assessment |
|---|---|---|
| A | Every gimmick (Tornado, Railway, Haboob, Rockfall, Meteor, Chain) supplies its impact through one contract. All per-gimmick fields and branches are removed | One mechanism. The evaluator and builder become gimmick-free. Legacy rules each change only their fact construction. Risk is controlled by the characterization baseline (section 8) |
| B | Only Meteor and Chain move to the new contract. Legacy fields and branches stay "until touched" (the review's recommendation) | Two mechanisms side by side. The evaluator still branches on Tornado/Railway/Rockfall, so its readers must understand both. It is a compatibility layer with no planned end |
| C | Keep the current pattern | Each new gimmick widens the shared loop (section 3) |

**Recommendation: A.** The review chose B to avoid touching stable legacy code. But the legacy migration is small: each legacy rule changes only how it constructs facts, and the behavior is pinned by a frozen characterization file plus the existing frozen decision parity. B would leave the shared loop permanently half gimmick-aware.

## 5. Design (option A)

### 5.1 Fact shape

```csharp
internal readonly struct HazardCellFact
{
    StageGimmickId Id; StageGimmickKey Key; long BoundaryCount; CellCoord? Cell; CombatAssessmentGap Gaps;
    int Site;                       // separates impacts inside one (Id, BoundaryCount); 0 by default
    IHazardImpact Impact;           // null: affects no occupant (warnings, inert observations)
    HazardDesignation Designation;  // null: no targeting constraint
}
```

The eight per-gimmick fields are removed. `Key` stays for identification and test evidence only. The builder and evaluator must not branch on it.

### 5.2 Impact contract (new file `Application/Combat/StageGimmicks/HazardImpact.cs`)

```csharp
internal interface IHazardImpact
{
    /// Counted once per (Id, Boundary, Site) for an occupant whose position is already unknown.
    bool AppliesWhenPositionUnknown { get; }
    HazardImpactOutcome Evaluate(in HazardImpactContext context, CharacterCombatFacts actor);
}

internal readonly struct HazardImpactContext   // the forecast's stored input and the side whose end the fact's boundary closes
{ CombatCommandInput Input; Owner EndedSide; }

internal readonly struct HazardImpactOutcome
{
    bool Applies;            // false: this actor ignores the fact entirely (no gap, no evidence)
    bool Displaces;          // the actor's position becomes unknown afterwards
    HazardHealthLoss Loss;   // None | Remaining | Amount(n)
    bool LossCanBeKnown;     // false: the loss is only ever "possible"
    int BindEndCount;        // bind ends caused if the loss does not kill
}
```

Each rule implements its impact as a private nested class, so its formula stays next to the rule (`MeteorGimmickRule.HealthDamage`, `RockfallGimmickRule.HealthLoss/BindEndCount`, Tornado immunity). One impact instance per gimmick per enumeration is shared by all its facts.

`HazardHealthLoss` has an explicit kind. `Amount(0)` is **not** `None`. Rockfall allows 0% (`RockfallGimmickSpec.cs:24`) and Meteor floors to 0 for small maximum HP. Today such a fact still runs the damage path: dedup, `possibleDeathEnd` when `possible == health`, `RandomOutcome` past the possible cutoff, and its bind. A fact with no impact gets the outcome `Observed` (`Applies` true, nothing else), so warnings and future region cells keep contributing their gaps and evidence.

### 5.3 Generic evaluator (replaces `:201-250`)

```text
for each selected (index, direct) in boundary order:
    if index > cutoff: stop
    if !direct && !uncertainPosition: skip
    fact = Facts[index]
    outcome = fact.Impact?.Evaluate(context(fact.BoundaryCount), actor) ?? Observed
    if !outcome.Applies: skip                                   // was: Tornado immune
    gaps |= fact.Gaps; evidence.Add(fact)
    if outcome.Displaces:                                        // was: Tornado contact, Chain path
        uncertainPosition = true; possible = health; possibleDeathEnd = min(.., groupEnd)
    if outcome.Loss is None: skip
    if !impacts.Add((Id, Boundary, Site)): skip
    loss = Loss is Remaining ? health - known : Loss.Amount       // was: InstantDefeat / Meteor / Rockfall
    duration = outcome.BindEndCount                               // was: Rockfall only
    ... unchanged accumulation, with "fact.Meteor != null" replaced by "!outcome.LossCanBeKnown"
```

Within one fact, displacement comes before loss. This matches every current gimmick and Eruption's "arrival before HP loss" rule.

### 5.4 Timing roles in the builder (gimmick-free)

| Fact | Routing |
|---|---|
| Boundary == current, has a cell, has `Impact` | Path-entry index (today: Tornado's current footprint). `EntryGaps` returns `fact.Gaps` when `Impact.Evaluate(..).Applies` |
| Boundary == current, has a cell, has `Designation` | The current targeting constraint |
| Boundary == current, has a cell, neither | Inert observation (today: Meteor flames). Kept in `Facts`, not indexed |
| Boundary > current, has a cell | Cell index |
| No cell | Unknown list. If `Designation` is `HazardDesignation.Unknown`, targeting becomes unknown at that boundary |
| Position-unknown representatives | First cell fact of each (Id, Boundary, Site) whose `Impact.AppliesWhenPositionUnknown` is true |

Path entry keeps two properties of today's code: `Evaluate` stops at the first entry cell on the path even when that entry does not apply to the actor, and the entry index rejects a duplicate cell (`entries.Add`). Entry uncertainty still comes from `fact.Gaps` containing `UnknownPosition`, not from `Displaces`. Tornado's current facts carry `TornadoThrowGaps`, so the result is the same.

**Time validation.** The builder keeps the board, horizon, and uncertainty checks. It replaces the per-kind whitelist with three gimmick-free checks:

- a fact before the current boundary is rejected;
- a current-boundary fact must have a cell;
- a `Designation` is allowed only on a current cell fact, or as `HazardDesignation.Unknown` on a no-cell fact.

Rejecting scheduled facts at or before the current boundary moves to the rule that owns the schedule. Meteor and Lava Chain gain the same guard Rockfall, Haboob, and Tornado already have: throw `InvalidOperationException` when the state's next boundary is not after the current count (section 2.6). Without this, a malformed Meteor or Chain state that throws today would silently become current entry facts.

### 5.5 Targeting constraint (new, small)

```csharp
internal abstract class HazardDesignation
{
    internal static HazardDesignation Unknown { get; }
    internal abstract bool CanDesignate(CellCoord attacker, CellCoord primary);
}
```

The Haboob rule supplies a region implementation that calls `HaboobTargetingRules.CanDesignate`. `CanDesignateAt` keeps its signature and answers.

### 5.6 Freshness tokens per rule

Add `object CaptureForecastReads(CombatCommandInput input, StageGimmickSpec definition, StageGimmickId id)` to `IStageGimmickRule`. A rule returns null if its forecast reads nothing beyond the common `ReadSet` fields. The chain returns a token holding `HardBlockers` with set equality. `StageGimmickComposition` collects the tokens in registry order, and `ReadSet.Difference` compares them with `Equals`. Eruption's site revalidation will add its own token without touching `ReadSet`.

### 5.7 Per-gimmick mapping (behavior-identical)

| Gimmick | Facts after migration |
|---|---|
| Railway | Cells at due boundaries. `Impact`: Loss Remaining, known, representative |
| Rockfall | Warned cells: `Impact` with Loss Amount(`HealthLoss`), known, `BindEndCount(owner, endedSide)`, representative. Unknown future impact: the same impact on a no-cell fact (stays "possible" by the generic no-cell rule). Future warning: no impact |
| Meteor | Warned footprint cells: `Site` = footprint ordinal. `Impact`: Loss Amount(`HealthDamage`), not knowable, representative. Flames: inert current observations. Future warning: no impact |
| Lava Chain | Warned path cells: `Impact` with Displaces, representative. Unwarned next warning: no impact (today's guard becomes structural) |
| Tornado | Current footprint and travel cells: `Impact` with `Applies = !IsForcedMovementImmune` and Displaces, not representative. Unpublished travel: the same impact on a no-cell fact. Unpublished warning: no impact |
| Haboob | Current region cells: `Designation` region. Unpredictable relocation: no-cell fact with `HazardDesignation.Unknown`. Future region cells: inert evidence |

### 5.8 How later gimmicks fit (illustration only, not designed here)

- **Lava Eruption:** warned cross cells get an impact with Displaces (random landing) and Loss Amount(percent of max HP). Under the generic order, the loss is "possible" because the position is lost first. If its HP loss must count as known, the Eruption design decides it and states why.
- **Volcanic Smog** (on hold): its effects modify damage from other sources rather than causing cell HP loss. Until Smog is confirmed, band cells can carry an impact that only adds an assessment gap. Modeling the multiplier or the execution in the threat estimate is a Smog design decision, not a forecast-loop change.

## 6. Behavior preservation

| Current step | New step | Same result because |
|---|---|---|
| Tornado immune `continue` before gaps | `!Applies` skip before gaps | The same condition (`UnitBehaviorRules.IsForcedMovementImmune`) at the same point |
| Tornado and chain position loss | `Displaces` | The same three assignments. Order relative to the gap union does not matter |
| Damage kind and formulas | `Loss` | The same formulas, moved unchanged into the rules |
| Meteor never known | `!LossCanBeKnown` | The same predicate position in the known/possible test |
| Dedup site | `Site` | Meteor ordinal, otherwise 0 |
| Representatives | `AppliesWhenPositionUnknown` + first per (Id, Boundary, Site) | Meteor footprint cells are distinct and emitted footprint by footprint with `Cells[0]` first (ordinals are 1..n, `MeteorGimmickState.cs:67`). Railway, Rockfall, and Chain never emit a no-cell fact before a cell fact in the same (Id, Boundary): Rockfall's cooldown and warning lengths are at least 1 (`RockfallGimmickSpec.cs:21-22`). Tornado can (two members, `TornadoGimmickRule.cs:40,44`) but is never a representative |
| Entry and designation routing | Timing roles | Today only Tornado has current impacts and only Haboob has a region |
| Time validation | Rule-owned schedule guards plus gimmick-free builder checks (section 5.4) | Every state the whitelist rejects today is rejected by its own rule. The exception type is the same (`InvalidOperationException`) |
| `_chainBlockers` | Chain token | The same set with set equality, compared after the definitions match |

Intended differences, none of which changes an exposure or a decision for a valid state:

1. The rejection of a Meteor or Chain state whose next boundary is not in the future moves from the builder to the rule. One invalid state that does not throw today will throw: a warned chain with no legal heading (`Heading == null`) and `NextBoundaryCount <= current`. It emits no facts today, so the builder never sees it.
2. Side-cache miss diagnostics name a rule entry instead of `chainBlockers`. Today blockers are captured whenever a chain state exists, even with no chain definition. The token exists only for a defined chain, because without the definition the chain forecast emits nothing. This can change only cache hits for such test inputs, never a forecast.
3. `HaboobPhase` and `HaboobNextBoundaryCount` are deleted (no production reader). The test helper `EncodeFacts` changes accordingly, so its printed output in `EnemyAssessmentMeasurements` changes too (measurement output only).

## 7. Files and callers

| File | Change |
|---|---|
| `StageHazardForecast.cs` | Fact shape, generic builder and evaluator, token-based `ReadSet` |
| New `HazardImpact.cs` | `IHazardImpact`, context, outcome, loss, `HazardDesignation` |
| `IStageGimmickRule.cs`, `StageGimmickComposition.cs` | `CaptureForecastReads` and token collection |
| The six rule files | Fact construction and nested impact; Chain token; schedule guard in Meteor and Chain |
| Tests | `EnemyHazardForecastTests.EncodeFacts` (also used by `EnemyAssessmentMeasurements`), `MeteorGimmickTests:41`, `EnemyStageBehaviorCorpus:1046`; new characterization test; two guard cases (section 8) |

No public API, Buffer, View, Framework, or Factory change. All touched types are internal Core.

## 8. Verification

Fresh baseline before D2 (Unity 6000.0.73f1 batch, 2026-11-17 19:04, current working tree): `ProjectL.Tests.Core` 6,120 passed, 0 failed, 11 skipped; `ProjectL.Tests.CoreIntegration` 1,184 passed, 0 failed, 8 skipped.

1. **Characterization capture on current code (before any D2 edit).** A new explicit test writes a frozen file, following the existing pattern in `EnemyDecisionReuseParityTests` (environment-variable gated, create-only). It records, for each fixture, only what survives D2: each fact's `Id`, `Key`, `BoundaryCount`, `Cell`, and `Gaps` (not `EncodeFacts`, which prints removed fields); every `Evaluate` result for each living unit on the selected cells; path evaluations through Tornado entries; `EntryGaps` per cell; and `CanDesignateAt` samples. Fixtures: all benchmark ids × seeds (they cover Railway, Rockfall, Tornado, Haboob) plus targeted Meteor, Chain (warned, unwarned, blocked), immune Tornado, and combined inputs. After D2, the same test compares against the file.
4. Two new guard cases: a Meteor state and a warned Chain state whose next boundary equals the current count must still make the forecast throw. Today the builder throws for both. After D2 the rule throws.
2. Existing frozen decision parity: `EnemyDecisionReuseParityTests.FrozenDecisionsAndResultsMatch`.
3. Existing forecast and AI suites: `EnemyHazardForecastTests`, `EnemyCombinedHazardAssessmentTests`, `EnemyForecastBindDecisionTests`, `EnemyDecisionSideCacheTests`, `EnemyActionCandidateTests`, `EnemyExchangeModelTests`, the gimmick tests, and the full Core and CoreIntegration assemblies.

**Precondition:** the two frozen decision references under `docs/superpowers/reports/2026-11-13-enemy-ai-reuse-evidence/` must have no uncommitted edits when D2 starts, so that parity compares against a known reference. They were modified in the working tree while this design was written and were committed by `753299ef9`.

## 9. Reviews

### 9.1 Locality (guideline format)

- **Change case:** add Eruption's forecast, or change one gimmick's forecast meaning.
- **Current burden and evidence:** edits in three shared places plus understanding the interaction of all six gimmicks' branches (sections 2.2-2.4). Today's chain bug shows the risk.
- **Judgment:** unnecessary coupling. The accumulation policy is the necessary shared contract. The per-gimmick meanings are not.
- **Action:** responsibility move. Meanings go to their rules through one contract. The evaluator keeps the policy.
- **Before/after:** after D2, a gimmick forecast change edits that rule and reads the impact contract and accumulation policy (section 5.3). It no longer needs any other gimmick's branch. A change to the accumulation policy itself still requires all forecast suites. That is a necessary connection.
- **Cost of the new boundary:** readers must learn the five outcome members, the "displacement before loss" order, and the timing roles in section 5.4. These replace reading six interleaved branches that share local variables. The contract adds no delegation chain: the evaluator calls the impact directly.
- **Verification scope after D2:** one gimmick's forecast change re-runs that gimmick's tests, the forecast and AI suites, and the characterization compare (after an explicit, approved recapture if the change is intentional). The full assemblies stay mandatory at Phase gates.
- **Preservation and verification:** section 6 and section 8.
- **Confirmation level:** design expectation, with the current structure confirmed in code. Nothing about the new structure is executed yet.

### 9.2 SSOT, SOLID, Framework

- **SSOT:** each damage formula stays in its rule. The forecast stops restating which gimmicks displace. Freshness inputs are declared by the rule that reads them.
- **SRP/OCP:** the evaluator changes only when the accumulation policy changes. New gimmicks extend through the impact contract.
- **LSP/ISP:** the contract is three small types. No rule implements members it does not use (a null impact means "no effect").
- **DIP:** the evaluator depends on the contract, not on rule types.
- **Framework:** no service, Job, Buffer, or registration change. Composition already owns the rule registry.

### 9.3 Findings outside D2 (not included)

The forecast ignores Meteor flames and Fire damage over time, Thorn Bomb detonations, moving-platform transport, and the pillar crush threat. After D2, each is an impact or entry fact inside its own rule. Adding any of them changes AI behavior and needs its own decision and tests.

## 10. Decisions

Decided on 2026-11-17 (user: "검토 끝나면 권장안대로 하고 Task 계획 써줘"): **all A**.

| ID | Question | Options (decision in bold) |
|---|---|---|
| Q-D2-1 | Scope | **A: all six gimmicks** / B: Meteor and Chain only (the review's original) |
| Q-D2-2 | Impact form | **A: behavior object per rule (section 5.2)** / B: a data descriptor that the evaluator interprets (keeps formula dispatch in the evaluator) |
| Q-D2-3 | Haboob targeting | **A: designation channel and delete the unused Haboob fields** / B: keep the Haboob fields as they are |
| Q-D2-4 | Freshness | **A: per-rule tokens** / B: keep the chain special case in `ReadSet` |
| Q-D2-5 | Verification | **A: new frozen characterization file plus existing decision parity** / B: existing tests only |
| Q-D2-6 | Order | **A: D2 before Phase 4 Eruption, after the precondition in section 8** / B: after Phase 4 |

## 11. Phase outline

The [Task plan](../plans/2026-11-17-hazard-forecast-rule-impact-plan.md) is the execution source.

1. **D2-0 Precondition:** settle the frozen decision references; confirm compile and baseline.
2. **D2-a Characterization:** add and capture the frozen forecast file on current code. No production change.
3. **D2-b Contract and migration:** new contract, designation channel, schedule guards; migrate the six rules; generic builder and evaluator. Compare against the frozen file and decision parity.
4. **D2-c Freshness and records:** rule tokens; documentation. Full Core and CoreIntegration run.

Each Phase stops for review.

### 11.1 Independent review record (2026-11-17)

One read-only reviewer tried to break the equivalence claim against the code. It found no counterexample for valid states. Its findings and the actions taken:

| Finding | Action |
|---|---|
| Dropping the whitelist would let a malformed Meteor or Chain state (next boundary not in the future) become current entry facts instead of throwing | Schedule guards move into Meteor and Chain (sections 2.6, 5.4, 6); new guard cases (section 8) |
| The frozen file cannot record `EncodeFacts`, which prints removed fields; `EnemyAssessmentMeasurements` also calls `EncodeFacts` | The capture records surviving fact fields only (section 8). The caller is listed (sections 2.5, 7) |
| `Amount(0)` must not collapse into `None` | Stated in section 5.2 |
| The representative claim was too broad: multi-member Tornado can emit a no-cell fact first | Claim limited to Railway, Rockfall, and Chain; wording in section 2.2 corrected |
| Keep the first-entry stop and the duplicate-entry throw; entry uncertainty comes from gaps | Stated in section 5.4 |
| "Eight" fields was wrong (nine) | Corrected |
| Tokens must be compared after the definitions match | Stated in sections 6 and the plan |

## 12. Execution record

All four phases were run on 2026-11-17 with Unity 6000.0.73f1 in batch EditMode. The production baseline was `176af113c`. At the user's direction, D2 proceeded without an intermediate commit. The D2-a files and original scenario dumps were preserved separately before migration.

Counts are listed as total / passed / failed / skipped.

| Phase | Core | CoreIntegration | Evidence |
|---|---:|---:|---|
| D2-0 | 6,131 / 6,120 / 0 / 11 | 1,192 / 1,184 / 0 / 8 | Both frozen decision modes passed against the existing references. |
| D2-a | 6,136 / 6,124 / 0 / 12 | 1,192 / 1,184 / 0 / 8 | Before capture, the missing reference was the only failure. The explicit run captured 55 benchmark and 12 targeted scenarios. The comparison and both schedule guards passed. |
| D2-b | 6,136 / 6,124 / 0 / 12 | 1,192 / 1,184 / 0 / 8 | All 67 forecast scenarios and both frozen decision modes matched. The removed fact members had no remaining references. |
| D2-c | 6,136 / 6,124 / 0 / 12 | 1,192 / 1,184 / 0 / 8 | All 67 forecasts matched in 1.10 s. Both frozen decision modes, both schedule guards, all four side-cache tests, and the Chain blocker invalidation test passed. The independent code review found no actionable issue. |

`EnemyDecisionStepMeasurements.CaptureDecisionSteps` was skipped in the full runs. They provide no separate timing measurement for repeated Tornado immunity checks.

### Files and implementation decisions

- D2-a added `HazardForecastCharacterizationTests.cs` and its `.meta`, and the [frozen forecast reference](../reports/2026-11-17-hazard-forecast-d2-evidence/forecast-baseline.txt). Four helpers became internal in `EnemyCombinedHazardAssessmentTests.cs`. The two schedule guards were characterized in `EnemyHazardForecastTests.cs`.
- D2-b added `HazardImpact.cs` and its `.meta`, changed `StageHazardForecast.cs`, and migrated `RailwayGimmickRule.cs`, `RockfallGimmickRule.cs`, `MeteorGimmickRule.cs`, `LavaChainGimmickRule.cs`, `TornadoGimmickRule.cs`, and `HaboobGimmickRule.cs`. The affected tests were `EnemyHazardForecastTests.cs`, `MeteorGimmickTests.cs`, and `CoreIntegration/EnemyStageBehaviorCorpus.cs`. The corpus's extra union of the Haboob region was redundant because Haboob already emits each current region cell as its own `fact.Cell`.
- D2-c added the explicit `CaptureForecastReads` member to `IStageGimmickRule.cs`, implemented it in all six rules, and updated the two test fakes in `NewGimmickBoundaryTests.cs` and `StageGimmickProgressionTests.cs`. `StageGimmickComposition.cs` collects one `(StageGimmickKey Key, object Reads)` entry per matching definition in forecast registry order, including null tokens. `StageHazardForecast.ReadSet` compares battle definitions first and then compares the keys and token values. A mismatch reports `rule:<key>`. Lava Chain uses set equality for its existing blocker calculation. For an input with Chain state but no Chain definition, the forecast emits no Chain facts and the cache no longer compares its blockers.
- Keep `forecast-baseline.txt` as the reference. Recapture it only as a separate, explicitly approved step for an intentional forecast behavior change.

### Feature change locality

| Change case | Burden before D2 | Judgment and action | Edit, understanding, and verification scope after D2 | Preservation and confirmation level |
|---|---|---|---|---|
| Change one rule's forecast impact or additional reads | The shared fact shape, evaluator, and cache knew specific gimmick fields and branches. A change required reading other rules' interactions in the shared loop. | Keep shared ordering, cutoffs, and accumulation together. Move impact interpretation and extra read declarations to the owning rule. | Edit the affected rule when it fits the existing contract. Read the impact or freshness contract and the applicable common policy. Verify the affected gimmick, forecast, and cache paths. A shared policy change still calls for broader regression checks. | Formulas and state ownership retain one source. The impact and freshness dependencies are explicit, and existing callers keep the common accumulation policy. No Framework services, Buffer ownership, or Job wiring changed. The recorded forecast behavior and AI decisions are **verified by execution**. |
| Add Lava Eruption or Volcanic Smog forecast behavior | Each projected feature would have extended the common fact shape and interpretation paths. | Use the same rule-owned contract where the agreed effect fits it. | Rule-local impact and read declarations are expected where the current contract suffices. Registration and any necessary common policy change still require review and integration verification. | **Expectation** until the corresponding phases run. |
