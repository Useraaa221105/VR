using System.Collections.Generic;
using UnityEngine;

namespace Podz
{
    // World displays are strictly decorative. All trading runs through the
    // visitor's conversation menu and the same wallet/save as the kitchen.
    internal sealed class TavernMerchantShop : MonoBehaviour
    {
        static readonly Color Brass = new Color32(210, 155, 73, 255);
        static readonly Color Oak = new Color32(98, 55, 30, 255);
        const float ShelfY = 1.16f, ShelfZ = -1.65f;

        internal sealed class Offer
        {
            internal readonly string Key, Title, Details;
            internal readonly int Price;
            internal readonly ToolType? Tool;
            internal readonly bool Elixir;
            internal readonly ItemId[] Goods;
            internal readonly Dictionary<ItemId, int> UnitsPerPack = new Dictionary<ItemId, int>();

            internal Offer(string key, string title, string details, int price, ToolType? tool = null, ItemId[] goods = null, bool elixir = false)
            {
                Key = key; Title = title; Details = details; Price = Mathf.Max(1, price); Tool = tool; Goods = goods; Elixir = elixir;
                if (goods == null) return;
                foreach (var id in goods)
                    UnitsPerPack[id] = UnitsPerPack.TryGetValue(id, out int units) ? units + 1 : 1;
            }
        }

        const int ElixirPrice = 30;
        readonly List<Offer> _offers = new List<Offer>(18);
        readonly List<Offer> _resales = new List<Offer>(12);
        internal IReadOnlyList<Offer> Offers => _offers;
        internal IReadOnlyList<Offer> Resales => _resales;
        internal bool CanOpenMenu => CanKeepMenu(PlayerRig.I) && !DTime.Paused && !HudPanel.ModalOpen && !TavernMerchantMenu.IsOpen && !DebugOverlay.DesktopMenuOpen;
        internal bool OpenMenu() => CanOpenMenu && TavernMerchantMenu.Show(this);

        internal bool CanKeepMenu(PlayerRig player)
        {
            if (!isActiveAndEnabled || player == null || player.Health.IsDead || player.Cam == null || Tools.InDungeon ||
                GameFlow.I?.Save == null || GameFlow.I.State == DayState.Credits || (Fader.I != null && Fader.I.Busy)) return false;
            var offset = transform.InverseTransformPoint(player.Feet);
            return Mathf.Abs(offset.y) < .9f && offset.sqrMagnitude < 3.75f * 3.75f;
        }

        internal static TavernMerchantShop Build(Transform stallRoot)
        {
            var shop = stallRoot.gameObject.AddComponent<TavernMerchantShop>();
            var prices = SavedDungeonAssets.Active;

            // The samples and delivered goods come from the same item lists.
            shop.Basket(.50f, "Jelly", "Желейный набор", "2 желе слайма и капуста", 6, Recipes.All[0].Items);
            shop.Basket(0, "Mushroom", "Грибной набор", "Ножки гриба, картофель и лук", 10, Recipes.All[1].Items);
            shop.Basket(-.50f, "Vegetables", "Овощная корзина", "Капуста, морковь, картофель и лук", 5, Items.Vegetables);
            shop.Equipment(-1.36f, ToolType.Cleaver, prices?.CleaverPrice ?? 150, "Инструмент для разделки и охоты");
            shop.Equipment(-2.095f, ToolType.Hammer, prices?.HammerPrice ?? 300, "Открывается после покупки тесака");
            shop.Equipment(-2.83f, ToolType.Shield, prices?.ShieldPrice ?? 400, "Открывается после покупки молотка");
            shop.ElixirDisplay(.37f);
            // Keep packs and progression tools together. Only consumables can be sold back.
            foreach (var id in Fridge.Order)
            {
                int price = SalePrice(id);
                if (price <= 0) continue;
                var goods = new[] { id };
                shop._offers.Add(new Offer(id.ToString(), Items.Name(id), "В ледник", price * 2, goods: goods));
                shop._resales.Add(new Offer(id.ToString(), Items.Name(id), "Из ледника", price, goods: goods));
            }
            shop._resales.Add(new Offer("Elixir", "Лечебное зелье", "Из сумки", ElixirPrice / 2, elixir: true));
            return shop;
        }

