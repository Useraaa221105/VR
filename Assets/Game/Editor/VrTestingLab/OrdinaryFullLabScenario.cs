#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Podz.EditorLab
{
    public static partial class LabGameScenario
    {
        sealed partial class Runner
        {
            bool ordinaryFullRoute;
            bool OrdinarySafe => Steady && SaveSystem.VrLabProfileActive && !SaveSystem.VrLabProfileCheats
                && !DebugOverlay.TestMode && !Guide.God && D != null;

            IEnumerator OrdinaryFull()
            {
                ordinaryFullRoute = true;
                if (!OrdinarySafe)
                {
                    check("ordinary-full-isolation", false, "Requires ordinary isolated VR profile; cheats and God off.");
                    yield break;
                }
                check("ordinary-full-isolation", true, "Ordinary isolated VR profile; no debug actions.");
                yield return OrdinarySlime(true);
                if (!OrdinarySafe || !D.InDungeon || D.Level != 2)
                {
                    check("ordinary-full-floor-2", false, "The existing natural cave+trade route did not reach the ruins.");
                    yield break;
                }
                check("ordinary-full-floor-2", true, "Real trade and level 1 portal, no state writes.");
                if (!P.Has(ToolType.Hammer) || !P.Has(ToolType.Shield))
                {
                    check("ordinary-full-tools", false, "Hammer or shield was not purchased from the merchant.");
                    yield break;
                }
                int rootStock = Podz.Inventory.Fridge.Count(ItemId.MandrakeRoot);
                int roots = Podz.Inventory.Backpack.Count(ItemId.MandrakeRoot);
                yield return RuinsTestEntry("ordinary-mandrake", ItemId.MandrakeRoot,
                    m => m is Mandrake, (m, tool, result, until) => RuinsMandrakeFight((Mandrake)m, tool, result, until),
                    result => result.leafHeld && result.cut, true);
                bool packed = OrdinarySafe && Podz.Inventory.Backpack.Count(ItemId.MandrakeRoot) == roots + 1
                    && P.Right.Held == null && P.Left.Held == null;
                check("ordinary-full-ruins-hunt-and-bag", packed,
                    $"before={roots}; now={Podz.Inventory.Backpack.Count(ItemId.MandrakeRoot)}; actual Grip and backpack entry");
                if (!OrdinarySafe) yield break;
                // Continue scoring the progression even if a hunt assertion failed. If the hands
                // still hold something, release at the current pose before resuming locomotion.
                var l = frame.left; l.grip = 0f; l.trigger = 0f; l.stick = Vector2.zero; frame.left = l;
                var r = frame.right; r.grip = 0f; r.trigger = 0f; r.stick = Vector2.zero; frame.right = r;
                yield return Hold("ordinary-ruins-release-and-observe", .25f);
                Neutral();
                yield return Floor(true);
                if (!OrdinarySafe || !D.InDungeon || D.Level != 3)
                {
                    check("ordinary-full-floor-3", false, "Did not reach the fortress through the live ruins portal.");
                    yield break;
                }
                check("ordinary-full-floor-3", true, "Entered by virtual left stick after real Trigger on stair door.");
                yield return Floor(true);
                if (!OrdinarySafe || !D.InDungeon || D.Level != 4)
                {
                    check("ordinary-full-floor-4", false, "Did not reach the dragon through the live fortress portal.");
                    yield break;
                }
                check("ordinary-full-floor-4", true, "Entered by virtual left stick after real Trigger on stair door.");
                yield return DragonPhaseOneSmoke(true);
                var save = GameFlow.I?.Save;
                bool won = OrdinarySafe && !D.InDungeon && save != null && save.dragonDefeated && save.dragonScaleCollected;
                check("ordinary-full-victory-and-home", won,
                    $"normal profile; tavern={(!D.InDungeon)}; dragon={save?.dragonDefeated}; trophy={save?.dragonScaleCollected}");
                if (won)
                {
                    bool returnedLoot = packed && Podz.Inventory.Fridge.Count(ItemId.MandrakeRoot) == rootStock + 1
                        && Podz.Inventory.Backpack.Count(ItemId.MandrakeRoot) == 0;
                    check("ordinary-full-ruins-loot-returned", returnedLoot,
                        $"stock {rootStock}->{Podz.Inventory.Fridge.Count(ItemId.MandrakeRoot)}; remaining carried={Podz.Inventory.Backpack.Count(ItemId.MandrakeRoot)}; automatic delivery, no kitchen interaction.");
                    Shot("ordinary-full-tavern-after-victory");
                }
            }

            IEnumerator OrdinaryBuyLaterTools(GameObject panel)
            {
                var wanted = new[] { ToolType.Hammer, ToolType.Shield };
                int budget = 0;
                foreach (var t in wanted)
                {
                    var c = TradeCard(Tools.Name(t));
                    int price = c == null ? -1 : TradeNumber(c.transform.parent, "UnitPrice");
                    if (price <= 0) { check("ordinary-full-tools-price", false, $"Catalog price not found for {t}."); yield break; }
                    budget += price;
                }
                if (Wallet.Coins < budget)
                {
                    yield return TradePress(TradeButton("SellTab"), "ordinary-full-open-sell");
                    // Starter stock is visible on the normal Sell page. This is actual game trade,
                    // not a grant. Use only finite ingredients; the trophy is never sold.
                    var stocks = new[] { ItemId.DragonMeat, ItemId.MimicMeat, ItemId.BasiliskMeat, ItemId.MandrakeRoot,
                        ItemId.MushroomLegs, ItemId.SlimeJelly };
                    foreach (var id in stocks)
                    {
                        if (Wallet.Coins >= budget || !OrdinarySafe || TradePanel() != panel) break;
                        for (int i = 0; i < 4 && TradeButton("PagePrev")?.Interactable == true; i++)
                            yield return TradePress(TradeButton("PagePrev"), "ordinary-full-first-sell-page");
                        for (int i = 0; i < 4 && TradeCard(Items.Name(id)) == null && TradeButton("PageNext")?.Interactable == true; i++)
                            yield return TradePress(TradeButton("PageNext"), "ordinary-full-find-" + id);
                        var card = TradeCard(Items.Name(id));
                        int unit = card == null ? -1 : TradeNumber(card.transform.parent, "UnitPrice");
                        if (unit <= 0) continue;
                        int stock = Podz.Inventory.Fridge.Count(id);
                        int sell = Mathf.Min(stock, Mathf.CeilToInt((budget - Wallet.Coins) / (float)unit));
                        if (sell <= 0) continue;
                        yield return TradePress(card, "ordinary-full-select-" + id);
                        int q = TradeNumber(panel.transform, "Quantity");
                        for (int i = 0; i < sell + 7 && q > 0 && q < sell && OrdinarySafe; i++)
                        {
                            yield return TradePress(TradeButton("QuantityPlus"), "ordinary-full-quantity-" + id + "-" + i, true);
                            q = TradeNumber(panel.transform, "Quantity");
                        }
                        var confirm = TradeButton("ConfirmTrade");
                        bool selection = q == sell && TradeText(panel.transform, "SelectedName")?.text == Items.Name(id)
                            && confirm?.Label != null && confirm.Label.text == "Продать";
                        if (!selection) { check("ordinary-full-sell-selection-" + id, false, $"UI requested={sell}; actual={q}"); yield break; }
                        int wallet = Wallet.Coins;
                        yield return TradePress(confirm, "ordinary-full-confirm-sale-" + id);
                        bool traded = (Wallet.Coins == wallet + sell * unit && Podz.Inventory.Fridge.Count(id) == stock - sell);
                        check("ordinary-full-sale-" + id, traded,
                            $"Actual Trigger sale, stock {stock}->{Podz.Inventory.Fridge.Count(id)}; coins {wallet}->{Wallet.Coins}; starter stock is not fresh hunt loot.");
                        if (!traded) yield break;
                    }
                    yield return TradePress(TradeButton("BuyTab"), "ordinary-full-reopen-buy");
                }
                foreach (var t in wanted)
                {
                    if (!OrdinarySafe || TradePanel() != panel) yield break;
                    string title = Tools.Name(t);
                    var card = TradeCard(title);
                    int cost = card == null ? -1 : TradeNumber(card.transform.parent, "UnitPrice");
                    yield return TradePress(card, "ordinary-full-select-" + t);
                    var confirm = TradeButton("ConfirmTrade");
                    if (cost <= 0 || Wallet.Coins < cost || TradeNumber(panel.transform, "Quantity") != 1
                        || TradeText(panel.transform, "SelectedName")?.text != title || confirm?.Label == null || confirm.Label.text != "Купить")
                    {
                        check("ordinary-full-buy-" + t, false, $"price={cost}; coins={Wallet.Coins}; valid merchant selection required.");
                        yield break;
                    }
                    int wallet = Wallet.Coins;
                    yield return TradePress(confirm, "ordinary-full-confirm-buy-" + t);
                    bool bought = P.Has(t) && Wallet.Coins == wallet - cost;
                    check("ordinary-full-buy-" + t, bought, $"actual purchase; coins {wallet}->{Wallet.Coins}; price={cost}; tool={P.Has(t)}");
                    if (!bought) yield break;
                    Shot("ordinary-full-purchased-" + t);
                }
            }

            IEnumerator ApproachBeyondCaveStair(TransitionDoor door)
            {
                reached = false;
                var layout = D.Layout;
                int level = D.Level;
                if (!OrdinarySafe || layout == null || level < 2 || level > 3) yield break;
                int count = layout.Rooms.Count;
                int start = SlimeRoom(), finish = layout.Stairs;
                if (start < 0 || finish < 0 || finish >= count) yield break;

                DungeonSourcePlan plan = null;
                if (level == 2)
                {
                    plan = new DungeonSourcePlan { Floor = 2 };
                    OvergrownRuins.DescribeBlocksForEditor(plan);
                    if (plan.Rooms.Count != count) yield break;
                    var origin = D.RoomCenter(0) - Flat(plan.Rooms[0].center);
                    for (int i = 0; i < count; i++)
                        if (Flat(D.RoomCenter(i) - origin - plan.Rooms[i].center).magnitude > .12f) yield break;
                }
                else if (count != layout.Cells.Count) yield break;

                bool Linked(int a, int b)
                {
                    if (level == 3) return FortressEdge(layout, a, b, D.WorldRoot);
                    foreach (var e in plan.Edges) if ((e.x == a && e.y == b) || (e.x == b && e.y == a)) return true;
                    return false;
                }

                var parents = new int[count];
                for (int i = 0; i < count; i++) parents[i] = -1;
                parents[start] = start;
                var queue = new Queue<int>();
                queue.Enqueue(start);
                while (queue.Count > 0 && parents[finish] < 0)
                {
                    int here = queue.Dequeue();
                    for (int i = 0; i < count; i++)
                    {
                        if (parents[i] >= 0 || !Linked(here, i)) continue;
                        parents[i] = here; queue.Enqueue(i);
                    }
                }
                check($"ordinary-stairs-graph-l{level}", parents[finish] >= 0, $"live start={start}; stairs={finish}; level={level}");
                if (parents[finish] < 0) yield break;
                var path = new Stack<int>();
                for (int i = finish; i != start; i = parents[i]) path.Push(i);
                reached = true;
                int at = start;
                var stop = door.transform.TransformPoint(new Vector3(0, 0, -1.32f));
                while (path.Count > 0 && OrdinarySafe && D.Level == level)
                {
                    int next = path.Pop();
                    var a = D.RoomFlatBounds(at); var b = D.RoomFlatBounds(next);
                    var dir = Flat(b.center - a.center).normalized;
                    bool horizontal = Mathf.Abs(dir.x) > .5f;
                    var mouth = a.center + dir * ((horizontal ? a.extents.x : a.extents.z) - .55f);
                    var entrance = b.center - dir * ((horizontal ? b.extents.x : b.extents.z) - .60f);
                    yield return RouteLeg(mouth, $"ordinary-l{level}-room-{at}-mouth", at);
                    if (reached)
                        yield return RouteLeg(next == finish ? stop : entrance, $"ordinary-l{level}-walk-{at}-to-{next}");
                    check($"ordinary-l{level}-edge-{at}-{next}", reached, $"actual position={P.Feet}; hp={P.Health.HP:F1}");
                    Shot($"ordinary-l{level}-edge-{at}-{next}-" + (reached ? "ok" : "blocked"));
                    if (!reached) yield break;
                    at = next;
                }
            }
        }
    }
}
#endif
