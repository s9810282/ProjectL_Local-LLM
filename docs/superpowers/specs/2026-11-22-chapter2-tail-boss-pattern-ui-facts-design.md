# Chapter 2 Tail Boss — Pattern UI Facts Design (Option A)

**Date:** 2026-11-22. **Status:** implemented — Q-BP1–Q-BP6 all A (user, 2026-11-22: "모두 권장안대로"); Core BP-a and documents BP-b done, see §11. Task plan: [pattern UI facts plan](../plans/2026-11-22-chapter2-tail-boss-pattern-ui-facts-plan.md). View side not started (View worker).

**Request:** The user (Core) said Tail Sweep and Terrain Shatter are boss patterns, not traits, yet the combat UI must show which gimmicks the boss has. They chose Option A: Core publishes pattern facts for the UI; the patterns stay non-trait.

**Related:** [tail boss implementation plan](../plans/2026-11-18-chapter2-tail-boss-implementation-plan.md) §1 ("Use a dedicated boss pattern, not separate traits"), [tail boss presentation contract](../handoffs/2026-11-18-chapter2-tail-boss-presentation-contract.md).

## 1. Current facts (code-checked)

| Fact | Where |
|---|---|
| UnitInfo abilities come only from the character's trait statuses: `UnitCardTraitContent.Create(_traits, character.Stats.TraitStatuses.Span, settings, …)`. The content type is keyed by `TraitKey` and requires one entry per `TraitSettingsSet.Display` row. | `ViewSystem/Combat/Selection/CombatInspectionInfo.cs:109`, `GlobalSystem/UISystem/Screens/Global/UnitCardTraitContent.cs:45-77` |
| UnitInfo renders three ability sections by `TraitOrigin` (Unit, Category, Growth). | `CombatUnitInfoView.cs:201-207` |
| The boss unit has no traits (`traits: []`) and an empty visual description. | `Unit_Chapter2TailBoss.asset:37`, `UnitVisual_Chapter2TailBoss.asset:19` |
| Pattern settings are stage data: `CombatStageData.tailBossPattern` → `TailBossPatternSpec`, pinned per battle in `CombatStateData.TailBossPatternSpec`, which is `internal`. | `CombatStageData.cs:123`, `CombatStateData.cs:41` |
| The public read model `TailBossPresentation` (via `CombatStateData.ReadTailBossPresentation`) carries per-publication state only: `BossId`, `Phase`, `BodyCells`, `TailCell`, `WarningCenter`, `WarningFireCells`, `SweepArea`, `PendingSweep`, `ConsumedThresholdPercents`. | `Application/Combat/TailBossPresentation.cs`, `CombatStateData.cs:34-40` |
| Threshold crossing compares HP against the **definition** max HP: crossed when `before*100 > max*p` and `after*100 <= max*p`. The same function is called by the calculator and both evidence validators. | `TailBossPatternCalculator.cs:230-241`; `TailSweepEvidenceValidator.cs:61`; `TerrainShatterEvidenceValidator.cs:80,108` |
| Buffer already rejects a published profile whose definition max HP differs from the pinned `TailBossDefinition`. | `CombatStateBuffer.cs:304-306` |
| `FriendlyFire = false` means pattern damage hits player-side units only; `true` also hits the boss's allies. | `TerrainShatterGeometry.cs:67-71`, `TailSweepGeometry.cs:45` |
| No ViewSystem or UI code references the tail boss yet. | grep, 2026-11-22 |
| For comparison, Chapter 1 boss patterns hang off traits (`Roar` 90; wave/stomp/roar under `SoundWave` 550), so they reach UnitInfo through the trait path. | `TraitKey.cs`, `Stage1BossSchedule.cs:23,42` |

**Gap:** the UI cannot learn (1) which patterns the boss has, as a stable key for icons and text, (2) the player-facing numbers, (3) the full threshold list and the HP value of each threshold. Deriving (3) in View would copy the crossing rule and its max-HP basis.

## 2. Goals and non-goals

**Goals**

- Core publishes, at the existing refresh read boundary, the boss's pattern identities and their player-facing values.
- The threshold HP values come from the same rule that decides crossings.
- View can show two ability entries on the boss's UnitInfo and, optionally, a pattern status, without reading Core internals or copying rules.

**Non-goals**

- No traits, no rule or timing change, no new events, no change to pattern execution or evidence validation behavior.
- No View implementation in this work. View integration (§5) is a proposal for the View worker.
- No generic multi-boss pattern service. Only one non-trait pattern set exists.

## 3. Design

### BP1 — Pattern identity key

New `Contracts/Combat/BossPatternKey.cs`:

```csharp
public enum BossPatternKey
{
    None = 0,
    TerrainShatter = 10,
    TailSweep = 20,
}
```

Serialization numbers are stable and never reused, like `TraitKey`. View DB tables key on this value.

### BP2 — Pattern facts

New `Application/Combat/BossPatternFacts.cs` (public, immutable):