        internal string TradeBlocker
        {
            get
            {
                var game = GameFlow.I;
                if (!CanKeepMenu(PlayerRig.I)) return "Подойди к торговцу в зале";
                if (game.TavernPreview) return "В проверке этапа товары доступны только для просмотра";
                // A failed shift rewinds the wallet to its opening balance, not fridge stock.
                if (game.State != DayState.Prep && game.State != DayState.Night)
                    return "Торговля до открытия или после смены";
                return "";
            }
        }

        bool ValidOffer(int index) => index >= 0 && index < _offers.Count;

        static string ToolBlocker(ToolType type)
        {
            var rig = PlayerRig.I;
            if (rig.Has(type)) return "Этот инструмент уже у тебя";
            if (type == ToolType.Hammer && !rig.Has(ToolType.Cleaver)) return "Сначала купи тесак";
            if (type == ToolType.Shield && !rig.Has(ToolType.Hammer)) return "Сначала купи молоток";
            return "";
        }

        static int FridgeRoom(Offer offer)
        {
            if (offer.Goods == null || offer.Goods.Length == 0) return 0;
            var stock = Inventory.Fridge;
            int packs = (stock.Capacity - stock.Total) / offer.Goods.Length;
            foreach (var entry in offer.UnitsPerPack)
                packs = Mathf.Min(packs, (stock.PerItemLimit - stock.Count(entry.Key)) / entry.Value);
            return Mathf.Max(0, packs);
        }

        internal int MaxBuy(int index)
        {
            if (!ValidOffer(index) || TradeBlocker.Length != 0) return 0;
            var offer = _offers[index];
            int affordable = Wallet.Coins / offer.Price;
            if (offer.Tool is ToolType tool)
                return affordable > 0 && ToolBlocker(tool).Length == 0 ? 1 : 0;
            return Mathf.Min(affordable, offer.Elixir ? Elixirs.Max - Elixirs.Count : FridgeRoom(offer));
        }

        internal string BuyBlocker(int index, int count)
        {
            if (!ValidOffer(index)) return "Товар недоступен";
            if (count <= 0) return "Выбери количество";
            string blocker = TradeBlocker;
            if (blocker.Length != 0) return blocker;
            var offer = _offers[index];
            if (offer.Tool is ToolType tool)
            {
                blocker = ToolBlocker(tool);
                if (blocker.Length != 0) return blocker;
                if (count != 1) return "Можно купить только один инструмент";
            }
            if (count > Wallet.Coins / offer.Price)
                return $"Не хватает монет: {Wallet.Coins}/{(long)offer.Price * count}";
            if (offer.Elixir) return count <= Elixirs.Max - Elixirs.Count ? "" : "Недостаточно места для зелий";
            if (!offer.Tool.HasValue && count > FridgeRoom(offer)) return "В леднике не хватает места";
            return "";
        }

        internal string Buy(int index, out bool done) => Buy(index, 1, out done);

        internal string Buy(int index, int count, out bool done)
        {
            done = false;
            if (!TavernMerchantMenu.Owns(this)) return "";
            string blocker = BuyBlocker(index, count);
            if (blocker.Length != 0) return blocker;
            var offer = _offers[index];
            if (offer.Tool is ToolType type)
            {
                // Keep stage unlocks, inventory and save flags on the existing purchase path.
                GameFlow.I.Buy(type, offer.Price);
                done = PlayerRig.I.Has(type);
                if (!done) return Hints.Last;
                return System.Array.IndexOf(Tools.KitchenOrder, type) >= 0
                    ? $"Куплено: {offer.Title}. На стойке справа от гриля" : $"Куплено: {offer.Title}";
            }

            if (offer.Elixir)
            {
                if (!Wallet.Spend(offer.Price * count)) return "Не хватает монет";
                Elixirs.Count += count;
                GameFlow.I.SaveNow();
                done = true;
                return $"Куплено: {offer.Title} ×{count}";
            }

            // BuyBlocker bounded both products by their actual capacity before multiplying.
            var stock = Inventory.Fridge;
            var delivered = new List<KeyValuePair<ItemId, int>>(offer.UnitsPerPack.Count);
            foreach (var entry in offer.UnitsPerPack)
            {
                int required = entry.Value * count;
                int stored = stock.Add(entry.Key, required);
                if (stored > 0) delivered.Add(new KeyValuePair<ItemId, int>(entry.Key, stored));
                if (stored == required) continue;
                Rollback(stock, delivered);
                return "В леднике не хватает места";
            }

            if (!Wallet.Spend(offer.Price * count))
            {
                Rollback(stock, delivered);
                return "Не хватает монет";
            }
            GameFlow.I.SaveNow();
            if (Fridge.I != null) Fridge.I.MarkNew(offer.Goods);
            done = true;
            return $"В леднике: {offer.Title} ×{count}";
        }

