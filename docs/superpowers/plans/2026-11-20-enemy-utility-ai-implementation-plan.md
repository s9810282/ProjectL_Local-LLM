# Enemy utility AI implementation plan

**20 November 2026 · Core · Ready for implementation review**

> For implementation, work through the checkboxes with the repository's phase review workflow. Use the executing-plans or subagent-driven-development workflow selected for that implementation session.

**Goal.** Make Rope, Rockfall and Quicksand decisions agree with the enemy's public information, and give Self-Destruct holders a modest reason to move into groups of players.

**Architecture.** Combat rules own targeting, survival, exit legality and blast geometry. The enemy assessor consumes their public consequences. The utility scorer owns how much an outcome is worth. Candidate shortlisting and final ranking must see the same positional preference when given the same facts.

**Stack and scope.** Unity 6000.0.73f1, C#, NUnit EditMode, Core and CoreIntegration. Phases A–C implement the [approved correction design](../specs/2026-11-20-enemy-ai-rope-rockfall-quicksand-design.md). Phase D implements the movement preference selected in this discussion. Its initial numerical tuning is proposed below. All checkboxes describe future work.

## Global constraints and review points

- Run A → B → C → D. Stop after each phase and report its change, focused verification and remaining risks for review. The user owns Git commits and pushes.
- Keep the existing death-trade, threat-aversion and next-turn tuning, preview and shortlist budgets, actor order, mandatory Taunt, strict comparison with Hold and terminal priority. Use Core-owned test inputs. Keep code and XML comments in Korean.
- Keep actual commands, hidden RNG streams, replay and Buffer publication on their existing paths. Thorn Heart reflection and on-death explosions still run at actual settlement. Resolve phase-specific scoring with candidate-local facts. Framework, Jobs, View and production assets need no new registration or state.
- Paths prefixed with `Combat/` or `Ai/` below are relative to [Application/Combat][combat] and its [EnemyAi][ai] folder respectively. Test fixtures are under [EditMode][tests] or its [CoreIntegration][integration] folder. Add the Unity `.meta` alongside each new C# file.

**Review focus.** The five cases most likely to yield a superficially plausible decision are a Rope tie after redirection (A), a rescued unit counted dead by an objective cutoff (B), equal-weighting distinct cells reached through unequal paths (C), pricing a Quicksand exit at pre-Reconstruction HP (C), and scoring a hypothetical explosion more than once or rewarding a move already ruled lethal (D).

## Phase A · Rope scores the public target distribution

**Owners.** [RopeItemRule][rope], `Combat/Items/AttackCompletedItemApplication.cs`, `Combat/Items/ItemCharacterChanges.cs`, `Combat/MovementProjection.cs` and `Combat/CombatActionAssessment.cs`. The attack calculation files below carry the assessment result across the existing preview boundary.

