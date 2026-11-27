# Repeat purchases during a facility visit

A player can make several purchases from the offers shown during one visit. The player chooses **Leave** to complete the node, including after zero purchases. A successful purchase refreshes the open screen with the new balance and choices.

| Facility | What the player can do in one visit |
|---|---|
| Item shop | Buy the same consumable repeatedly or switch items. Each accepted request grants one item at its displayed price. The visit keeps its original offers. |
| Mercenary recruitment | Hire different offered mercenaries. Buying one makes that mercenary unavailable. A hire that fills a sub category also makes the other offers in that category unavailable. Other eligible offers stay available. |
| Training ground | Train different units or traits, or train the same trait again if another rank exists and the player can pay. Show the current rank and the price of its next upgrade after each purchase. A trait that reaches its own maximum has no further upgrade. |

## Approaches and decision

The user chose multiple distinct hires per visit. `CharacterRosterRules.ValidateOwnership` already enforces one unit per definition and two sub units per category across the owned roster. This choice uses the same rule at recruitment and purchase. Allowing duplicate copies would change roster acquisition beyond these facilities.

## Core and View responsibilities

- Today `ShopCommandExecutor` completes the node on a successful purchase. Under this design `Purchase` and `PurchaseTraining` publish their own result. The existing `Complete` command completes the visit. The existing command number, visit identity and one-pending-request contract continue to protect against retries and late input.
- `ShopService`, `ShopPurchaseRules`, `ShopTransactions` and `CurrentShopData` currently treat any purchase as exhausting the visit. Eligibility should instead be evaluated for the selected offer against the latest balance, inventory, roster or trait rank. Publish eligibility changes for the fixed offers through the existing Buffer. Apply the debit, grant and updated visit together. A rejection leaves all three intact.
- The shop and training popup models currently lock every card after a purchase. Refresh them from the committed Buffer state. For training, use the live choice for the selected unit and trait when submitting the next expected rank. The previous receipt describes an earlier transaction. It can supply feedback but cannot supply the next command's rank or price.
- Keep the existing Job and popup input path. Future changes to roster limits belong in roster rules, and changes to rank eligibility belong in training rules. The popup consumes their results. The design requires no new service, scene or facility configuration.

## Acceptance examples

1. Buy one consumable twice with two distinct requests. Quantity increases by two and gold drops by two unit prices. Replaying either handled request has no additional effect. An unaffordable purchase leaves the visit open and the balance intact.
2. Hire A, attempt A again, then hire eligible B. Only A and B are granted and paid for. If A fills a category, a different unit from that category also becomes unavailable. A unit owned before entry counts toward both applicable limits.
3. Train a three-rank trait from I to II and then II to III in one visit. The second purchase uses the II-to-III price. A stale rank request has no effect. Switching to another unit with the same trait shows that unit's own rank and available upgrade.
4. Leave before buying and after multiple purchases. In both cases the node completes once. A request from that visit cannot purchase anything afterward.
