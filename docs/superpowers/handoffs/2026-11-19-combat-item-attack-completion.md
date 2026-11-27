# Combat item effects — Money Bag settlement, View integration, and Unity checks (November 19, 2026)

For the combat View and Stage UI owners. Returning a sub to hand during initial deployment refunds its equipped item, including the Money Bag. At stage clear, only a living allied character on the field carrying a bag can earn its bonus. The Unity scene checks below await manual verification. [Implementation and verification record](../plans/2026-11-19-combat-item-effects-plan.md#final-review-fixes-and-regression)

## Balance and shop text

The InGame consumable item table supplies Whiskey (1), Roket (2), Rope (3), Lantern (4), Money Bag (5), Lucky Horseshoe (6), Water Bucket (7), Soup (8), Lucky Coin (9), and Mysterious Treasure Chest (10). The existing four asset identities are retained. The serialized name of Locket is `Roket`. Rope authors one affected faction turn of Bind. Soup costs 100 G and authors 30% healing. Lucky Horseshoe costs 350 G and authors 100% damage reduction. Lucky Coin costs 150 G and authors 1 survival HP. Money Bag costs 250 G and authors a 2× kill gold multiplier. Edit the effect on the InGame SO to tune an item. The exported spec supplies both combat values and the InGame description.

`ShopDefinitionAdapter` passes the resolved description into the configured offer. The shop card reads `ShopPurchaseSnapshot.ItemDescription` from that offer. Before adding any of keys 5–10 to a shop's candidate list, register a matching row with an icon in `ConsumableItemVisualDataTable`. The current View table contains only keys 1–4. When a new item is selected for sale, `ShopPopupViewFactory.FindItemIcon` throws `KeyNotFoundException` if the row is missing, and the card cannot open. [View item table](../../../Assets/ProjectL/DataBaseSO/ViewGroup/ConsumableItemVisual/ConsumableItemVisualDataTable.asset) · [Shop card builder](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/ViewSystem/StageMap/Shop/ItemShopOfferContentBuilder.cs) · [Shop icon lookup](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/ViewSystem/StageMap/Shop/ShopPopupViewFactory.cs)

## Combat publication

Read `CombatResultReadSink.TryGetLatest` and enumerate `CombatResult.Events`. Rope and Soup use event kind 31 and stage `AttackCompleted`. The consumed slot belongs to `HolderId`. `TargetId` identifies the actual effect recipient.

| Effect | Target and magnitude | Companion evidence |
| --- | --- | --- |
| Rope, `ItemActivationKind.Bind` | The nearest surviving directly hit enemy. A successful grant reports the duration in affected faction turns. | The target's `CombatTraitStateEvent` carries an item-origin Bind. An immune target spends the rope with magnitude zero. An existing Bind retained by stacking gives `DuplicateEffect` and zero. |
| Soup, `ItemActivationKind.Healing` | The holder. Magnitude is actual HP recovered after the cap. The item also spends when a qualifying hit yields zero recovery. | Positive recovery has its own health event. The item recovery claim references that activation and its actual recovery steps. A zero recovery has an empty claim. |

Only landed direct hits from hostile ordinary or player skill attacks qualify. Each Powder Blossom occurrence resolves independently. Damage redirected through Sacrifice counts for the recipient who actually took the hit. With Soup set to 25%, actual losses of 7 and 5 in one occurrence yield 3 HP before the holder's cap.

Repeated previews leave live slots and RNG untouched. Player skill forecasts retain their existing known-information policy. They use a public seed, so a Rope tie shown in a skill forecast can resolve to a different equally near target during execution.

Live battle entry derives the initial item seed once from the randomized Run ID and the battle sequence. The installed command state owns subsequent draws. A new battle at the same stage starts a fresh item stream. Independent first draws can coincide. Chest weights belong to the item SO. The stage timeline seed continues to serve its existing consumers. [Battle entry](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CombatSystem/BattleEntryService.cs)

## Incoming damage publication

For Lantern, a target listed only to report 0% splash receives no hit-triggered activation. Its equipped Lantern and Sheriff Badge remain available. A landed primary hit reduced to zero by the badge still spends the badge and activates the surviving holder's Lantern. Check the holder and event identity when playing item cues. [Direct hit settlement](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Application/Combat/AttackDirectDamageCalculator.cs)

Lucky Horseshoe and Lucky Coin use `CombatEventKind.ItemActivated` (31) and `ItemEventReason.Activated`. For each, `HolderId` and `TargetId` identify the recipient who actually took the hit. `DamageKind` and `DamageOrigin` connect the activation to that hit, including its attack group. An event may be present even when the hit has zero HP loss.

| Effect | Stage and magnitude |
| --- | --- |
| Lucky Horseshoe, `ItemActivationKind.DamageMitigation` | `BeforeDamage`. Magnitude is numeric damage prevented after the badge and before numeric shields. |
| Lucky Coin, `ItemActivationKind.LethalProtection` | `FinalHealthLoss`. Magnitude is HP loss prevented after numeric shields and Sacrifice protection. The health stream reports any remaining loss. At 1 HP, the coin can spend and prevent 1 HP of loss with no health event. |

## Faction turn end and barrier publication

The faction end resolves scheduled and occupancy effects first, then equipped items in entity ID order, then faction cleanup. If an item ends the battle, the stream ends with the standard terminal settlement.

Chest self-damage uses the numeric damage settlement and retains badge, barrier, and numeric shield protection in that order. Chest Defense effects last for the stage, including a return through reserve. Barrier charges follow the existing reserve and battle cleanup boundaries.

| Effect | Published facts |
| --- | --- |
| Water Bucket | `CharacterData.Items.WaterBucketOpposingTurnEnds` belongs to the equipped slot. Positive damage-related loss publishes `ItemDiscarded` with reason `DamageTaken`. After two opposing faction ends, the default bucket grants a numeric shield worth 50% of maximum HP and publishes `ItemActivated` at `FactionTurnEnd` with activation kind `Shield`. |
| Treasure Chest | `ItemActivated` at `FactionTurnEnd` reports `Healing`, `DefenseIncrease`, `BarrierGranted`, `SelfDamage`, or `DefenseOverride`. Magnitude is actual recovered HP, the Defense contribution, granted charges, actual HP lost, or the fixed Defense value respectively. Health changes have separate health evidence. |
| Barrier use | `CombatBarrierChargeConsumedEvent` (87) reports the prevented hit, the item origin, and the change to remaining charges. The paired trait state event carries the canonical before/after status. This occurs after badge and equipped mitigation and before numeric shield absorption. |

To identify a chest roll, read `ActivationKind` and `AppliedMagnitude` on the holder's published `CombatItemEvent`. Current playback passes only the item key and holder into the activation cue. A View that presents the five outcomes separately must use the published result. [Playback event mapping](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/ViewSystem/Combat/Playback/Ordering/CombatEventTypeTable.cs) · [Cue lookup](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/ViewSystem/Combat/Playback/Support/CombatCueSources.cs)

The field HUD and inspection panel can now describe an item-origin Defense increase. The chest contribution carries its battle-end lifetime and any positional contribution gets its own conditional line. Read final Defense from the existing effective Defense projection. Barrier charges and the Defense override are available in canonical `CharacterData.StatusEffects`. The HUD list reads `StatusEffectReadModel.Capture`, which currently omits those two keys. Showing their icons requires a read-model mapping as well as formatters and visuals. Barrier-use presentation also needs View registration. [Description formatter](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/ViewSystem/Combat/Display/Unit/CombatStatusDescriptionFormatter.cs) · [Status read model](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Application/Combat/StatusEffectReadModel.cs)

Movement confirmation checks the barrier state of route-effect recipients, including bystanders. If a charge changed after previewing a damaging tile, Core rejects the old context with `StaleContext`. View should show its existing reselect prompt and request a fresh preview. [Movement context comparison](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Application/Combat/MovementContextCalculator.cs)

## Victory gold publication

On headquarters or designated boss victory, Core checks each holder's final area, team, health and equipped slot before terminal cleanup. A living player unit on the field carrying a Money Bag qualifies for one team bonus. A holder in hand is ineligible even if an older input still contains an equipped bag. A new equip captures the team's cumulative kill gold at that moment. If several field holders qualify, Core chooses the highest multiplier, then the lowest equip-time gold baseline, then the lowest entity ID. A positive payout publishes one `CombatItemEvent` at `VictorySettlement` with kind `GoldBonus`, the holder ID, and the extra gold. A zero bonus emits no such event.

`CombatRewardSettlement.ItemBonusGold` is the extra amount in the current transaction. With a 2× bag, 40 G of post-equip kill gold already paid, and a 100 G clear reward, victory credits the wallet with 140 G (40 bonus + 100 clear). The receipt totals 180 G for the stage. [Settlement and wallet regression](../../../Assets/Tests/EditMode/CoreIntegration/CombatRewardPublicationTests.cs)

| Victory path | Current View behavior |
| --- | --- |
| Ordinary victory with a configured clear reward | `CombatEndUI` displays `CombatStateReadSink.Completion.Rewards.TotalGoldEarned`. A separate bonus line can read `ItemBonusGold` from the same receipt, alongside `KillGoldEarned` and `ClearGold`. The total already includes the bonus. |
| Ordinary victory without a configured clear reward | Core can credit a positive bonus and publish its activation. `Completion.Rewards` is null. The current ordinary victory screen throws `InvalidOperationException` when it tries to open. Use a configured reward for a playable result-screen check. |
| Final Run victory | `CombatEndUI` opens the ending summary. Its gold figure is `RunSummary.GoldSpent`. Inspect the settlement or available stage receipt to verify the Money Bag payout. |

[Combat result screen](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/GlobalSystem/UISystem/Screens/Stage/CombatEndUI.cs)

### Money Bag field eligibility and return to hand

During initial deployment, a right-click on a field sub returns it to hand. The return ends its equipment interval. Combat then alternates faction turns through the stage outcome.

| Deployment action | Core result | What View shows |
| --- | --- | --- |
| Drop Whiskey on the bag holder | `ReplaceItem` rejected with `MoneyBagLocked` | Keep the bag and inventory counts; show the lock notice. |
| Unequip the bag | `UnequipItem` rejected with `MoneyBagLocked` | Keep the slot occupied and show the same notice. |
| Right-click the sub, then place it again | A successful `ReturnUnit` clears the slot and its earning baseline and refunds one copy. Redeployment begins with the slot empty. | During playback, `ReturnedToHand` updates the holder's slot. After playback, the pack reads the published inventory snapshot. On redeployment the player can equip any available item. |
| Right-click the sub with a full hand | `ReturnUnit` is rejected with `ReserveFull`. | The sub stays on the field with the bag equipped. The pack count and earning interval stay intact. |

The inventory snapshot owns the quantity. The return event carries the slot change and requires no local increment. [Slot playback](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/ViewSystem/Combat/Playback/Handlers/CombatFactEventHandler.cs) · [Pack refresh](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/ViewSystem/Combat/Display/Hud/CombatHudSurfaces.cs)

Direct removal and replacement with a different item remain locked while the bag is equipped. Same-key replacement preserves the existing earning interval. Equipping a refunded bag starts a fresh interval. An empty slot, including one whose item already activated, refunds zero copies. Normal death and battle-end cleanup apply. Defeat and abandonment confer no bonus. [View drag and unequip](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/ViewSystem/Combat/Input/Interaction/CombatItemDragInteraction.cs) · [Core equipment and refund](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Application/Combat/Items/ItemEquipmentCalculator.cs)

## Combat pack and equipped-item tooltips

The pack tooltip (`PackUI.HoverEnter`) and the equipped-item tooltip (`FieldUnitPresenter.ItemStatus`) each read the View description. Both fall back to the numeric key when the View row is missing. An equipped Money Bag currently shows `5`. An existing Rope row can retain old text after balance tuning. The combat inventory publishes keys and counts, and a shop description is available only in the context of its offer. [Pack tooltip](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/GlobalSystem/UISystem/Screens/Stage/PackUI.cs) · [Equipped-item tooltip](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/ViewSystem/Combat/Display/Unit/FieldUnitPresenter.cs)

For the tooltip follow-up, publish the resolved InGame description by item key through the combat read contract and bind both tooltips to it. The View table owns icons and cues. After wiring, tune Soup's healing percentage in a test item and compare the tooltip before and after equipping it. Also check Rope's Bind duration and the equipped Money Bag description.

The Combat scene has eight pack slots. Each distinct positive-count item uses one slot, sorted by ascending item key. With all ten types in inventory, keys 1–8 are selectable in the pack. Lucky Coin (9) and Mysterious Treasure Chest (10) remain in the inventory snapshot and are omitted from the pack, which logs an overflow warning. For individual item checks, grant only the items under test. [Pack layout](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/GlobalSystem/UISystem/Screens/Stage/PackInventoryLayout.cs) · [Eight-slot design](../specs/2026-10-19-combat-pack-item-design.md)

## Unity Editor acceptance — pending

Use a development battle with the listed equipment and effects. To force the chest Defense result, use weights `0,1,0,0,0` on a test item definition. For the seed check use the five equal default weights. No combat-stage SO edit is needed.

| Check | Action in Unity | Observe |
| --- | --- | --- |
| Chest Defense tooltip | End the holder's faction turn with the forced Defense chest. Refresh the field HUD and select the holder. Repeat with an active Cohesion Defense contribution and after leaving its range. | The item line shows +5 until battle end. Only the positional line follows Cohesion eligibility. Effective Defense updates and the Console stays free of status-description exceptions. |
| Money Bag equip-time baseline | Set up an ordinary headquarters stage with a 100 G clear reward, a mine on a legal deployment cell, and a 40 G enemy within its blast radius. Place an ally that survives the blast and verify the team receives 40 G for the enemy's death. Then equip the default 2× bag. Keep the holder alive on the field. Clear once with no more kills and once with another 40 G kill before destroying headquarters. | First run gives zero bonus and a 140 G receipt. Second run gives a 220 G receipt (80 base + 40 bonus + 100 clear). Both base awards were paid before victory, so the second victory credits 140 G. Compare the screen total with the receipt and the wallet change. |
| Stale movement preview | Preview a route over a visible damaging tile with one chest barrier charge. In a controlled Editor scenario, spend the charge on a separate hit without HP loss before submitting the original movement context. Run once with the mover protected and once with a nearby blast recipient protected. | The old command is rejected and moves nobody. Re-selecting the route shows its revised HP consequence. If normal UI already refreshes the preview, submit the retained context through the development harness to exercise the rejection. |
| Lantern and 0% splash | Equip Lantern and a Sheriff Badge on both primary and adjacent enemy holders. Attack the primary with a 0% splash profile. Inspect slots, HP and playback. | Both can finish with unchanged HP. Only the primary spends the badge and Lantern and reduces the attacker's Defense. The adjacent unit keeps both; no Lantern cue should play for it. |
| First chest across battles | Start new battles with the same stage definition and equal weights. Equip one chest, inspect several previews, then end the holder's faction turn. Inspect the published `CombatItemEvent`. To cover all five outcomes deterministically, repeat with only one outcome weight enabled at a time. | Previews preserve the equipped chest and live RNG state. At turn end the chest spends once. Check `ActivationKind` and `AppliedMagnitude` against the outcome table above. Independent battles may roll the same result. Compare outcome-specific visuals once that View binding exists. |
| Money Bag return and victory | Equip the only bag on a sub during deployment. Try direct replacement or removal, then right-click the sub and win with it in hand after earning kill gold. Repeat with the sub redeployed and the bag explicitly re-equipped before the kills. | Direct edits show the lock notice. The return clears the slot and refunds one bag. The first victory awards only base and clear gold. In the second run, check the living field holder's single bonus and receipt. |
| Shop card for a new key | In a test shop, register the Money Bag View row and icon, then configure key 5 as the only item offer and open its card. | The card opens with the registered icon and the description from the published offer. |
| Pack capacity | Grant one of each key from 1 through 10 in a development inventory and open the combat pack. | The inventory holds all ten types. The pack shows keys 1–8 and logs the overflow. |

[Deployment mine kill setup](../../../Assets/Tests/EditMode/CombatStageRecordTests.cs) · [Money Bag return and payout regressions](../../../Assets/Tests/EditMode/CombatItemVictoryBonusTests.cs)