- [ ] **Pin the choice before editing.** Add `Assets/Tests/EditMode/EnemyRopeAssessmentTests.cs` and its meta. Build an enemy with its movement already used, two equidistant surviving hit recipients, one already bound, and protection absorbing direct damage. Run the same candidate with item cursors 1 and 2 using production-equivalent tuning. Assert `AttackBenefit == 250` for both, identical selected intent and untouched input slots, statuses and RNG. The current implementation's reproduced attack benefits are 0 and 500. Run the A filter and capture the failing assertions.
- [ ] **Share the eligible set.** Extract an internal Rope-owned query `ClosestTargets(holder, attackerAnchor, directHits, finalCharacters)` returning distinct ordered `EntityId` values from the nearest distance group. Preserve actual recipient identity, landed contact distance, survivor checks and the live tie draw. Share construction of the Bind status from the actual holder and item definition. Split the pure status-admission and stacking calculation out of `MovementProjection.ApplyStatus` if needed so the read-only branch and actual application use the same rules.
- [ ] **Carry the summary through the enemy preview only.** Add an internal assessment-only overload of `CombatCommandCalculator.BeginPreview` with a per-attack result receiver for tied target counts, newly restricted count and affected IDs. Thread it through `CombatAttackCalculation`, `CombatAttackCalculator.Run/ExecuteSteps` and `AttackDeliveryExecutor.ExecuteSteps` to the existing attack-completion item boundary. Leave the ordinary two-argument preview and Live dispatch intact. For zero targets keep the slot, for one use the normal deterministic projection, and for a tie spend the item once in private projection using the common slot-consumption operation. A tie emits no invented target, live draw or published item event.
- [ ] **Apply the contribution once.** In `CombatActionAssessment.Work`, add `newlyRestricted * RestrictionUnitPermille / tiedCount` to the normal restriction delta only in the tie case. A unique recipient already appears in the normal delta. Flag calculations that need the identity of the bound unit as uncertain. Preserve independently settled HP/death deltas and the known mean through final and post-move scoring. A cheap or budget-exhausted attack without settled contacts contributes zero Rope benefit and keeps its coverage gap.
- [ ] **Verify and stop.** Cover no hit, a dead nearest target, redirection, repeated contacts on one recipient, immunity, an existing non-expiring Bind, one recipient and a three-way 500/0/0 tie (166). Check direct and equally informed follow-up assessments, plus non-Rope Soup and ordinary preview. Compare live target, draw count, slot and event sequence against the existing item tests. Run filter **A**.

## Phase B · Rockfall predicts a survivor and its next opportunity

**Owners.** `Combat/StageGimmicks/HazardImpact.cs`, `RockfallGimmickRule.cs` and `StageHazardForecast.cs` in that same folder, then `Ai/EnemyActionCandidates.cs` and `Ai/EnemyDecisionSession.cs`. [ReconstructionTraitRule][reconstruction] owns eligibility, spending, recovered HP, status lifetime and level-specific shield.

- [ ] **Pin forecast vs. settlement.** Extend `EnemyHazardForecastTests` and `EnemyForecastBindDecisionTests` with 5/100 HP and a warned lethal Rockfall. For an unused eligible trait assert 5 HP cost, a surviving actor at 100 HP, spent Reconstruction, the actual survivor's Bind when allowed, and an eligible landing. For used or unavailable Reconstruction assert death. Pin the failing case before changing the forecast.
- [ ] **Resolve the ordered impact.** Give `HazardImpactOutcome` an internal fact indicating that this impact permits Reconstruction. Set it on the Rockfall damage outcome. In `StageHazardForecast.EvaluateFixed`, maintain the candidate-local survivor separately from the known/possible loss used for utility. Invoke `CanTrigger` and `Trigger` on the supported lethal branch. Compare later impacts against the survivor. Refresh both possible and certain death cutoffs for main/boss checks. A later train can still kill, a second numeric hit sees the spent trait, and the score's loss budget remains capped at starting HP.
- [ ] **Carry action availability to both scoring passes.** Extend the internal `HazardExposure` with the survivor facts needed by Phase C and whether the next strike opportunity is definitely lost. Use that forecast in cheap and final position scores, Hold, reserved routes and the shared certain-lethality gate. A confirmed lock suppresses next-turn strike. A forecast hit with an unknown cell retains an otherwise possible strike and the existing hazard penalty. Preserve same-turn follow-up and avoid charging another Bind penalty when Reconstruction already prevents movement at that opportunity.
- [ ] **Verify and stop.** Compare live and predicted results for a second hit, instant kill after recovery, unknown warning cell, status immunity and designated-boss survival with a later hazard. Confirm existing collapse, railway, Fumarole and ordinary Rockfall controls. Run filter **B**.

## Phase C · Score the Quicksand exits available to this actor

