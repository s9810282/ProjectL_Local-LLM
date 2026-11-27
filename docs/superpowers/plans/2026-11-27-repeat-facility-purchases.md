# Repeat facility purchases implementation plan

Implement the [facility purchase design](../specs/2026-11-27-repeat-facility-purchases-design.md) as one Core and content phase. Deliver the November 27 View handoff at the phase boundary.

1. Add `Unit_SoulEater` to `Shop_Unit.asset`. Resolve both stage roots, starter rosters and the six unit keys to verify the eligible sets.
2. Make `ShopCommandExecutor` publish one result per request. Only the explicit `Complete` command calls `CompleteShop`. Check that stale contexts, rejected purchases and repeated request numbers preserve state.
3. In `ShopService`, `ShopPurchaseRules`, `ShopTransactions` and `CurrentShopData`, separate purchase history from offer eligibility. Re-evaluate unit acquisition with `CharacterRosterRules`, publish which fixed recruitment offers a hire makes unavailable, and retain the existing debit and grant transaction. Exercise repeated item purchases, duplicate hires and the category limit.
4. Use current training choices after every purchase. Keep the latest receipt, the committed roster revision, and the prices fixed at entry. Check sequential ranks, terminal ranks, insufficient funds and stale rank requests. Keep the same visit when its development gold grant refreshes prices and availability.
5. Verify the changed source and assets against the design. Record the actual Core interfaces, verification evidence and pending popup work in the November 27 handoff.

All five tasks were completed. Unity Core and CoreIntegration EditMode verification passed with zero failures. The [November 27 View handoff](../handoffs/2026-11-27-repeat-purchases-and-mercenary-offers-view-handoff.md) contains the test counts, Buffer contract and remaining PlayMode checks.