        static void Rollback(ItemStore stock, List<KeyValuePair<ItemId, int>> delivered)
        {
            foreach (var item in delivered) stock.Take(item.Key, item.Value);
        }

        // Bought-set resale values: jelly 5 < 6, mushroom 5 < 10, vegetables 4 < 5.
        // No tools, trophy, or infinite old pantry stock can be sold.
        internal static int SalePrice(ItemId id)
        {
            switch (id)
            {
                case ItemId.Cabbage: case ItemId.Potato: case ItemId.Carrot: case ItemId.Onion: return 1;
                case ItemId.SlimeJelly: return 2;
                case ItemId.MushroomLegs: return 3;
                case ItemId.MandrakeRoot: return 4;
                case ItemId.BasiliskMeat: case ItemId.ShellfishMeat: return 5;
                case ItemId.MimicMeat: return 6;
                case ItemId.DragonMeat: return 8;
                default: return 0;
            }
        }

        static int SaleRoom(int unitPrice) => (int.MaxValue - Wallet.Coins) / unitPrice;

        internal static int Stock(Offer offer)
        {
            if (offer.Elixir) return Elixirs.Count;
            return Inventory.Fridge.Count(offer.Goods[0]);
        }

        internal int MaxSell(int index)
        {
            if (SellBlocker(index, 1).Length != 0) return 0;
            var sale = _resales[index];
            return Mathf.Min(Stock(sale), SaleRoom(sale.Price));
        }

        internal string SellBlocker(int index, int count)
        {
            if (index < 0 || index >= _resales.Count) return "Товар недоступен";
            if (count <= 0) return "Выбери количество";
            string blocker = TradeBlocker;
            if (blocker.Length != 0) return blocker;
            var sale = _resales[index];
            if (!sale.Elixir && Fridge.Infinite(sale.Goods[0])) return "Этот запас не продаётся";
            if (count > Stock(sale)) return sale.Elixir ? "В сумке не хватает зелий" : "В леднике не хватает продуктов";
            if (count > SaleRoom(sale.Price)) return "Достигнут предел монет";
            return "";
        }

        internal string Sell(int index, int count, out bool done)
        {
            done = false;
            if (!TavernMerchantMenu.Owns(this)) return "";
            string blocker = SellBlocker(index, count);
            if (blocker.Length != 0) return blocker;
            var sale = _resales[index];
            int total = count * sale.Price;
            if (sale.Elixir) Elixirs.Count -= count;
            else if (!Inventory.Fridge.Take(sale.Goods[0], count)) return "В леднике столько нет";
            Wallet.Add(total);
            GameFlow.I.SaveNow();
            done = true;
            return $"Продано: {sale.Title} ×{count}. Получено {total} мон.";
        }

        void Basket(float x, string key, string name, string contents, int price, ItemId[] goods)
        {
            _offers.Add(new Offer(key, name, contents, price, goods: goods));
            var tray = ShelfObject("Basket_" + key, x);
            Prim.Cube("Tray", tray, new Vector3(0, .016f, 0), new Vector3(.42f, .032f, .257f), Oak, false);
            Prim.Cube("Trim", tray, new Vector3(0, .035f, 0), new Vector3(.426f, .013f, .265f), Brass, false);
            for (int i = 0; i < goods.Length; i++)
            {
                bool back = i < 2;
                var model = FoodModels.Build(goods[i], tray, goods.Length == 4 ? .14f : .148f);
                float offset = !back && goods.Length == 3 ? 0 : (i % 2 == 0 ? .107f : -.107f);
                model.SetLocalPositionAndRotation(new Vector3(offset, .0415f, back ? -.055f : .055f), Quaternion.Euler(0, 180, 0));
                if (model.TryGetComponent<FoodWobble>(out var wobble)) wobble.enabled = false;
            }
        }