**Owners.** `Combat/TurnEndTerrainForecast.cs` and `Combat/StageGimmicks/StageHazardForecast.cs` supply landing facts. `Ai/EnemyThreatField.cs` supplies the current single-hit threat estimate. `Ai/EnemyUtilityScorer.cs` owns its point value. `Ai/EnemyActionCandidates.cs` and `Ai/EnemyDecisionSession.cs` consume the same evaluation. [QuicksandSettlement.LegalExits][sand] owns legal placements and exchange geometry.

- [ ] **Pin the boundary and both consumers.** Extend `TurnEndTerrainForecastTests` and `EnemyUtilityDecisionTests` with the closed visible board from the design. Cover two lethal exits from a safe entry (200-point risk), a safe/lethal pair (100), two safe exits from a threatened entry (0), and a unique or absent exit. Inspect both shortlist scores and final terms including Hold. Assert that player exposure affects utility while the landing remains legally selectable.
- [ ] **Retain probability and coverage during existing traversal.** Extend internal `QuicksandForecast` with first-placement outcomes carrying the actor facts, translated anchor and public weight, plus whether the distribution is complete. Keep `VisibleLanding` for single-landing consumers. Fold weights over `SettleVents` and `SettlePits` using known conditional odds of legal draws and public roll multiplicities. Distinguish a random choice over a complete set from missing facts. Combine only equivalent actor-and-anchor outcomes. Include an actual stay branch and account for terminal outcomes with zero ensuing player threat. Respect the existing 16-branch exploration budget; do not renormalize a truncated sample. Use auditable exact counts or rational weights and round once after the weighted sum.
- [ ] **Price the branches.** Extract the existing single-placement risk formula into a shared scorer operation used by both the ordinary and distributed paths. For each supported outcome evaluate `EnemyThreatField.Evaluate(actor, anchor)`, then price that exposure using the candidate's tuning. Return the weighted risk magnitude for complete odds. For incomplete odds use the largest supported first-placement penalty, or zero with a coverage gap if none is established. Keep the original square only when staying is supported. Carry the resulting points through `EnemyScoreFacts.WithPosition` and `EnemyScoreTerms.PlayerRisk` exactly once. Retain the per-placement exposures for Phase D without rebuilding the threat field for each exit.
- [ ] **Verify the B/C interaction and stop.** A 5 HP actor restored to 100 HP before an exit covered by 10 raw damage incurs 20 points at production tuning. Add actor-as-exchange-partner, repeated anchors of different weight or HP, hidden but publicly identical boards, an unresolved prior arrival, and a capped search. Compare equivalent cheap/final inputs, independent terrain cursors, live transport, ordered arrivals and replay. Run filter **C**.

## Phase D · Self-Destruct holders move toward worthwhile blast positions

**Design decision.** The user selected a small preference for moving among players even at ordinary risk and a stronger preference where one estimated player hit could kill the holder. Players still choose whom to attack. Positioning therefore earns a *conditional* bonus. Actual death, damage, chain reactions and rewards remain the responsibility of [DeathTraitApplication][death]. A move toward an exposed position must still compete with an attack or Hold and pass the normal movement and environmental safety gates.

**Initial tuning proposal.** For each supported position, estimate direct blast value from the holder's effective attack power, its active trait level, projected HP of recipients and distinct occupants of the surrounding eight cells. Use the combat owners for the [blast area][area], [level percentage][levels] and [damage rounding][blast]. Sum the ordinary HP-loss values for player targets and deduct collateral to the holder's side with the scorer's existing allied-loss weight. Exclude the holder, dead/off-field units and neutral or hit-count obstacles from this HP valuation. Normal faction-owned HP structures participate once, including multi-cell ones. This geometric estimate uses nominal blast damage with current-HP caps. It gives no projected kill points, chained explosions or certain reward for a future player attack.

| Proposed quantity | Ordinary exposure | One estimated lethal player hit |
| --- | ---: | ---: |
| Fraction of positive net blast value | 25% | 75% |
| Maximum positional value | 60 points | 250 points |

