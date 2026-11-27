# View handoff — repeat facility purchases and mercenary offers

## Integration status · 2026-11-27

The requested interaction is to keep the facility open after every purchase and complete the map node when the player selects **떠난다**. This covers consumable shops, mercenary recruitment and training. The approved recruitment rule allows several distinct hires per visit, one owned unit per definition, and up to two sub units per category. The [facility purchase design](../specs/2026-11-27-repeat-facility-purchases-design.md) gives the transaction examples.

**Core and recruitment content are implemented in the working tree. View integration is pending.** `ShopCommandExecutor` publishes one result per request. For `Purchase` and `PurchaseTraining`, inspect `PurchaseResult` and expect `CompletionResult == null`, including on success. Only `Complete` calls `CompleteShop`. While the visit is open, submit each intended purchase with a fresh request number and the same `ShopVisitContext`. Acknowledge the previous result with `RemoveCommandsThrough` before submitting the next one. [ShopService](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/ShopSystem/ShopService.cs) · [command executor](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/ShopSystem/ShopCommandExecutor.cs) · [Buffer publication](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/BufferSystems/Core/ShopTransactions.cs)

## Which mercenaries should appear?

Both recruitment nodes (1201 and 2202) reference `Shop_Unit`. Core reads the candidates, filters them against the owned roster, and samples up to three distinct eligible units. Display order can vary. The table gives the eligible set when entering with the selected main's starting roster. Names were matched through the unit definition GUID, numeric unit key and visual display name. [Recruitment candidates](../../../Assets/ProjectL/DataBaseSO/InGameGroup/Stage/Shop/Shop_Unit.asset) · [starting decks](../../../Assets/ProjectL/DataBaseSO/InGameGroup/Loadout/Item/PlayerLoadout_1.asset) · [offer planner](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/CoreSystem/CoreCaculator/Application/Shop/ShopOfferPlanner.cs)

| Selected main | Eligible offers with the starting roster |
|---|---|
| Akimbo (에블린) | 레베카, 찰리, 제시 |
| Sniper (클레어) | 와이엇, 웨이드, 레이븐 |

`Unit_SoulEater` (레베카, key 27) is now one of the six unique candidates. Sniper starts with 레베카, so the existing ownership filter excludes her from that roster's offers. Render the offers in Buffer order. Resolve each mercenary's name and art with `offer.CharacterKey`. Use `offer.OfferId` for purchase commands and recruitment availability. [레베카 unit](../../../Assets/ProjectL/DataBaseSO/InGameGroup/Unit/Item/Playerable/Unit_SoulEater.asset) · [visual](../../../Assets/ProjectL/DataBaseSO/ViewGroup/UnitVisual/Item/Playerable/UnitVisual_SoulEater.asset)

## Popup changes for the View worker

| Owner in `ViewSystem/StageMap/Shop` | Change |
|---|---|
| `ShopPopupController` | Remove the purchase-success transition to `_awaitingExit` and the warning about failed completion. Consume the matching result, play feedback once, refresh the model and release pending input. Submit `Complete` on **떠난다** and close on its accepted result. Preserve request number and visit matching, the pending-input lock and stale-visit handling. The development gold button can also be re-enabled for an open visit after a purchase. |
| `ShopPopupModelBuilder`, `ItemShopOfferContentBuilder`, `UnitShopOfferContentBuilder` | `CurrentShopData.HasPurchase` and `IsPurchased(offerId)` describe purchase history. A consumable can be bought again at the same displayed cost. For a unit card use `shop.IsRecruitmentUnavailable(offer.OfferId)` to disable hires blocked by ownership. `IsPurchased` distinguishes a hired card from a sibling blocked by the category cap. Read the current gold from `CurrencyReadSink.Amount`. Keep the remaining cards and their previews usable. |
| `TrainingPopupModelBuilder` | Keep unit and trait selection available. Use the latest `TrainingChoices` entry for the selected `(OwnedId, TraitKey)` to display the next rank and price and submit `ExpectedRank`. Today `FindOffer` prefers `TrainingPurchase`, a snapshot of the previous rank. Scope receipt feedback to the same unit and trait. At a terminal rank, disable that upgrade and keep the other valid choices accessible. |
| `ShopResultPolicy` and facility text | `ShopPurchaseRules` returns `OwnershipLimitReached` for a duplicate or full category. The current View falls through to `Mismatch` and closes. Keep the popup open on a roster-limit rejection, show a message accurate for both limits, and refresh availability. Reserve the completion-retry message for a failed **떠난다** request. |

The controller and model builders already submit commands through the shop View Buffer and receive the corresponding result. Keep that path for each click. The existing shop and training popup registrations can serve the new interaction. [View source files](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/InGameSystem/ViewSystem/StageMap/Shop) · [current visit read model](../../../Assets/ProjectL/Script/Systems/RuntimeSystem/BufferSystems/Current/CurrentShopData.cs)

## Core verification

Unity 6000.0.73f1 compiled the project and ran both EditMode assemblies `ProjectL.Tests.Core` and `ProjectL.Tests.CoreIntegration`. Of 8,343 cases, 8,317 passed, 26 were skipped and zero failed. All 104 cases in the ten checked shop, training and facility fixtures passed, including both production starter rosters, two distinct hires, duplicate rejection with gold remaining, repeated consumable grants, request replay, explicit exit and consecutive rank prices. All 39 `DataBaseAssetTests` cases also passed. A separate asset check resolved both recruitment nodes to the same six unique candidates. [Facility integration cases](../../../Assets/Tests/EditMode/CoreIntegration/RunGoldFacilityTests.cs) · [training integration cases](../../../Assets/Tests/EditMode/CoreIntegration/TrainingGroundPurchaseTests.cs)

## Unity acceptance checks for the View worker

1. Open recruitment with each main's starting roster. Check the names above as unordered sets at nodes 1201 and 2202. Later visits may show fewer units as the roster fills.
2. Enter with at least 1,200 gold and two eligible hires. Each costs 600 gold. Hire one, verify its card becomes unavailable, then hire a different one in the same popup. Verify one debit per hire, both grants, and continued access to **떠난다**. A rejected hire leaves gold and roster intact.
3. Buy the same consumable twice. Verify quantity rises twice, the balance refreshes after each purchase and double input while a request is pending produces only one grant. With insufficient funds, verify the popup stays open.
4. Train I → II → III on a trait that supports all three ranks. Verify both prices and the terminal state. Switch to another unit sharing that trait and verify its own rank and price.
5. Leave after zero purchases and after multiple purchases. The node completes once in both cases. These PlayMode checks remain with the View worker.