        Transform ShelfObject(string name, float x)
        {
            var display = new GameObject(name).transform;
            display.SetParent(transform, false);
            display.localPosition = new Vector3(x, ShelfY, ShelfZ);
            return display;
        }

        void ElixirDisplay(float x)
        {
            _offers.Add(new Offer("Elixir", "Лечебное зелье", $"В сумку · +{Elixirs.Heal:0} здоровья", ElixirPrice, elixir: true));
            var stand = ShelfObject("Sample_Elixir", x);
            // Top display board of HallMerchantShelf reaches 1.686 m in the existing model.
            stand.localPosition = new Vector3(x, 1.686f, ShelfZ + .20f);
            Prim.Cube("Plinth", stand, new Vector3(0, .017f, 0), new Vector3(.35f, .034f, .24f), Oak, false);
            var bottle = new GameObject("Vial").transform;
            bottle.SetParent(stand, false);
            bottle.localPosition = new Vector3(0, .122f, -.012f);
            ElixirPickup.BuildBottle(bottle, 1f);
            foreach (var col in bottle.GetComponentsInChildren<Collider>()) col.enabled = false;
            var tag = Prim.Text(stand, new Vector3(0, .022f, .192f), $"Лечебное зелье | {ElixirPrice} монет | +{Elixirs.Heal:0} HP", .026f,
                new Color(1f, .85f, .70f));
            tag.transform.localRotation = Quaternion.Euler(0, 180f, 0);
        }

        void Equipment(float x, ToolType type, int price, string details)
        {
            _offers.Add(new Offer(type.ToString(), Tools.Name(type), details, price, type));
            var stand = ShelfObject("Sample_" + type, x);
            Prim.Cube("Plinth", stand, new Vector3(0, .017f, 0), new Vector3(.45f, .034f, .22f), Oak, false);
            Prim.Cube("Trim", stand, new Vector3(0, .041f, 0), new Vector3(.39f, .014f, .19f), Brass, false);

            if (type == ToolType.Shield)
            {
                var front = new Vector3(90, 0, 0);
                Prim.Cyl("Rim", stand, new Vector3(0, .228f, 0), new Vector3(.36f, .036f, .36f), Oak, front);
                Prim.Cyl("Shield", stand, new Vector3(0, .228f, .018f), new Vector3(.328f, .027f, .328f), Brass, front);
                Prim.Sphere("Boss", stand, new Vector3(0, .228f, .034f), new Vector3(.098f, .098f, .048f), Tools.ColorOf(type));
                for (int s = -1; s <= 1; s += 2)
                    Prim.Cube("Handle", stand, new Vector3(.179f * s, .228f, 0), new Vector3(.033f, .06f, .03f), Oak, false);
                return;
            }

            var asset = Resources.Load<GameObject>("PodzKitchenArt/Kitchen" + type);
            if (asset == null) return;
            bool cleaver = type == ToolType.Cleaver;
            var art = Instantiate(asset, stand, false);
            KitchenArt.PrepareModel(art);
            var rot = cleaver ? Quaternion.Euler(0, -90, 0) : Quaternion.Euler(0, 0, 62) * Quaternion.Euler(-90, 0, 0);
            var pivot = cleaver ? new Vector3(.196f, .165f, 0) : new Vector3(.145f, .072f, 0);
            art.transform.SetLocalPositionAndRotation(pivot, rot * art.transform.localRotation);
            float post = cleaver ? .112f : .142f;
            Prim.Cube("Support", stand, new Vector3(cleaver ? .114f : -.11f, .048f + post / 2, 0),
                new Vector3(.043f, post, .042f), Oak, false);
        }
    }
}