The movement term is **value at destination minus value for Hold**. A holder already between two players has no incentive to shuffle between equal positions. Hold and immediate attacks carry zero incremental movement value. Existing threat penalties remain in the total, including the current 200-point lethal penalty. For a check using the authored Demon's base values (10 attack, level 1), nominal blast damage is 5. With two full-HP 20/20 player targets, no allies and a zero-value departure, the net is 500. The proposed term is +60 ordinarily and +250 in lethal player exposure. With all other score differences zero, that exposed move beats a safe Hold by 50. One 20/20 allied recipient in the same blast cancels this example's positive value. These constants are balancing proposals for phase review. [Authored Demon][demon]

- [ ] **Pin the behavior.** Create `Assets/Tests/EditMode/EnemySelfDestructPositionTests.cs` and its meta. Vary only trait presence, current HP, projected players and ally positions. Assert the numerical examples, an actual selected move into a worthwhile group despite player threat, a normal holder's smaller preference, and an ordinary enemy's baseline choice. Include an already-central holder with an available attack so Hold wins no artificial bonus for shuffling.
- [ ] **Implement candidate-local evaluation.** Add internal `Ai/EnemySelfDestructPosition.cs` and its meta. Use the same active death-trait contribution lookup as `DeathTraitApplication`, including ability availability. Reuse `CombatEffectiveStatsCalculator.AttackPower`, `SelfDestructTraitRule.Damage` and `CombatHazardAreas.SurroundingCells`. Calculate the actor's contribution once per applicable public actor snapshot. Read recipient positions and faction from existing decision/projected facts. Use one identity per target, current-HP-capped `LossPermille`, and checked arithmetic. Gate the stronger term on the existing per-placement one-hit threat estimate. An available Reconstruction which would intercept the hit leaves only the ordinary term. A dead or currently reconstructing actor receives zero positional value. Put the four proposed constants in `Ai/EnemyAiTuning.cs`.
- [ ] **Use it before pruning and in final comparison.** Supply the move-only delta through `EnemyScoreFacts.WithPosition` and a separate `SelfDestructPosition` term in `EnemyScoreTerms.Total`. Include it in the diagnostic formatter and the TSV header and row in `EnemyUtilityAcceptanceMeasurements`. Compute the Hold baseline once per actor and evaluation world. Feed the same operation into cheap beam scoring and final/refined movement scoring. On known Quicksand branches evaluate the blast value before merging outcomes, using that branch's exposure and observed occupancy after moving both exchange participants. Identical anchors and HP can still have different blast victims. If relevant occupancy or landing odds are unresolved for either side of the comparison, use zero incremental preference. Add the term only to movement comparison. A non-holder bypasses the blast query.
- [ ] **Verify and stop.** Include a corner/edge, a multi-cell victim, mixed exit exposures, friendly structures, equal-value positions, and an actor with both Reconstruction and Self-Destruct. Keep mandatory Taunt and hard rejection of a lethal landing when safe alternatives exist. In particular a fall cannot earn explosion credit. Compare no-trait diagnostics and decisions, protect reflection behavior, and run the actual on-death chain/terminal tests. Inspect large-board candidate counts and time, especially the non-holder path. Run filter **D**.

## Running and recording the checks

The following are execution instructions for each future phase. Use the installed project Editor through the approved AppData-capable path. Record a before/after status for unrelated generated assets. Each run gets fresh XML and log paths. From the repository root, set `$aiCheckFilter` to the phase's value in the table, then run this PowerShell snippet in the approved environment.

