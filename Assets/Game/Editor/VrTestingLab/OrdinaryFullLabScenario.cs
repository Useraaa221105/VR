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

            IEnumerator OrdinaryFull(bool includeSixHunts = false)
            {
                ordinaryFullRoute = true;
                if (!OrdinarySafe)
                {
                    check("ordinary-full-isolation", false, "Requires ordinary isolated VR profile; cheats and God off.");
                    yield break;
                }
                check("ordinary-full-isolation", true, "Ordinary isolated VR profile; no debug actions.");
                if (includeSixHunts)
                {
                    yield return OrdinaryMushroomThenStow();
                    if (!OrdinarySafe) yield break;
                    yield return OrdinaryUseCarriedElixir("ordinary-cave-between-hunts");
                }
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
                    $"before={roots}; now={Podz.Inventory.Backpack.Count(ItemId.MandrakeRoot)}; actual Grip and backpack entry; left held={P.Left.Held}; right held={P.Right.Held}");
                if (!OrdinarySafe) yield break;
                if (includeSixHunts)
                {
                    yield return OrdinaryFreeHands("ordinary-mandrake-keep-kit-before-basilisk");
                    yield return OrdinaryUseCarriedElixir("ordinary-ruins-before-basilisk");
                    yield return RuinsTestEntry("ordinary-basilisk", ItemId.BasiliskMeat, m => m is Basilisk,
                        (m, tool, result, until) => RuinsBasiliskFight((Basilisk)m, tool, result, until),
                        result => result.naturalPeck && result.acceptedNeck == 2 && result.bentHead, true);
                    if (!OrdinarySafe) yield break;
                    yield return OrdinaryFreeHands("ordinary-basilisk-keep-kit-before-stairs");
                    yield return OrdinaryUseCarriedElixir("ordinary-ruins-before-stairs");
                }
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
                if (includeSixHunts)
                {
                    yield return OrdinaryFortressHunt(false);
                    if (!OrdinarySafe) yield break;
                    yield return OrdinaryFreeHands("ordinary-armor-keep-kit-before-mimic");
                    yield return OrdinaryUseCarriedElixir("ordinary-fortress-between-hunts");
                    yield return OrdinaryFortressHunt(true);
                    if (!OrdinarySafe) yield break;
                    yield return OrdinaryFreeHands("ordinary-mimic-keep-kit-before-dragon");
                    yield return OrdinaryUseCarriedElixir("ordinary-fortress-before-dragon");
                }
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
                    bool returnedLoot = OrdinarySafe && Podz.Inventory.Fridge.Count(ItemId.MandrakeRoot) == rootStock + 1
                        && Podz.Inventory.Backpack.Count(ItemId.MandrakeRoot) == 0;
                    check("ordinary-full-ruins-loot-returned", returnedLoot,
                        $"stock {rootStock}->{Podz.Inventory.Fridge.Count(ItemId.MandrakeRoot)}; remaining carried={Podz.Inventory.Backpack.Count(ItemId.MandrakeRoot)}; automatic delivery, no kitchen interaction.");
                    Shot("ordinary-full-tavern-after-victory");
                }
            }


            // Separate opt-in scenario: the faster existing normal route remains callable
            // without repeating every hunt. Only genuine production capture events count.
            IEnumerator OrdinarySixHunts()
            {
                var wanted = new[] { MonsterKind.Slime, MonsterKind.Mushroom, MonsterKind.Mandrake,
                    MonsterKind.Basilisk, MonsterKind.Armor, MonsterKind.Mimic };
                var captured = new HashSet<MonsterKind>();
                void OnDeath(Monster creature, DeathReason why)
                {
                    if (OrdinarySafe && creature != null && why == DeathReason.Captured)
                        captured.Add(creature.Kind);
                }
                GameEvents.MonsterDied += OnDeath;
                try { yield return OrdinaryFull(true); }
                finally
                {
                    GameEvents.MonsterDied -= OnDeath;
                    var passed = new List<string>();
                    var missing = new List<string>();
                    foreach (var kind in wanted)
                    {
                        if (captured.Contains(kind)) passed.Add(kind.ToString());
                        else missing.Add(kind.ToString());
                    }
                    check("ordinary-six-distinct-captures", missing.Count == 0,
                        $"real Captured events, same normal save: {passed.Count}/6; confirmed=[{string.Join(", ", passed)}]; " +
                        $"unconfirmed=[{string.Join(", ", missing)}]; no debug selectors or inventory grants.");
                    ordinaryFullRoute = false;
                }
            }

            IEnumerator OrdinaryFreeHands(string key)
            {
                if (!OrdinarySafe) yield break;
                var left = P.Left.HeldTool;
                var right = P.Right.HeldTool;
                if (left != null && left.Home != null)
                    FortressHand(true, left.Home.position, P.Left.transform.rotation, 1f);
                if (right != null && right.Home != null)
                    RightHand(right.Home.position, true, grip: 1f);
                StickL(Vector2.zero);
                yield return Hold(key + "-move-held-tools-to-their-own-mounts", .15f);
                frame.left.grip = frame.right.grip = 0f;
                frame.left.trigger = frame.right.trigger = 0f;
                yield return Hold(key + "-release-grips-on-mounts", .18f);
                bool free = OrdinarySafe && P.Left.Held == null && P.Right.Held == null &&
                    (left == null || left.IsHome) && (right == null || right.IsHome);
                check(key + "-ordinary-hands-free", free, "Controllers released; held equipment retained in its own holster.");
                if (free) Neutral();
            }

            // Drink only bottles actually collected by walking, using the normal right B input.
            IEnumerator OrdinaryUseCarriedElixir(string key)
            {
                if (!OrdinarySafe || !D.InDungeon || DTime.Paused) yield break;
                for (int i = 0; i < 2 && OrdinarySafe && Elixirs.Count > 0 && P.Health.HP <= 80f; i++)
                {
                    StickL(Vector2.zero);
                    int before = Elixirs.Count; float hp = P.Health.HP;
                    frame.right.secondary = false;
                    yield return Hold(key + "-B-ready", .06f);
                    frame.right.secondary = true;
                    yield return Hold(key + "-drink-existing-elixir-by-B", .10f);
                    frame.right.secondary = false;
                    yield return Hold(key + "-release-B", .07f);
                    if (Elixirs.Count >= before) break;
                    check(key + "-normal-elixir-" + i, P.Health.HP > hp,
                        $"carried bottle {before}->{Elixirs.Count}; HP {hp:F1}->{P.Health.HP:F1}; actual right B button.");
                }
            }

            IEnumerator OrdinaryMushroomThenStow()
            {
                var seen = new HashSet<DungeonLoot>();
                foreach (var loot in DungeonLoot.All) if (loot != null && loot.Id == ItemId.MushroomLegs) seen.Add(loot);
                DungeonLoot fresh = null;
                void Observe(Monster creature, DeathReason why)
                {
                    if (!OrdinarySafe || creature is not Mushroom || why != DeathReason.Captured ||
                        creature.LastHuntDecision != "mushroom-caught" || D.WorldRoot == null) return;
                    foreach (var loot in DungeonLoot.All)
                    {
                        if (loot == null || loot.Id != ItemId.MushroomLegs || loot.Amount <= 0 ||
                            seen.Contains(loot) || !loot.transform.IsChildOf(D.WorldRoot)) continue;
                        fresh = loot;
                        break;
                    }
                }
                GameEvents.MonsterDied += Observe;
                try { yield return OrdinaryMushroom(); }
                finally { GameEvents.MonsterDied -= Observe; }
                if (!OrdinarySafe || !D.InDungeon || D.Level != 1) yield break;

                int before = Podz.Inventory.Backpack.Count(ItemId.MushroomLegs);
                var tool = P.Right.HeldTool;
                if (fresh != null && tool != null && tool.Type == ToolType.Net && P.Left.Held == null)
                {
                    int count = fresh.Amount;
                    // Exercise the new one-handed stow guard while a genuine caught mushroom is present.
                    if(System.Array.Exists(tool.GetComponentsInChildren<MonoBehaviour>(),c=>c!=null&&c.GetType().Name=="CapturedNetVisual")&&P.Tools.TryGetValue(ToolType.Spatula,out var spatula)&&spatula.IsHome)
                    {
                        FortressHand(true,spatula.Home.position,P.Offset.rotation,0f);
                        yield return Hold("loaded-net-left-grip-ready",.08f);
                        FortressHand(true,spatula.Home.position,P.Offset.rotation,1f);
                        yield return Hold("loaded-net-left-grip",.14f);
                        var l=frame.left;l.primary=true;frame.left=l;yield return Hold("loaded-net-open-X",.15f);
                        l.primary=false;frame.left=l;yield return Hold("loaded-net-neutral",.16f);
                        var button=MenuLabel("Gear","Убрать (курок)");
                        if(button!=null)
                        {
                            var q=button.transform.position;RightHand(q,false,0,1);yield return Hold("loaded-net-aim",.16f);
                            bool active=System.Array.Exists(tool.GetComponentsInChildren<MonoBehaviour>(),c=>c!=null&&c.GetType().Name=="CapturedNetVisual");bool occupied=P.Left.HeldTool==spatula;
                            RightHand(q,false,1,1);yield return Hold("loaded-net-stow-attempt",.12f);
                            bool preserved=fresh!=null&&fresh.Amount==count&&Podz.Inventory.Backpack.Count(ItemId.MushroomLegs)==before;
                            check("ordinary-loaded-net-stow-no-loss",preserved&&occupied&&(!active||P.Right.HeldTool==tool),$"visual active={active}; other hand occupied={occupied}; same loot={preserved}; net retained={P.Right.HeldTool==tool}");
                            Shot("loaded-net-stow");
                            RightHand(q,false,0,1);yield return Hold("loaded-net-trigger-release",.08f);
                        }
                        if(GameMenu.GearOpen){l=frame.left;l.primary=true;frame.left=l;yield return Hold("loaded-net-close-X",.15f);l.primary=false;frame.left=l;}
                        if(P.Left.HeldTool==spatula){FortressHand(true,spatula.Home.position,P.Offset.rotation,1f);yield return Hold("loaded-net-return-spatula",.12f);FortressHand(true,spatula.Home.position,P.Offset.rotation,0f);yield return Hold("loaded-net-release-spatula",.15f);}
                        if(P.Right.HeldTool!=tool&&tool.IsHome){RightHand(tool.Home.position,true,grip:0);yield return Hold("loaded-net-regrip-ready",.15f);RightHand(tool.Home.position,true,grip:1);yield return Hold("loaded-net-regrip",.2f);}
                    }
                    yield return StoreJelly(fresh, tool);
                    check("ordinary-mushroom-original-legs-packed",
                        Podz.Inventory.Backpack.Count(ItemId.MushroomLegs) == before + count,
                        $"original live legs; {before}->{Podz.Inventory.Backpack.Count(ItemId.MushroomLegs)}; Grip and backpack mouth");
                }
                if (OrdinarySafe) yield return OrdinaryFreeHands("ordinary-mushroom-keep-kit-before-slime");
            }

            IEnumerator OrdinaryFortressHunt(bool mimic)
            {
                string key = mimic ? "ordinary-mimic" : "ordinary-living-armor";
                if (!OrdinarySafe || !FortressLive || !P.Has(ToolType.Hammer) || !P.Has(ToolType.Shield))
                {
                    check(key + "-setup", false, "Requires real previous portal and purchased hammer/shield.");
                    yield break;
                }
                if (P.Left.Held != null || P.Right.Held != null) yield return OrdinaryFreeHands(key);
                if (!OrdinarySafe || !FortressLive || !P.Tools.TryGetValue(ToolType.Hammer, out var hammer) ||
                    hammer == null || !hammer.IsHome || hammer.Tip == null || P.Right.Held != null ||
                    P.Left.Held != null)
                {
                    check(key + "-hammer-grip", false, "Purchased hammer not at its actual mount, or hands occupied.");
                    yield break;
                }
                Neutral();
                RightHand(hammer.Home.position, true, grip: 0f);
                yield return FortressFrames(key + "-right-palm-at-owned-hammer", 10);
                RightHand(hammer.Home.position, true, grip: 1f);
                yield return FortressFrames(key + "-right-grip-owned-hammer", 9);
                bool held = P.Right.HeldTool == hammer && hammer.Holder == P.Right;
                check(key + "-hammer-grip", held, "Bought earlier through the ordinary shop, gripped with controller.");
                if (!held) yield break;

                FortressRestHammer(1.59f);
                var kind = mimic ? MonsterKind.Mimic : MonsterKind.Armor;
                var tried = new HashSet<int>();
                var details = new List<string>();
                float deadline = Time.realtimeSinceStartup + (mimic ? 90f : 61f);
                for (int i = 1; i <= 2 && OrdinarySafe && FortressLive && Time.realtimeSinceStartup < deadline; i++)
                {
                    int start = D.RoomIndexAt(P.Feet);
                    if (start < 0) start = SlimeRoom();
                    var parents = FortressRouteParents(start);
                    if (parents == null) break;
                    int room = -1;
                    float best = float.PositiveInfinity;
                    Monster target = null;
                    foreach (var m in MonsterRegistry.Alive)
                    {
                        if (m == null || m.Kind != kind || !m.Initialized || m.Dead || tried.Contains(m.Id) ||
                            FortressZone(m, mimic ? Zone.Lid : Zone.Body) == null) continue;
                        int index = D.RoomIndexAt(m.transform.position);
                        int hops = SlimeHops(index, start, parents);
                        if (hops < 0) continue;
                        float rank = hops * 38f + Flat(m.Center - P.Feet).magnitude;
                        if (mimic)
                            foreach (var other in MonsterRegistry.Alive)
                                if (other != null && other != m && !other.Dead && Flat(other.Center - m.Center).sqrMagnitude < 9f)
                                    rank += 24f;
                        if (hops == 0 && Rays.Blocked(P.HeadPos, m.Center, P.transform)) rank += 12f;
                        if (rank >= best) continue;
                        best = rank; target = m; room = index;
                    }
                    if (target == null) break;
                    int id = target.Id; tried.Add(id);
                    var obs = new FortressProof { nativeBaseline = FortressHits(target) };
                    yield return FortressWalkRooms(start, room, parents);
                    if (!reached || target == null || target.Dead)
                    {
                        details.Add($"attempt={i}; ID={id}; destination={room}; route failed at {P.Feet}");
                        continue;
                    }
                    yield return FortressFight(target, mimic, hammer, obs,
                        Mathf.Min(deadline, Time.realtimeSinceStartup + (mimic ? 44f : 29f)));
                    string detail = $"attempt={i}; ID={id}; room={room}; {obs.Detail}";
                    if (obs.defeat == DeathReason.Captured && obs.gripped && obs.reward > 0)
                    {
                        bool mechanics = obs.NativeThreeContacts && (!mimic || obs.tap);
                        check(key + "-normal-swing-and-window", mechanics, detail);
                        check(key + "-normal-grip-capture-fresh-loot", true, detail);
                        for (int n = 0; n < 8 && FortressLive; n++)
                        {
                            SlimeLook(obs.drop); FortressSend(key + "-look-at-genuine-drop");
                            yield return null;
                        }
                        Shot(key + "-fresh-drop");
                        yield return FortressFrames(key + "-fresh-drop-evidence", 8);
                        yield break;
                    }
                    details.Add(detail);
                    if (OrdinarySafe && P.Left.Held != null)
                    {
                        frame.left.grip = 0f;
                        yield return FortressFrames(key + "-release-left-before-retry", 8);
                    }
                }
                check(key + "-normal-grip-capture-fresh-loot", false,
                    details.Count > 0 ? string.Join(" | ", details) : "No reachable selected target in the real generated fortress.");
            }
            IEnumerator OrdinaryBuyLaterTools(GameObject panel)
            {
                var wanted = new[] { ToolType.Hammer, ToolType.Shield };
                const int potionTarget=10; int budget=potionTarget*30;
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
                if(OrdinarySafe&&TradePanel()==panel)
                {
                    const string potionTitle="Лечебное зелье";
                    for(int i=0;i<4&&TradeCard(potionTitle)==null&&TradeButton("PageNext")?.Interactable==true;i++)
                        yield return TradePress(TradeButton("PageNext"),"ordinary-full-find-potion");
                    var potion=TradeCard(potionTitle);
                    int potionPrice=potion==null?-1:TradeNumber(potion.transform.parent,"UnitPrice");
                    yield return TradePress(potion,"ordinary-full-select-potion");
                    int quantity=TradeNumber(panel.transform,"Quantity");
                    for(int i=0;i<12&&quantity>0&&quantity<potionTarget&&OrdinarySafe;i++)
                    {yield return TradePress(TradeButton("QuantityPlus"),"ordinary-full-potion-plus",true);quantity=TradeNumber(panel.transform,"Quantity");}
                    var confirm=TradeButton("ConfirmTrade");int wallet=Wallet.Coins;int count=Elixirs.Count;
                    bool potionDetails=TradeText(panel.transform,"TradeStatus")?.text?.Contains($"+{Elixirs.Heal:0} здоровья")==true;
                    if(quantity==potionTarget&&potionPrice==30&&potionDetails&&TradeText(panel.transform,"SelectedName")?.text==potionTitle&&confirm?.Interactable==true)
                    {
                        yield return TradePress(confirm,"ordinary-full-buy-potions");
                        check("ordinary-full-buy-potions",Elixirs.Count==count+quantity&&Wallet.Coins==wallet-quantity*30,$"bottles={count}->{Elixirs.Count}; coins={wallet}->{Wallet.Coins}");
                        Shot("ordinary-full-potions-purchased");
                    }
                    else check("ordinary-full-buy-potions",false,$"quantity={quantity}; coins={wallet}; card={potion!=null}");
                }
            }


            // Floor -2 transition 2↔3: only the virtual driver changes. A real tracked stick
            // still moves the unmodified capsule; no monster, collider, or scene is modified.
            bool RuinsCorridorReady => RuinsLive && SaveSystem.VrLabProfileActive && D.Layout != null
                && D.Layout.Rooms.Count > 3 && D.WorldRoot != null;

            sealed class RuinsCorridorEvidence
            {
                public int replans;
                public string blocker = "none", plan = "straight";
                public string ToText() => $"replans={replans}; last centerline block={blocker}; last plan={plan}";
            }

            string RuinsCorridorBlocker(Vector3 feet, Vector3 delta)
            {
                if (P.Health.Has(Status.Petrified)) return "Petrified; movement intentionally ignored";
                if (P.Health.Has(Status.Stunned)) return "Stunned; movement intentionally ignored";
                if (delta.sqrMagnitude < .01f) return "near destination";
                Collider nearest = null;
                float distance = float.PositiveInfinity;
                foreach (var hit in Physics.SphereCastAll(feet + Vector3.up * .72f, .25f,
                    delta.normalized, Mathf.Min(1.05f, delta.magnitude), ~0, QueryTriggerInteraction.Ignore))
                {
                    if (hit.collider == null || hit.collider.transform.IsChildOf(P.transform) || hit.distance >= distance) continue;
                    nearest = hit.collider;
                    distance = hit.distance;
                }
                if (nearest == null) return "no solid collider in mid-body probe";
                var m = nearest.GetComponentInParent<Monster>();
                return m != null ? $"{m.Kind}#{m.Id} ({nearest.name}), {distance:F2} m" :
                    $"{nearest.name}, {distance:F2} m";
            }

            static readonly float[] RuinsCorridorLaneOffsets = { 0f, .55f, -.55f, .89f, -.89f };

            IEnumerator RuinsCorridorLeg(Vector3 goal, Vector3 lateral, System.Func<bool> arrived, string tag,
                float deadline, RuinsCorridorEvidence evidence)
            {
                reached = false;
                Vector3 sample = P.Feet;
                float sampleAt = Time.time;
                int nextLane = 0, index = 0;
                List<Vector3> waypoints = null;
                bool moving = false;
                while (RuinsCorridorReady && Time.realtimeSinceStartup < deadline)
                {
                    if (arrived()) { reached = true; break; }
                    var feet = P.Feet;
                    var direct = Flat(goal - feet);
                    bool statusBlocksMove = P.Health.MoveMultiplier <= .01f;
                    var point = goal;
                    if (waypoints != null)
                    {
                        while (index < waypoints.Count && Flat(waypoints[index] - feet).magnitude < .135f) index++;
                        if (index < waypoints.Count) point = waypoints[index];
                    }

                    if (statusBlocksMove)
                    {
                        evidence.blocker = RuinsCorridorBlocker(feet, direct);
                        sample = feet;
                        sampleAt = Time.time;
                        moving = false;
                    }
                    else if (Time.time - sampleAt >= .43f)
                    {
                        bool stalled = moving && Flat(feet - sample).magnitude < .105f;
                        sample = feet;
                        sampleAt = Time.time;
                        if (stalled)
                        {
                            evidence.blocker = RuinsCorridorBlocker(feet, direct);
                            evidence.replans++;
                            // Probe a grounded, capsule-clear detour from the feet as they are NOW.
                            // The authored room centres don't account for idle NPCs that turn solid
                            // while attacking, or for starting off the ideal corridor centreline.
                            var lane = RuinsCorridorLaneOffsets[nextLane++ % RuinsCorridorLaneOffsets.Length];
                            waypoints = BuildHallPath(feet, goal + lateral * lane, out string why);
                            evidence.plan = $"lane={lane:F2}; nodes={waypoints?.Count ?? 0}; {why}";
                            index = 0;
                            if (waypoints != null)
                            {
                                while (index < waypoints.Count && Flat(waypoints[index] - feet).magnitude < .135f) index++;
                                if (index < waypoints.Count) point = waypoints[index];
                            }
                        }
                    }

                    // Look below a basilisk's eyes, but do not modify attack or petrification.
                    var delta = Flat(point - feet);
                    if (delta.sqrMagnitude >= .01f) SlimeLook(feet + delta + Vector3.up * .58f);
                    if (!statusBlocksMove && delta.sqrMagnitude >= .0064f)
                    {
                        SlimeSteer(delta, Mathf.Clamp(delta.magnitude * 2.6f, .26f, .98f));
                        moving = true;
                    }
                    else { StickL(Vector2.zero); moving = false; }
                    SlimeInput(tag + (statusBlocksMove ? "-wait-status" : waypoints != null ? "-replanned" : "-centerline"));
                    yield return null;
                }
                StickL(Vector2.zero);
                yield return RuinsFrames(tag + "-verify-after-release", 5);
                reached = RuinsCorridorReady && arrived();
            }

            IEnumerator RuinsCorridorTraverse(int from, int to, string tag)
            {
                reached = false;
                if (!RuinsCorridorReady || (from != 2 || to != 3) && (from != 3 || to != 2)) yield break;
                var a = D.RoomFlatBounds(from);
                var b = D.RoomFlatBounds(to);
                var forward = Flat(b.center - a.center).normalized;
                var lateral = Vector3.Cross(forward, Vector3.up);
                var entrance = b.center - forward * (Mathf.Abs(forward.x) > .5f ? b.extents.x : b.extents.z);
                var exit = a.center + forward * (Mathf.Abs(forward.x) > .5f ? a.extents.x : a.extents.z);
                var before = exit - forward * .58f;
                var after = entrance + forward * .72f;
                var source = P.Feet;
                float hp = P.Health.HP;
                var evidence = new RuinsCorridorEvidence();
                bool AtMouth()
                {
                    var offset = Flat(P.Feet - exit);
                    return Mathf.Abs(Vector3.Dot(offset, lateral)) <= .86f &&
                        Vector3.Dot(offset, forward) >= -.93f;
                }
                bool Arrived()
                {
                    var offset = Flat(P.Feet - entrance);
                    // Real room membership AND capsule center past its doorway. The previous
                    // 20-cm point test incorrectly rejected x=1034.44,z=19.75 inside room 3.
                    return D.RoomIndexAt(P.Feet) == to && Vector3.Dot(offset, forward) >= .36f &&
                        Mathf.Abs(Vector3.Dot(offset, lateral)) <= 1.07f;
                }
                RuinsHeight(1.53f);
                yield return RuinsCorridorLeg(before, lateral, AtMouth, tag + "-approach", Time.realtimeSinceStartup + 26f, evidence);
                if (reached)
                    yield return RuinsCorridorLeg(after, lateral, Arrived, tag + "-cross", Time.realtimeSinceStartup + 15f, evidence);
                check(tag, reached, $"actual feet {source} -> {P.Feet}; room={D.RoomIndexAt(P.Feet)}; HP {hp:F1}->{P.Health.HP:F1}; " +
                    evidence.ToText() + "; no teleport/collision changes");
                Shot(tag + (reached ? "-passed" : "-blocked"));
            }

            IEnumerator TestRuinsCorridor()
            {
                if (!SaveSystem.VrLabProfileActive || !SaveSystem.VrLabProfileCheats || !DebugOverlay.TestMode || Guide.God)
                {
                    check("ruins-corridor-profile", false, "Requires fresh isolated test profile, God OFF.");
                    yield break;
                }
                yield return AssistedSetup(FixtureAction.GrantKit,0, "ruins-corridor-test-setup-kit",
                    () => P.Has(ToolType.Cleaver), () => "Test setup through the real VR button only.");
                if (!reached) yield break;
                yield return AssistedSetup(FixtureAction.EnterFloor,2, "ruins-corridor-test-setup-floor",
                    () => RuinsCorridorReady, () => "Test setup entered floor 2 through the real VR button; God OFF.");
                if (!reached) yield break;
                Neutral();
                var parents = new[] { 0, 0, 1, -1, -1, -1, -1, -1 };
                yield return RuinsRoute(0, 2, parents, Time.realtimeSinceStartup + 43f, "ruins-corridor-walk-to-room-2");
                check("ruins-corridor-test-start-room", reached, $"feet={P.Feet}; start room index={D.RoomIndexAt(P.Feet)}");
                if (!reached) yield break;

                int passes = 0;
                for (int pass = 1; pass <= 3 && RuinsCorridorReady; pass++)
                {
                    if (pass > 1)
                    {
                        yield return RuinsCorridorTraverse(3, 2, $"ruins-corridor-reset-return-{pass}");
                        if (!reached) break;
                        // Come back to the western side of room 2. Otherwise pass 2/3 would
                        // begin past the early 1014.04 obstruction instead of retesting it.
                        var room = D.RoomFlatBounds(2);
                        var restart = new Vector3(room.min.x + .95f, room.center.y,
                            room.center.z + (pass == 2 ? .55f : -.55f));
                        var reposition = new RuinsCorridorEvidence();
                        yield return RuinsCorridorLeg(restart, Vector3.forward,
                            () => D.RoomIndexAt(P.Feet) == 2 && Flat(P.Feet - restart).magnitude <= .33f,
                            $"ruins-corridor-reset-start-{pass}", Time.realtimeSinceStartup + 25f, reposition);
                        if (!reached)
                        {
                            check($"ruins-corridor-reset-start-{pass}", false, $"{P.Feet}; {reposition.ToText()}");
                            break;
                        }
                    }
                    yield return RuinsCorridorTraverse(2, 3, $"ruins-corridor-2-to-3-pass-{pass}");
                    if (!reached) break;
                    passes++;
                }
                check("ruins-corridor-three-real-crossings", passes == 3,
                    $"Completed forward crossings: {passes}/3; reverse movement and repositioning used normal input; God OFF.");
            }
            // Room 6 (the Well) only. The runner navigates around the actual current bodies
            // and visible peck cue. The game still owns all tracking, collisions, damage and progress.
            static readonly float[] WellRoom6EscapeAngles = { 0f, 90f, -90f, 45f, -45f, 135f, -135f, 180f };
            IEnumerator ApproachRuinsRoom6NorthMouth(Vector3 mouth, Bounds room)
            {
                const string label = "ordinary-l2-room-6-mouth-room-detour";
                const float exact = .20f;
                reached = false;
                var cc = P.GetComponentInChildren<CharacterController>();
                var limiterMethod = typeof(PlayerRig).GetMethod("LimitMonsterStep",
                    System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                if (cc == null || limiterMethod == null)
                {
                    check("ordinary-l2-room-6-bounded-approach", false, "Missing native capsule/body-limit reader; did not drive.");
                    yield break;
                }
                // This call is read-only: PlayerRig scans registered bodies and returns a by-value Vector3.
                var nativeBody = (System.Func<Vector3, Vector3, Vector3>)limiterMethod.CreateDelegate(
                    typeof(System.Func<Vector3, Vector3, Vector3>), P);
                var casts = new RaycastHit[32];
                var touches = new Collider[32];
                var first = P.Feet;
                float hp = P.Health.HP, damage = P.Health.TotalDamage;
                int begin = Time.frameCount, planned = 0, dodges = 0, avoidanceFrames = 0, stalls = 0,
                    bodyReadings = 0, architectureReadings = 0, inputFrames = 0, still = 0, node = 0, status = 0;
                float end = Time.realtimeSinceStartup + 75f, deadlineForDodge = 0f, nextDodge = 0f, nextPlan = 0f;
                Vector3 sample = first, dodgeStart = first;
                Vector3? escape = null, rejectedWaypoint = null;
                var usedEscapes = new List<Vector3>(8);
                List<Vector3> waypoints = null;
                string diagnostic = "none", lastBlocker = "none", lastThreat = "none";
                bool pushed = false;
                bool InRoom() => OrdinarySafe && D.InDungeon && D.Level == 2 && D.RoomIndexAt(P.Feet) == 6;
                bool Arrived() => InRoom() && Flat(P.Feet - mouth).sqrMagnitude <= exact * exact;
                Vector3 Ground(Vector3 p) => new Vector3(p.x, room.center.y, p.z);
                bool Inside(Vector3 p) => p.x >= room.min.x + .26f && p.x <= room.max.x - .26f &&
                    p.z >= room.min.z + .26f && p.z <= room.max.z - .26f;
                bool Solid(Collider c) => c != null && c.enabled && !c.isTrigger && !c.transform.IsChildOf(P.transform) &&
                    !Physics.GetIgnoreLayerCollision(cc.gameObject.layer, c.gameObject.layer) && !Physics.GetIgnoreCollision(cc, c);
                string ColliderName(Collider c) => c != null ? c.transform.parent?.name + "/" + c.name : "none";
                // Directional pure preview, not a call to Move (no physics or actor state changes).
                float Kept(Vector3 at, Vector3 dir, float step)
                {
                    var requested = dir * step;
                    return Vector3.Dot(Flat(nativeBody(at, requested)), dir) / step;
                }
                void Capsule(Vector3 at, out Vector3 lower, out Vector3 upper, out float radius)
                {
                    var s = cc.transform.lossyScale;
                    radius = Mathf.Max(.035f, cc.radius * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.z)) - .5f * cc.skinWidth);
                    float edge = Mathf.Max(0f, cc.height * Mathf.Abs(s.y) * .5f - radius);
                    var center = cc.transform.TransformPoint(cc.center) + at - P.Feet + Vector3.up * .016f;
                    lower = center - cc.transform.up * edge;
                    upper = center + cc.transform.up * edge;
                }
                bool WorldCast(Vector3 from, Vector3 direction, float distance, out string hitName)
                {
                    hitName = "none";
                    Capsule(from, out var a, out var b, out float r);
                    int n = Physics.CapsuleCastNonAlloc(a, b, r, direction, casts, distance, ~0, QueryTriggerInteraction.Ignore);
                    if (n == casts.Length) { hitName = "capsule sweep saturated"; return true; }
                    float closest = float.PositiveInfinity;
                    for (int i = 0; i < n; i++)
                    {
                        var hit = casts[i];
                        if (!Solid(hit.collider) || Vector3.Dot(hit.normal, direction) > -.15f || hit.distance >= closest) continue;
                        closest = hit.distance;
                        hitName = ColliderName(hit.collider) + $" @{closest:F3}";
                    }
                    return closest != float.PositiveInfinity;
                }
                bool ClearLine(Vector3 from, Vector3 to)
                {
                    var delta = Flat(to - from);
                    float len = delta.magnitude;
                    if (len < .06f || !Inside(to) || WorldCast(from, delta / len, len, out _)) return false;
                    int segments = Mathf.CeilToInt(len / .24f);
                    for (int i = 1; i <= segments; i++)
                    {
                        var point = Ground(from + delta * (i / (float)segments));
                        if (!Inside(point)) return false;
                        int n = Physics.RaycastNonAlloc(point + Vector3.up * .30f, Vector3.down, casts, .50f, ~0,
                            QueryTriggerInteraction.Ignore);
                        if (n == casts.Length) return false;
                        Collider support = null;
                        float supportGap = .17f;
                        for (int j = 0; j < n; j++)
                        {
                            var hit = casts[j];
                            float gap = Mathf.Abs(hit.point.y - point.y);
                            if (Solid(hit.collider) && hit.normal.y >= .65f && gap < supportGap)
                            { support = hit.collider; supportGap = gap; }
                        }
                        if (support == null || Kept(Ground(from + delta * ((i - 1f) / segments)), delta / len,
                            Mathf.Max(.03f, len / segments)) < .80f) return false;
                        Capsule(point, out var a, out var b, out float r);
                        n = Physics.OverlapCapsuleNonAlloc(a, b, r, touches, ~0, QueryTriggerInteraction.Ignore);
                        if (n == touches.Length) return false;
                        for (int j = 0; j < n; j++) if (touches[j] != support && Solid(touches[j])) return false;
                    }
                    return true;
                }
                Monster Threat(Vector3 feet, out Vector3? peck)
                {
                    peck = null;
                    Monster nearest = null, attacker = null;
                    float dist = 3.5f * 3.5f, cueGap = 1.06f * 1.06f;
                    foreach (var m in MonsterRegistry.Alive)
                    {
                        if (m == null || m.Dead || !m.transform.IsChildOf(D.WorldRoot)) continue;
                        float gap = Flat(m.transform.position - feet).sqrMagnitude;
                        if (gap < dist) { dist = gap; nearest = m; }
                        if (gap > 3.5f * 3.5f || m.Kind != MonsterKind.Basilisk ||
                            (m.State != "\u0417\u0430\u043c\u0430\u0445" && m.State != "\u041a\u043b\u0435\u0432\u043e\u043a")) continue;
                        // This scene object is the visible yellow telegraph, not a hidden AI command.
                        var cue = m.transform.Find("PeckTarget");
                        var marker = cue != null ? cue.GetComponent<Renderer>() : null;
                        if (marker == null || !marker.enabled || !marker.gameObject.activeInHierarchy) continue;
                        float dg = Flat(cue.position - feet).sqrMagnitude;
                        if (dg < cueGap) { cueGap = dg; peck = cue.position; attacker = m; }
                    }
                    return attacker != null ? attacker : nearest;
                }
                Vector3? ChooseEscape(Vector3 feet, Vector3 wish, Monster threat, Vector3? peck)
                {
                    var away = threat != null ? Flat(feet - threat.transform.position).normalized : -wish;
                    if (away.sqrMagnitude < .01f) away = -wish;
                    var tangent = Vector3.Cross(Vector3.up, away);
                    var baseDir = threat != null ? tangent : wish;
                    Vector3? best = null; float score = float.NegativeInfinity;
                    foreach (float angle in WellRoom6EscapeAngles)
                    {
                        var dir = Quaternion.AngleAxis(angle, Vector3.up) * baseDir;
                        float length = peck.HasValue ? 1.16f : 1.08f;
                        var goal = Ground(feet + dir * length);
                        if (!Inside(goal) || goal.z > mouth.z + .09f) continue;
                        bool repeated = false;
                        foreach (var old in usedEscapes)
                            if (Flat(old - goal).sqrMagnitude < .38f * .38f) { repeated = true; break; }
                        if (repeated || !ClearLine(feet, goal)) continue;
                        float peckDistance = peck.HasValue ? Flat(goal - peck.Value).magnitude : 0f;
                        if (peck.HasValue && (peckDistance < .98f ||
                            Vector3.Dot(Flat(feet - peck.Value), dir) < -.13f)) continue;
                        float candidate = .37f * Vector3.Dot(dir, wish) + .42f * dir.z +
                            .38f * Vector3.Dot(dir, away) + .43f * peckDistance;
                        if (candidate > score) { score = candidate; best = goal; }
                    }
                    return best;
                }
                void Drive(Vector3 d, string state)
                {
                    // Same virtual headset/controllers. Look below eyes; steer relative to the head
                    // orientation being queued in this same input sample, not the previous yaw.
                    SlimeLook(P.Feet + Vector3.forward * 1.42f + Vector3.up * .42f);
                    var f = Flat(P.Offset.rotation * frame.head.rotation * Vector3.forward).normalized;
                    var r = Vector3.Cross(Vector3.up, f);
                    var axis = new Vector2(Vector3.Dot(r, d), Vector3.Dot(f, d));
                    StickL(axis.normalized * (state == "-committed-dodge" ? .98f : Mathf.Clamp(d.magnitude * 4.65f, .43f, .97f)));
                    SlimeInput(label + state);
                    pushed = true; inputFrames++;
                }
                void Wait(string state)
                {
                    StickL(Vector2.zero);
                    SlimeInput(label + state);
                    pushed = false; still = 0; sample = P.Feet;
                }
                while (InRoom() && !Arrived() && Time.frameCount - begin < 1800 && Time.realtimeSinceStartup < end)
                {
                    var feet = P.Feet;
                    float now = Time.time;
                    if (DTime.Paused || P.Health.MoveMultiplier <= .01f || Mathf.Abs(feet.y - room.center.y) > .27f)
                    {
                        status++;
                        Wait("-wait-status-or-landing");
                        yield return null;
                        continue;
                    }
                    if (!pushed || Flat(feet - sample).sqrMagnitude >= .085f * .085f) { still = 0; sample = feet; }
                    else ++still;

                    if (escape.HasValue && Flat(feet - escape.Value).sqrMagnitude <= .15f * .15f)
                    {
                        escape = null; waypoints = null; still = 0;
                        if (Flat(feet - dodgeStart).sqrMagnitude >= .75f * .75f) usedEscapes.Clear();
                    }
                    if (escape.HasValue && now > deadlineForDodge)
                    {
                        escape = null; waypoints = null; still = 0;
                    }
                    if (!escape.HasValue && waypoints == null && now >= nextPlan)
                    {
                        nextPlan = now + .23f;
                        waypoints = BuildHallPath(Ground(feet), mouth, out diagnostic, room, rejectedWaypoint);
                        planned++; node = 0;
                    }
                    if (waypoints != null)
                        while (node < waypoints.Count && Flat(waypoints[node] - feet).sqrMagnitude <= .15f * .15f) node++;

                    var target = escape ?? (waypoints != null && node < waypoints.Count ? waypoints[node] : mouth);
                    var delta = Flat(target - feet);
                    var dir = delta.normalized;
                    var threat = Threat(feet, out var peck);
                    float kept = delta.sqrMagnitude > .0004f ? Kept(feet, dir, .060f) : 1f;
                    bool bodyBlocked = kept < .63f;
                    bool worldBlocked = WorldCast(feet, dir, .095f, out string hit);
                    bool peckTurn = !escape.HasValue && peck.HasValue &&
                        Vector3.Dot(dir, Flat(feet - peck.Value).normalized) < .72f;
                    bool stalled = still >= 28;
                    if (bodyBlocked) ++bodyReadings;
                    if (worldBlocked) ++architectureReadings;
                    if (stalled) ++stalls;
                    if (bodyBlocked || worldBlocked || stalled || peckTurn)
                    {
                        lastBlocker = $"retained={kept:F2}; sweep={hit}; stalled={stalled}; actual={feet}; goal={target}";
                        if (threat != null) lastThreat = $"{threat.Kind}#{threat.Id} {threat.State} at {threat.transform.position}; cue={peck}";
                        // Keep a clear committed target across frames. Choose another only when
                        // actual motion or the exact current contact says this step cannot advance.
                        if (now >= nextDodge)
                        {
                            // Exclude the blocked target (including a failed escape), never the player's room.
                            if (escape.HasValue) usedEscapes.Add(escape.Value);
                            rejectedWaypoint = !escape.HasValue && stalled && Flat(target - mouth).sqrMagnitude > .8f * .8f
                                ? target : (Vector3?)null;
                            var turn = ChooseEscape(feet, dir.sqrMagnitude > .1f ? dir : Vector3.forward, threat, peck);
                            nextDodge = now + .22f;
                            if (turn.HasValue)
                            {
                                escape = turn; dodgeStart = feet; deadlineForDodge = now + .98f; dodges++;
                                waypoints = null; sample = feet; still = 0;
                                delta = Flat(turn.Value - feet);
                                Drive(delta, "-committed-dodge");
                                avoidanceFrames++;
                                yield return null;
                                continue;
                            }
                            if (stalled || (escape.HasValue && (bodyBlocked || worldBlocked)))
                            { escape = null; waypoints = null; }
                        }
                        if (bodyBlocked || worldBlocked || stalled)
                        {
                            // Never keep pumping unchanged input into a proven blocker.
                            Wait("-wait-for-clear-physical-step");
                            yield return null;
                            continue;
                        }
                    }
                    if (delta.sqrMagnitude <= .0004f || (!escape.HasValue && (waypoints == null || node >= waypoints.Count)))
                    {
                        Wait("-wait-for-room-plan");
                        yield return null;
                        continue;
                    }
                    if (escape.HasValue) avoidanceFrames++;
                    Drive(delta, escape.HasValue ? "-committed-dodge" : "-planned-step");
                    yield return null;
                }
                StickL(Vector2.zero);
                yield return RuinsFrames(label + "-verify-after-release", 5);
                reached = Arrived();
                check("ordinary-l2-room-6-bounded-approach", reached,
                    $"actual {first}->{P.Feet}; mouth={mouth}; HP {hp:F1}->{P.Health.HP:F1}; " +
                    $"damage={P.Health.TotalDamage-damage:F1}; last source={P.Health.LastSource}; " +
                    $"plans={planned}, dodges={dodges}/{avoidanceFrames} frames, input={inputFrames}, status={status}, " +
                    $"stalls={stalls}, body-preview={bodyReadings}, solid-preview={architectureReadings}; {diagnostic}; " +
                    $"last blocker={lastBlocker}; threat={lastThreat}; room-only, actual stick and native collisions");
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
                    if (level == 2 && (at == 2 && next == 3 || at == 3 && next == 2))
                        yield return RuinsCorridorTraverse(at, next, $"ordinary-l{level}-adaptive-edge-{at}-{next}");
                    else
                    {
                        if (level == 2 && at == 6 && next == 7)
                            yield return ApproachRuinsRoom6NorthMouth(mouth, a);
                        else
                            yield return RouteLeg(mouth, $"ordinary-l{level}-room-{at}-mouth", at);
                        if (reached)
                        {
                            // Do not cut diagonally from the last corridor into the stair marker.
                            if (level != 3 || next != finish)
                                yield return RouteLeg(next == finish ? stop : entrance, $"ordinary-l{level}-walk-{at}-to-{next}");
                            else
                            {
                                yield return RouteLeg(entrance, $"ordinary-l3-cross-real-opening-{at}-{next}");
                                // The generated stair door lies on the boundary of its room.
                                // Its legitimate front interaction point is on the corridor side.
                                bool AtStairStand() => OrdinarySafe && D.Level == level &&
                                    Flat(P.Feet - stop).magnitude <= .18f &&
                                    door.transform.InverseTransformPoint(P.Feet).z < -.50f;
                                if (!AtStairStand() && reached && D.RoomIndexAt(P.Feet) == next)
                                    yield return RouteLeg(stop, "ordinary-l3-approach-stair-inside-room", next);
                                reached = AtStairStand();
                                if (!reached)
                                {
                                    reached = false;
                                    var pathToStair = BuildHallPath(P.Feet, stop, out string diagnostics);
                                    if (pathToStair != null && pathToStair.Count <= 100)
                                    {
                                        var previous = P.Feet;
                                        for (int i = 0; i < pathToStair.Count && OrdinarySafe && D.Level == level;)
                                        {
                                            int j = i;
                                            var heading = Flat(pathToStair[i] - previous).normalized;
                                            while (j + 1 < pathToStair.Count && Vector3.Dot(heading,
                                                Flat(pathToStair[j + 1] - pathToStair[j]).normalized) > .999f) j++;
                                            yield return Walk(pathToStair[j], $"ordinary-l3-certified-stair-detour-{i}-{j}",
                                                .13f, Mathf.Clamp(2.4f + Flat(pathToStair[j] - P.Feet).magnitude, 3f, 14f));
                                            if (!reached) break;
                                            previous = pathToStair[j]; i = j + 1;
                                        }
                                        reached = AtStairStand();
                                    }
                                    else Debug.Log($"[VR lab stair detour] Could not plan from actual feet: {diagnostics}");
                                }
                            }
                        }
                    }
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
