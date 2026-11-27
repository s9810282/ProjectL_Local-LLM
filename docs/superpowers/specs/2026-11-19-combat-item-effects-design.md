# Combat item effects under faction turns

Design for review, November 19, 2026. The source is the English transcription of *LIMDUSK Item Design Specification*, Ver0.3 (November 16), together with the subsequent decisions on faction turns, attack eligibility, gold, barrier charges, and SO balancing. The [implementation plan](../plans/2026-11-19-combat-item-effects-plan.md) owns sequencing and verification.

## Equipment and authoring

Use the existing combat-stage deployment command to transfer one inventory copy into a player character's single equipment slot. A manual return to hand during initial deployment clears the slot and refunds any equipped item once. The Money Bag blocks direct unequip and replacement while on the field. Returning its holder ends the earning interval; redeployment starts with an empty slot, and a fresh equip records the current kill-gold baseline. Combat continues in alternating faction turns until a terminal outcome. Enemy initial equipment continues through battle preparation. A qualifying event in combat automatically spends the equipped copy. Death and battle-end cleanup discard unused equipment without refund. Granted effects have their own state and lifetime after the slot has been spent.

The InGame item SO owns the price and numeric values in the catalog below. Its typed authoring payload exports an immutable effect specification. Resolve balance-sensitive description text from that same payload. Core publishes the result to consumers. View owns icons, sounds, and presentation. Today the shop consumes the published description, while the combat pack tooltip reads a separate View description. The handoff must identify this second consumer and the published description it should use. [Shop adapter](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/ShopSystem/ShopDefinitionAdapter.cs) · [Combat pack](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/GlobalSystem/UISystem/Screens/Stage/PackUI.cs)

## Item catalog

Prices and bold numbers are the initial SO values. Equipment capacity and single use are shared rules. For items triggered by an attack, an eligible attack is a hostile ordinary attack or player skill attack. Additional attacks, reactions, reflected damage, and hazards retain their own damage kinds.

| Item | Price | Trigger and result |
| --- | ---: | --- |
| Whiskey (위스키) | 100 G | Keep the current after-damage rule. Actual HP loss that leaves the holder alive at or below **50%** maximum HP restores **10%** maximum HP. It can trigger when the holder was already below the threshold. |
| Locket (로켓, serialized as `Roket`) | 150 G | At the existing pre-item step, an eligible hit of at least **20%** maximum HP reduces remaining damage by **50%**. Preserve the current threshold and rounding. |
| Rope (밧줄) | 200 G | At attack completion, select the nearest surviving enemy character directly hit, using contact positions and the existing seeded tie-break. Apply Bind for **1** affected faction turn through normal status admission. Bind restricts voluntary movement and allows attacking. Preserve keys and GUIDs when replacing the old priority effect. |
| Lantern (랜턴) | 200 G | A surviving holder struck by an eligible attack reduces the attacker's physical Defense by **5** for the battle. Preserve activation on a zero-damage hit and current duplicate-effect handling. |
| Money Bag (돈주머니) | 250 G | On headquarters or designated boss victory, a living allied unit carrying the bag on the field at the instant of victory qualifies the team for **2×** its eligible kill gold since equip. Any ally may finish the objective. Apply the team bonus once, including eligible kill gold from the winning action. Clear gold retains its full, original value. |
| Lucky Horseshoe (행운의 편자) | 350 G | Reduce one positive eligible hit by **100%** at the pre-item damage step. A hit already reduced to zero at that step preserves the item. |
| Water Bucket (물양동이) | 200 G | At the second completed opposing faction turn end (**2**), grant a numeric shield worth **50%** maximum HP. Actual damage-related HP loss while carrying the bucket discards it immediately, including loss during the holder's own turn. A completely absorbed hit preserves progress. |
| Soup (스프) | 100 G | After one eligible attack directly hits an enemy character, restore **30%** of the sum of actual HP lost by the directly hit enemies. Include killing hits and cap overkill at actual loss. Round down after summing. A qualifying hit spends the item even when actual recovery is zero. |
| Lucky Coin (행운의 동전) | 150 G | When an eligible hit would still deal lethal HP damage after protection and existing survival limits, leave the holder at **1 HP**. Consume the coin within that hit, ahead of death and Reconstruction. |
| Mysterious Treasure Chest (정체불명의 보물 상자) | 300 G | At the holder's faction turn end, including a skipped action, select one weighted outcome: heal **100%** maximum HP, add **5** physical Defense for the stage, grant **1** barrier charge, deal **70%** maximum HP as self-damage, or fix final physical Defense at **0** for the stage. Keep underlying modifiers intact. |

Chest weights are five editable nonnegative integers, initially **1, 1, 1, 1, 1**. A zero excludes that result and an all-zero configuration is invalid. On live battle entry, derive the initial item seed from the randomized run ID and the battle sequence and store it in the new battle's command state. Returning to the same stage in a new battle starts a fresh stream. Independent draws can repeat an outcome. Calculation and preview never reseed the live stream. The stage timeline seed continues to control its existing consumers.

Percentage-based HP amounts use integer floor rounding. Health changes respect the existing HP cap. A configured coin survival value above the holder's pre-hit HP cannot heal the holder.

## Damage and turn contracts

| Mechanic | Owner and settlement unit | Example |
| --- | --- | --- |
| Sheriff Badge | Held environment state spends the badge. The command records the protected recipient and attack group. A zero-damage attack can spend it. | One group with hits of 10, 10, 10 deals 0, 0, 0. |
| Chest barrier | The chest grants an item-origin charge status. At the common numeric damage boundary, one charge cancels one positive remaining occurrence. It persists after the chest is spent, until consumed or cleaned up. | The same hits against one charge deal 0, 10, 10. A zero-damage occurrence preserves the charge. |
| Bucket shield | Existing item-origin `ShieldStatus` holds an absorption budget. `ShieldStatusRules.Absorb` consumes that budget across occurrences. | With 15 shield, hits of 10 and 10 deal 0 and 5 HP damage. |

Preserve existing held defense first, then equipped pre-damage mitigation, then consume a chest charge if positive damage remains, then apply numeric shields. Evaluate the coin against the resulting lethal HP loss after any Sacrifice limit. Use actual settled loss for post-damage effects. Chest self-damage uses the numeric damage path as an item consequence and may be lethal. Existing bypass operations, including falls, explicit instant defeat, and direct HP-loss gimmicks, retain their own settlement. The bucket observes confirmed damage-related loss even on a bypass path. HP normalization on reserve return is a separate health operation. [Held defense](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Application/Combat/HeldEnvironmentEffects.cs) · [Damage application](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Application/Combat/CombatDamageApplication.cs) · [Existing item-origin shield fixture](../../../Assets/Tests/EditMode/ShieldStatusPolicyTests.cs)

Process turn-end items after scheduled and occupancy effects, before normal faction cleanup. Evaluate living field holders in stable entity order, reading the state left by the preceding step. Stop on a terminal outcome. Equipment, status, RNG, wallet, and inventory changes become live only when the computed transition is accepted. Previews use projected state.

## Scope and evidence

Core effects, InGame SO authoring, publication, and View handoff are in scope. Production shop placement, reward drop rates, View implementation, and artwork are separate content work. The catalog reflects the requested rules. SO weights initially equal, zero-heal Soup consumption, numeric chest self-damage, and positive-hit Horseshoe consumption are design defaults carried forward from review. Current behavior was inspected in source and existing fixtures. New behavior awaits implementation and runtime verification.