| Phase | Focused EditMode `-testFilter` value |
| --- | --- |
| A | `EnemyRopeAssessmentTests;CombatItemAttackCompletionTests;EnemyFollowupEstimateTests;EnemyUtilityDecisionTests;EnemyIgnoredSourceTests` |
| B | `EnemyHazardForecastTests;EnemyForecastBindDecisionTests;RockfallDeathTraitTests;RockfallGimmickTests;TurnEndTerrainForecastTests;EnemyActionCandidateTests;EnemyCombinedHazardAssessmentTests` |
| C | `TurnEndTerrainForecastTests;EnemyUtilityDecisionTests;EnemyActionCandidateTests;EnemyUtilityScoreTests;QuicksandSettlementTests;EnemyThreatFieldTests;QuicksandPublicationTests;ChapterTerrainReplayTests` |
| D | `EnemySelfDestructPositionTests;SelfDestructTraitTests;ReconstructionTraitTests;ThornHeartReflectionPreviewAiTests;EnemyUtilityDecisionTests;EnemyUtilityScoreTests;EnemyDecisionReuseParityTests` |

```powershell
$aiEditor = 'D:/Program Files/Unity/Hub/Editor/6000.0.73f1/Editor/Unity.exe'
$aiProject = (Get-Location).Path
$aiOutput = Join-Path ([IO.Path]::GetTempPath()) ('ProjectL-enemy-ai-' + [guid]::NewGuid())
[void][IO.Directory]::CreateDirectory($aiOutput)
$aiXml = Join-Path $aiOutput 'results.xml'
$aiLog = Join-Path $aiOutput 'editor.log'
$aiSelection = '-testFilter "' + $aiCheckFilter + '"'
$aiArguments = '-batchmode -nographics -runTests -testPlatform EditMode -projectPath "' +
    $aiProject + '" ' + $aiSelection + ' -testResults "' + $aiXml + '" -logFile "' + $aiLog + '"'
$aiRun = Start-Process -FilePath $aiEditor -ArgumentList $aiArguments -WindowStyle Hidden -Wait -PassThru
if (!(Test-Path -LiteralPath $aiXml)) { throw "Missing test XML. Inspect $aiLog" }
$aiResults = ([xml](Get-Content -Raw -LiteralPath $aiXml)).'test-run'
$aiResults | Select-Object result,total,passed,failed,skipped
if ($aiRun.ExitCode -ne 0 -or $aiResults.result -ne 'Passed' -or [int]$aiResults.passed -lt 1) {
    throw "Test run requires review. Inspect $aiXml and $aiLog"
}
```

Use the same command for a red test and inspect the expected failing assertion in its XML. For green verification confirm the new test names actually ran. After each phase compare a cold decision with one using the side cache and across partitions 1, 2 and 31. If the new forecast captures additional reads, cover both a relevant change and an irrelevant change in reuse/source-stamp tests.

At integration, use `-assemblyNames "ProjectL.Tests.Core;ProjectL.Tests.CoreIntegration"` in place of the filter. Exercise prepared/synchronous publication, cancellation, stale requests and actual replay. Run the existing opt-in AI measurements under their fixture-documented switches and compare shortlist sizes, preview counts, work and elapsed time against the same checkout before implementation. Keep affected decision deltas attributable to A–D and compare control traces without overwriting frozen baselines. Publish the XML locations, baseline failures if any, specific phase behavior changes and measured costs at review.

[combat]: ../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Application/Combat
[ai]: ../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Application/Combat/EnemyAi
[tests]: ../../../Assets/Tests/EditMode
[integration]: ../../../Assets/Tests/EditMode/CoreIntegration
[rope]: ../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Domain/Items/RopeItemRule.cs
[reconstruction]: ../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Domain/Traits/Rules/ReconstructionTraitRule.cs
[sand]: ../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Application/Combat/QuicksandSettlement.cs
[death]: ../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Application/Combat/DeathTraitApplication.cs
[area]: ../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Application/Combat/CombatHazardAreas.cs
[levels]: ../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Contracts/Commands/Traits/EnemyDeathTraitLevels.cs
[blast]: ../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Domain/Traits/Rules/SelfDestructTraitRule.cs
[demon]: ../../../Assets/ProjectL/DataBaseSO/InGameGroup/Unit/Item/Enemy/Unit_Demon_SelfDestruct.asset