```csharp
public abstract class BossPatternFacts
{
    public BossPatternKey Key { get; }
}

public sealed class TerrainShatterPatternFacts : BossPatternFacts   // Key = TerrainShatter
{
    public int CenterDamage { get; }
    public int SurroundingFireDamage { get; }
    public bool FriendlyFire { get; }
}

public sealed class TailSweepPatternFacts : BossPatternFacts        // Key = TailSweep
{
    public int Damage { get; }
    public int Radius { get; }
    public int PushDistance { get; }
    public bool FriendlyFire { get; }
    public IReadOnlyList<TailSweepThreshold> Thresholds { get; }    // descending, spec order
}

public sealed class TailSweepThreshold
{
    public int Percent { get; }
    public int Health { get; }      // highest HP that counts as crossed
    public bool Consumed { get; }
}
```

- Damage values are **base** values. Pattern damage still passes defense, shields, modifiers and reactions (plan §1), so UI text should say "기본 피해".
- Excluded on purpose: `ForbiddenCenterRows`, `CenterScore`, `SurroundingScore`. They tune automatic center selection and are not player facts. Exposing them would tie UI to AI tuning.
- Typed subclasses keep each pattern's values next to its key. View token bindings can use the same `DescriptionToken<T>.From<TDerived>(…)` form as `TraitDescriptionBindings`.

### BP3 — Threshold rule in one place

New internal `Application/Combat/TailBossThresholds.cs`:

```csharp
internal static class TailBossThresholds
{
    internal static int HealthAt(int maximum, int percent) => (int)((long)maximum * percent / 100);
    internal static bool IsCrossed(int before, int after, int maximum, int percent) =>
        before > HealthAt(maximum, percent) && after <= HealthAt(maximum, percent);
}
```

- `TailBossPatternCalculator.CrossedThresholds` loops over the spec and calls `IsCrossed`. Its signature and its three callers stay unchanged.
- Equivalence with today's comparison: for non-negative integers, `a*100 <= m*p` ⇔ `a <= floor(m*p/100)`, and `b*100 > m*p` ⇔ `b > floor(m*p/100)`. Results are identical, including non-multiples (for example `m = 999`, `p = 50` → 499).
- `maximum` is the pinned definition max HP, the same value the calculator and validators read. Current max HP (which buffs can change) is not used.

### BP4 — Publish the facts through `TailBossPresentation`

- Add `IReadOnlyList<BossPatternFacts> Patterns`, ordered `TerrainShatter`, `TailSweep`. That is the display order.
- Remove `ConsumedThresholdPercents`. Consumption is now `TailSweepThreshold.Consumed` (one source).
- Change `Read(state, spec, boss)` → `Read(state, spec, boss, maximumHealth)`. `CombatStateData.ReadTailBossPresentation` passes `TailBossDefinition.MaxHealth`.
- Patterns are fixed per battle and stay present in every phase, including `Finished`. Threshold consumption is preserved by `TailBossPatternState.Finish()` already.

Why the existing read model and not a new read API: View already reads this snapshot at refresh boundaries from one `BattleInstanceId`/`QueryRevision` (presentation contract). A second read call would repeat the null/boss-binding checks and could be read from a different publication. The snapshot stays a data object; field-overlay fields do not change.

Cost: `Read` builds two small objects and a four-item list per call. It runs at refresh boundaries, not per frame. If View later calls it per hover, cache by `QueryRevision` in View.

### BP5 — Pattern status needs no new fact

`Phase`, `PendingSweep`, `TailCell` and `Thresholds` already describe the live status ("꼬리 노출", "휩쓸기 예약", next threshold HP). View composes status text from them; Core adds nothing more.

## 4. Public API and caller impact

