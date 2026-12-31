using System.Collections.Generic;
using AzureDreams.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using ItemKind = AzureDreams.Core.ItemSystem.Kind;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        internal const byte RustySwordSubtype = 16;
        private const byte FireStaffSubtype = 10;
        private const int BarryRowsPerPage = 5;
        private const byte ShopMedicinalHerbSubtype = 15;
        private const int ShopMedicinalHerbPrice = 20;
        // Owner's item (2026-12-15), inspired by the disc's unused "Bundled Medicinal": heals 150 HP, no max-HP bonus (2026-12-17).
        private const byte BundledHerbsSubtype = 16;
        // Owner's item (2026-12-27): second-tower-only Bundled Herbs (not sold in shops), heals 150 HP and raises max HP by 1 when full.
        private const byte TowerBundledHerbsSubtype = 17;
        private const int BundledHerbsPrice = 100;
        private const int BundledHerbsRecovery = 150;
        private const int HushMedicinalHerbPrice = 15;
        private static readonly (byte Kind, byte Subtype, int Price) ShopMedicinalHerb =
            (ItemKind.Herb, ShopMedicinalHerbSubtype, HushMedicinalHerbPrice);
        private enum BarryShopPage { Closed, Services, Buy, Sell, Farewell, Temper }

        private const string BarryFloor10Stock = "blacksmith.stock.floor_10_unlocked";
        private const string BarryFloor15Stock = "blacksmith.stock.floor_15_unlocked";
        private const string BarryFloor20Stock = "blacksmith.stock.floor_20_unlocked";
        private const string BarryFloor25Stock = "blacksmith.stock.floor_25_unlocked";
        private const string BarryStockFlagsMigrated = "blacksmith.stock.flags_initialized";
        private const string BarryFloor15StockMigrated = "blacksmith.stock.floor_15_initialized";
        private static readonly (byte Kind, byte Subtype, int Price, int Floor)[] BarryStock =
        {
            (ItemKind.Sword, 3, 200, 0),
            (ItemKind.Herb, ShopMedicinalHerbSubtype, ShopMedicinalHerbPrice, 0),
            (ItemKind.Herb, BundledHerbsSubtype, BundledHerbsPrice, 0),
            (ItemKind.Wand, 1, 20, 0),       // Wooden Wand
            (ItemKind.Shield, 1, 100, 0),    // Wood Shield
            (ItemKind.Sword, 2, 100, 0),     // Copper Sword
            (ItemKind.Wand, 6, 300, 10),     // Scarlet Wand: same unlock/price as Stream (owner, 2026-12-11).
            (ItemKind.Wand, 7, 300, 10),     // Stream Wand
            (ItemKind.Wand, 8, 300, 10),     // Gulf Wand (Gulfwind)
            (ItemKind.Shield, 4, 200, 10),   // Copper Shield
            (ItemKind.Shield, SpikeShield, 300, 10), // Spike Shield (owner, 2026-12-22)
            (ItemKind.Sword, 14, 0, 10),     // Troll Hammer: twice resale (StockOffer)
            (ItemKind.Sword, 13, 0, 15),     // Troll Sword: twice resale (StockOffer)
            (ItemKind.Sword, 4, 300, 20),    // Steel Sword
            (ItemKind.Shield, 6, 600, 20),   // Steel Shield
            (ItemKind.Shield, 8, 1200, 25),  // Scorch Shield
            (ItemKind.Shield, 9, 1200, 25),  // Ice Shield
            (ItemKind.Shield, 10, 1200, 25), // Earth Shield
            (ItemKind.Sword, 5, 800, 25),    // Fire Sword
            (ItemKind.Sword, 7, 800, 25),    // Gulfwind Sword
            (ItemKind.Sword, 6, 800, 25),    // Blizzard Sword
            (ItemKind.Sword, 15, 0, 25)      // Bow Gun: twice resale (StockOffer)
        };
        private readonly List<int> _barryStockRows = new();

        private static void UnlockBarryStockForFloor(int floor)
        {
            bool changed = false;
            foreach (var entry in new[] { (Floor: 10, Key: BarryFloor10Stock), (Floor: 15, Key: BarryFloor15Stock), (Floor: 20, Key: BarryFloor20Stock), (Floor: 25, Key: BarryFloor25Stock) })
            {
                if (floor < entry.Floor || TownSaveVariables.GetBool(entry.Key)) continue;
                TownSaveVariables.SetBool(entry.Key, true);
                changed = true;
            }
            if (changed) TownSaveVariables.Save();
        }

        private void ReadBarryStock()
        {
            if (!TownSaveVariables.GetBool(BarryStockFlagsMigrated) || !TownSaveVariables.GetBool(BarryFloor15StockMigrated))
            {
                UnlockBarryStockForFloor(TownSaveVariables.GetInt(TownReputation.HighestFloorKey));
                TownSaveVariables.SetBool(BarryStockFlagsMigrated, true);
                TownSaveVariables.SetBool(BarryFloor15StockMigrated, true);
                TownSaveVariables.Save();
            }
            _barryStockRows.Clear();
            bool all = Seed.Is(SeedOption.FullBlacksmith);
            for (int i = 0; i < BarryStock.Length; i++)
            {
                // Bundled Herbs come from Roost's field: sold only once his first quest (the Blume) is done.
                if (BarryStock[i].Kind == ItemKind.Herb && BarryStock[i].Subtype == BundledHerbsSubtype &&
                    TownSaveVariables.GetInt(RoostQuestKey) < 1) continue;
                string flag = BarryStock[i].Floor switch { 10 => BarryFloor10Stock, 15 => BarryFloor15Stock, 20 => BarryFloor20Stock, 25 => BarryFloor25Stock, _ => null };
                if (flag == null || TownSaveVariables.GetBool(flag) ||
                    all && BarryStock[i].Kind is ItemKind.Sword or ItemKind.Shield) _barryStockRows.Add(i);
            }
            if (all) for (int i = 0; i < FullBlacksmithStock.Length; i++) _barryStockRows.Add(BarryStock.Length + i);
        }

        // Base resale values indexed by retail subtype. Zero denotes a weapon Barry will not buy.
        private static readonly int[] BarrySwordValues = { 0, 1000, 50, 100, 150, 400, 400, 400, 800, 10000, 10000, 0, 0, 1000, 1000, 4000, 50 };
        private static readonly int[] BarryWandValues = { 0, 10, 5000, 1000, 100, 1000, 150, 150, 150, 500, 150, 5000 }; // 11 = Archmage Wand, same as the Trained Wand
        private static readonly int[] BarryShieldValues = { 0, 50, 30, 1000, 100, 150, 300, 1500, 600, 600, 600, 600, 0, 1000, 2000, 300 };

        private readonly List<(int Index, DungeonItemEntry Item, int Price)> _barryOffers = new();
        private BarryShopPage _barryPage;
        private bool _hospitalHerbShop;
        private bool _wreathItemSale;
        private static byte[] _nativeResaleValues;

        // Every shop buys any carried item except equipped gear (owner, 2026-12-17): gear keeps
        // Barry's prices, eggs use half the shop purchase price, other items use the native resale table, and an item worth nothing sells for 1G.
        private int CurrentItemResalePrice(DungeonItemEntry item)
        {
            if (item.Kind == ItemKind.Ball && item.Subtype == 15) return 800; // Mighty Wind Orb
            var egg = FindShopEgg(item);
            if (egg != null) return PurchasePrice(egg) / 2;
            int price = Inventory.IsGear(item) ? BarryResalePrice(item) : 0;
            if (price <= 0) price = NativeResalePrice(item);
            return Mathf.Max(1, price);
        }

        private static int NativeResalePrice(DungeonItemEntry item)
        {
            if (item.Kind == ItemKind.Herb && item.Subtype == TowerBundledHerbsSubtype) return 50;
            if (_nativeResaleValues == null)
                _nativeResaleValues = AssetMode.Load<TextAsset>("Town/Retail/item_resale")?.bytes;
            int offset = (item.Kind * 256 + item.Subtype) * 2;
            if (_nativeResaleValues == null || offset + 1 >= _nativeResaleValues.Length) return 0;
            return _nativeResaleValues[offset] | (_nativeResaleValues[offset + 1] << 8);
        }
        private int _barrySelection;
        private bool _barryConfirm;
        private string _barryFeedback;

        private void SetBarryShopPage(BarryShopPage page)
        {
            bool returnToWreath = page == BarryShopPage.Closed && _wreathItemSale;
            if (returnToWreath) _wreathItemSale = false;
            _barryPage = page;
            if (page == BarryShopPage.Closed) _hospitalHerbShop = false;
            _barrySelection = 0;
            _barryConfirm = false;
            _barryFeedback = null;
            _barryOffers.Clear();
            if (returnToWreath) ReturnToWreathServices();
            if (page == BarryShopPage.Buy && !_hospitalHerbShop) ReadBarryStock();
            if (page == BarryShopPage.Temper) { ReadBarryTemperOffers(); return; }
            if (page != BarryShopPage.Sell) return;

            var items = _townInventory.DungeonItems;
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (!Equipped(item)) _barryOffers.Add((i, item, CurrentItemResalePrice(item)));
            }
        }

        private static int BarryResalePrice(DungeonItemEntry item)
        {
            if (IsSword(item, DarkSword) && Inventory.IsCursedEquipment(item)) return 50000;
            if (item.Kind == ItemKind.Shield && item.Subtype == DarkShield) return Inventory.IsCursedEquipment(item) ? 50000 : 10000;
            int[] values = item.Kind switch
            {
                ItemKind.Sword => BarrySwordValues,
                ItemKind.Wand => BarryWandValues,
                ItemKind.Shield => BarryShieldValues,
                _ => null
            };
            if (values == null || item.Subtype >= values.Length) return 0;
            int basePrice = values[item.Subtype];
            if (basePrice == 0) return 0;
            int modifier = ItemSystem.GetEquipmentModifier(item);
            // Owner rule (2026-12-26): positive equipment bonus adds modifier * 100 G to the resale price.
            int price = modifier >= 0
                ? basePrice + modifier * 100
                : basePrice * Mathf.Max(0, 10 + modifier) / 10;
            return price + (Inventory.IsCursedEquipment(item) ? 1000 : 0);
        }

        private int BarryOptionCount => _barryPage switch
        {
            BarryShopPage.Services => 3, // leaving is the door button
            BarryShopPage.Farewell => 1,
            BarryShopPage.Buy => _hospitalHerbShop ? 1 : _barryStockRows.Count,
            BarryShopPage.Sell => _barryOffers.Count,
            BarryShopPage.Temper => _barryOffers.Count,
            _ => 0
        };

        private void BackFromBarryShop()
        {
            PlayRetailSound(RetailSfx.Cancel);
            if (_barryConfirm)
            {
                _barryConfirm = false;
                _barryFeedback = null;
            }
            else SetBarryShopPage(_wreathItemSale || _hospitalHerbShop || _barryPage is BarryShopPage.Services or BarryShopPage.Farewell
                ? BarryShopPage.Closed : BarryShopPage.Services);
        }

        private bool HandleBarryShopInput()
        {
            if (_barryPage == BarryShopPage.Closed) return false;
            if (_cancel != null && _cancel.WasPressedThisFrame()) BackFromBarryShop();
            else if (_interact != null && _interact.WasPressedThisFrame())
            {
                if (_barryConfirm) TradeWithBarry();
                else if (BarryOptionCount > 0) ChooseBarryOption(_barrySelection);
            }
            else if (!_barryConfirm && BarryOptionCount > 0 && InputAvailable)
            {
                int step = MenuDirectionPressed(1) ? -1 : MenuDirectionPressed(2) ? 1 : 0;
                int previous = _barrySelection;
                _barrySelection = Mathf.Clamp(_barrySelection + step, 0, BarryOptionCount - 1);
                if (_barrySelection != previous) PlayRetailSound(RetailSfx.Cursor);
            }
            return true;
        }

        private void ChooseBarryOption(int index)
        {
            PlayRetailSound(RetailSfx.Confirm);
            if (_barryPage == BarryShopPage.Services)
                SetBarryShopPage(index == 0 ? BarryShopPage.Buy : index == 1 ? BarryShopPage.Sell : index == 2 ? BarryShopPage.Temper : BarryShopPage.Farewell);
            else if (_barryPage == BarryShopPage.Farewell)
                SetBarryShopPage(BarryShopPage.Closed);
            else if (_barryPage == BarryShopPage.Temper) OpenBarryTemper(index);
            else
            {
                _barrySelection = index;
                _barryConfirm = true;
                _barryFeedback = null;
            }
        }

        private (byte Kind, byte Subtype, int Price) StockOffer(int index)
        {
            if (_hospitalHerbShop) return ShopMedicinalHerb;
            var offer = BarryOffer(_barryStockRows[index]);
            if (_barryStockRows[index] >= BarryStock.Length) return (offer.Kind, offer.Subtype, FullBlacksmithPrice(offer.Kind, offer.Subtype));
            int price = offer.Kind == ItemKind.Sword && offer.Subtype is 13 or 14 or 15
                ? BarrySwordValues[offer.Subtype] * 2 : offer.Price;
            return (offer.Kind, offer.Subtype, price);
        }

        private DungeonItemEntry BarryStockItem(int index)
        {
            var stock = StockOffer(index);
            if (stock.Kind == ItemKind.Herb)
                return new DungeonItemEntry(stock.Subtype, stock.Kind, (sbyte)(stock.Subtype == BundledHerbsSubtype ? 100 : 20), 0);
            return CreateSeedItem(stock.Kind, stock.Subtype, 0);
        }

        private void TradeWithBarry()
        {
            if (!_barryConfirm || _barrySelection >= BarryOptionCount) return;
            bool buying = _barryPage == BarryShopPage.Buy;
            if (buying)
            {
                int price = StockOffer(_barrySelection).Price;
                if (_gold < price)
                {
                    _barryFeedback = _hospitalHerbShop
                        ? T("You don't have enough gold.", "Você não tem ouro suficiente.")
                        : T("You don’t have enough money.", "Você não tem dinheiro suficiente.");
                    PlayTradeSound(false);
                    return;
                }
                if (!_townInventory.HasSpace()) { _barryFeedback = T("Your inventory is full.", "Seu inventário está cheio."); PlayTradeSound(false); return; }
                _townInventory.AddDungeonItem(BarryStockItem(_barrySelection));
                _gold -= price;
                if (_hospitalHerbShop)
                    TownSaveVariables.SetBool("town.hush_bought_herb", true);
            }
            else
            {
                var offer = _barryOffers[_barrySelection];
                var items = _townInventory.DungeonItems;
                if (offer.Index >= items.Count || Equipped(items[offer.Index]) ||
                    items[offer.Index].Kind != offer.Item.Kind || items[offer.Index].Subtype != offer.Item.Subtype ||
                    CurrentItemResalePrice(items[offer.Index]) != offer.Price || _gold > int.MaxValue - offer.Price ||
                    !_townInventory.ConsumeDungeonItem(offer.Index, offer.Item.Kind)) { PlayTradeSound(false); return; }
                _gold += offer.Price;
                OnTownItemSold(offer.Item.Kind, offer.Item.Subtype);
            }

            PlayTradeSound(true);
            PersistTownProgress();
            int selection = _barrySelection;
            SetBarryShopPage(_barryPage);
            _barrySelection = Mathf.Clamp(selection, 0, Mathf.Max(0, BarryOptionCount - 1));
            _barryFeedback = _hospitalHerbShop ? T("Thanks.", "Obrigado.") : T("Thanks very much.", "Muito obrigado.");
            if (buying && _hospitalHerbShop) CherrlMedicineHandoff();
        }

        private const float ShopWindowX = 50f, ShopWindowWidth = 540f;

        private string BarryShopTitle() => _wreathItemSale ? T("Wreath - Sell Items", "Wreath - Vender Itens") :
            _hospitalHerbShop ? T("Hospital - Hush", "Hospital - Hush") : T("Blacksmith - Barry", "Ferraria - Barry");

        private void PickBarryRow(int picked, int first)
        {
            switch (picked)
            {
                case -1: break;
                case FlexPrevious: _barrySelection = first - BarryRowsPerPage; PlayRetailSound(RetailSfx.Cursor); break;
                case FlexNext: _barrySelection = first + BarryRowsPerPage; PlayRetailSound(RetailSfx.Cursor); break;
                case FlexBack: BackFromBarryShop(); break;
                default: ChooseBarryOption(picked); break;
            }
        }

        private void DrawBarryShop(float width, float height)
        {
            if (_barryPage == BarryShopPage.Closed || _upgradeAmount != null) return;
            if (_barryPage == BarryShopPage.Temper) { DrawBarryTemper(width, height); return; }

            string title = BarryShopTitle();
            if (!_barryConfirm && _barryPage != BarryShopPage.Farewell && BarryOptionCount > BarryRowsPerPage)
            {
                int pages = (BarryOptionCount + BarryRowsPerPage - 1) / BarryRowsPerPage;
                title += $" ({_barrySelection / BarryRowsPerPage + 1}/{pages})";
            }
            FlexBegin(title);
            if (_barryPage == BarryShopPage.Farewell)
            {
                FlexText(T("Then good-bye.", "Então, até logo."));
                FlexButton(0, WithInteractHint("Continue", "Continuar"), selected: true);
                if (FlexShowCentered(width, height) == 0) ChooseBarryOption(0);
                return;
            }

            bool buying = _barryPage == BarryShopPage.Buy;
            if (_barryConfirm)
            {
                var item = buying ? BarryStockItem(_barrySelection) : _barryOffers[_barrySelection].Item;
                int price = buying ? StockOffer(_barrySelection).Price : _barryOffers[_barrySelection].Price;
                string action = buying ? T("Buy", "Comprar") : T("Sell", "Vender");
                string offer = _hospitalHerbShop ? $"{action} {InventoryItemName(item)} ({price}G)?" :
                    buying ? T($"That’ll be {price}G.", $"São {price}G.") : T($"How about {price}G?", $"Que tal {price}G?");
                FlexText(_barryFeedback ?? offer, cursed: _barryFeedback == null ? item : null);
                if (_barryFeedback == null) FlexText(EquipmentChange(item));
                FlexPair(0, _hospitalHerbShop ? WithInteractHint("Confirm", "Confirmar") :
                        buying ? T("I’ll buy.", "Vou comprar.") : T("I’ll sell.", "Vou vender."),
                    FlexBack, _hospitalHerbShop ? T("Back", "Voltar") : T("My mistake.", "Foi engano meu."), selectedIndex: 0);
                switch (FlexShowCentered(width, height))
                {
                    case 0: TradeWithBarry(); break;
                    case FlexBack: BackFromBarryShop(); break;
                }
                return;
            }

            string[] services = _barryPage == BarryShopPage.Services
                ? new[] { T("I’ve come to buy.", "Vim comprar."), T("I’ve come to sell.", "Vim vender."),
                    T("Temper", "Temperar") }
                : null;
            // TOWN.BIN 0x61B2BC–0x61B7D4.
            string prompt = _wreathItemSale
                ? (_barryOffers.Count > 0 ? T("Choose an item to sell.", "Escolha um item para vender.")
                    : T("You have no items available to sell.", "Você não tem itens disponíveis para vender."))
                : services != null ? string.Empty : buying
                ? _hospitalHerbShop ? T("Choose an item.", "Escolha um item.") :
                    T("Due to the ancient ruins, we’ve seen an increase in hunters, so as a result we’re always out of items.\nSo there’s not much to sell.\nWhat are you looking for.",
                        "Por causa das ruínas antigas, tem vindo mais caçadores e, por isso, as mercadorias estão sempre acabando.\nEntão não há muito para vender.\nO que você procura.")
                : _barryOffers.Count > 0 ? T("Thanks to the tower, I’ve got many buyers.  I’m very thankful that you’ll sell.\nWhat are you willing to sell?",
                    "Graças à torre, tenho muitos compradores. Fico muito grato por você querer vender.\nO que você está disposto a vender?")
                : T("You have no unequipped gear I can buy.", "Você não tem equipamento desequipado que eu possa comprar.");
            FlexText(_barryFeedback ?? prompt);
            int first = _barrySelection / BarryRowsPerPage * BarryRowsPerPage;
            for (int i = first; i < Mathf.Min(first + BarryRowsPerPage, BarryOptionCount); i++)
                FlexButton(i, services != null ? services[i] : buying
                    ? $"{InventoryItemName(BarryStockItem(i))}   {StockOffer(i).Price}G"
                    : $"{InventoryItemName(_barryOffers[i].Item)}   {_barryOffers[i].Price}G", i == _barrySelection,
                    cursed: services == null && !buying ? _barryOffers[i].Item : null);
            FlexFooter(first > 0, first + BarryRowsPerPage < BarryOptionCount);
            PickBarryRow(FlexShowCentered(width, height), first);
        }
    }
}