| API | Change | Callers |
|---|---|---|
| `TailBossPresentation.ConsumedThresholdPercents` | removed | `TailBossPatternPublicationTests.cs:155` only (user's Core test; keep its meaning: 80 consumed) |
| `TailBossPresentation.Read(…)` | new `maximumHealth` parameter | `CombatStateData.cs:38` only |
| `TailBossPresentation.Patterns` | added | none yet |
| `BossPatternKey`, `BossPatternFacts` family | new public types | none yet |
| `TailBossPatternCalculator.CrossedThresholds` | body delegates to `TailBossThresholds` | signature unchanged; three Core callers unchanged |

No ViewSystem, UI or Factory code changes. The presentation contract document changes (§6 BP-b).

## 5. View integration proposal (View worker's area)

These are recommendations for the View worker. Core does not implement them.

1. **View DB table `BossPatternVisual`** keyed by `BossPatternKey`: icon, display name, description template. Wiring follows the other View tables (`ViewTableKey`, `ViewDataBase`, `ViewDataBaseFactory`, `ViewGroup.asset`; Factory lines are 민형님's connection lines).
2. **Token bindings** like `TraitDescriptionBindings`, for example:
   - 지형 분쇄: `{중심피해}`, `{화염피해}`.
   - 꼬리 휘두르기: `{피해}`, `{반경}`, `{밀림거리}`, `{체력경계}` (for example "80%·50%·30%·10%"), `{다음경계체력}` (highest unconsumed threshold's `Health`).
3. **UnitInfo:** `CombatInspectionInfoMapper` adds pattern entries when the inspected character is `Patterns`' `BossId`. The mapper's caller passes the snapshot read at the same refresh (`CombatDisplayValueReader`, as the presentation contract already says). Do not fake `TraitKey` entries: `UnitCardTraitContent` checks counts against `TraitSettingsSet.Display`.
4. **Placement:** append pattern entries to the unit ability section (Q-BP5 A), or add a prefab section "보스 패턴" (B, prefab work by 현강님).
5. **HUD status (optional, Q-BP4):** an icon while `PendingSweep` is true or the tail is exposed. Its hover text uses `Phase` and the next threshold.

## 6. Phases

| Phase | Work | Verify |
|---|---|---|
| BP-a Core | BP1–BP4; update `TailBossPatternPublicationTests.cs:155`; new Core tests: `TailBossThresholds` boundaries (multiples, non-multiples, equal-to-threshold), and a CoreIntegration case reading `Patterns` from the draft stage (values 10/5/8/6/2, thresholds 80/50/30/10 with HP 800/500/300/100 for max HP 1000, consumption after a crossing). | Core + CoreIntegration batch run |
| BP-b Docs | Presentation contract: replace the `ConsumedThresholdPercents` row, add a "Pattern facts for UI" section and §5 as the View proposal. Plan §1 note. | Read-through |

Stop after each phase for review. The user commits.

## 7. Change impact

| Change | Paths to recheck | Tests to rerun | Not affected |
|---|---|---|---|
| `BossPatternKey`, facts types (new) | none | — | everything |
| `TailBossThresholds` + `CrossedThresholds` body | calculator crossing, both evidence validators | tail boss Core/CoreIntegration tests (`TailBossPattern*`, `TerrainShatter*`, `TailSweep*`) | Chapter 1 boss, roar, other gimmicks |
| `TailBossPresentation` fields and `Read` | `CombatStateData.ReadTailBossPresentation` | `TailBossPatternPublicationTests` | field overlay fields, events, Buffer publication checks |

Shared assembly files (Factory, ServiceKeys, Groups) are not touched.

## 8. Rejected alternatives

- **Display-only traits (Option B):** contradicts the plan decision, splits values between the stage spec and trait settings, and touches `TailBossBodyAdmission` and trait display counts.
- **Make `CombatStateData.TailBossPatternSpec` public:** leaks AI tuning fields and leaves View to copy the threshold rule.
- **Stamp patterns on `CharacterCombatFacts`:** the spec belongs to the stage; character facts take part in equality checks across Core and Buffer, so the change would spread widely.
- **Generic boss pattern catalog service:** speculative. Chapter 1 patterns already use traits.

## 9. Principle check

- **SSOT:** the threshold rule lives in `TailBossThresholds`; values come only from the pinned spec; consumption appears once.
- **SOLID:** facts are data; new pattern kinds add a key and a facts type without changing existing ones; AI-only fields stay out of the UI contract.
- **FW contracts:** read-only Buffer access at the existing boundary; no new service or Framework change.
- **Change locality:** changing a pattern number touches the stage asset only; adding a displayed value touches one facts property and one View token.

## 10. Decisions

| ID | Question | Recommendation |
|---|---|---|
| Q-BP1 | Publish through `TailBossPresentation` (A) or a separate read API (B)? | A |
| Q-BP2 | Remove `ConsumedThresholdPercents` in favour of `Thresholds` (A) or keep both (B)? | A |
| Q-BP3 | Key name and numbers `BossPatternKey` 10/20 (A) or tail-specific `TailBossPatternKey` (B)? | A |
| Q-BP4 | Include the HUD pattern status in the View proposal (A) or ability list only (B)? | A |
| Q-BP5 | UnitInfo placement: unit section append (A) or a new prefab section (B)? | A |
| Q-BP6 | View part: hand off to the View worker (A) or implement in this session on explicit instruction (B)? | A |

## 11. Implementation notes (2026-11-22)

- **Core (BP-a):** BP1–BP4 as designed. `BossPatternFacts` has a `private protected` constructor, so only the two sealed pattern types derive from it. The `maximumHealth <= 0` guard sits in the `TailSweepPatternFacts` constructor, which `Read` always builds. `CrossedThresholds` now reads `int` HP and calls `TailBossThresholds.IsCrossed`, keeping its early return.
- **Equivalence check:** `TailBossThresholdsTests` compares `IsCrossed` with the old hundredfold comparison for max HP 1–60, six percents and every before/after pair; no mismatch.
- **Verification:** Core + CoreIntegration batch run; only the two baseline failures remain, all 199 tail boss cases pass (plan §5.1).
- **Documents (BP-b):** the presentation contract now has a "Pattern facts for UI" section with §5's proposal and one acceptance check. It has not been sent.
- **No difference from the design** except the test fixture choice (boss max HP 15 to cover floored shares).
