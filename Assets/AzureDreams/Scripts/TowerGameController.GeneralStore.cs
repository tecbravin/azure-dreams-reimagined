using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private const string GeneralStoreInterior = "Interior_16_general_store";
        private const string GeneralStorePurchases = "home.general_store_purchases";
        private const string HomeWallpaperKey = "home.wallpaper";
        private const int GeneralStoreRows = 5;
        private enum GeneralStorePage { Closed, Services, Buy, Purchased }

        // Prices documented from the PS1 shop. IDs are stable across save slots.
        private static readonly (string Id, string English, string Portuguese, int Price, bool Unique)[] GeneralStock =
        {
            ("bed", "Bed", "Cama", 2500, false),
            ("canopy", "Canopy", "Dossel", 6000, false),
            ("table", "Table", "Mesa", 500, false),
            ("bonsai", "Bonsai", "Bonsai", 1000, false),
            ("plant", "Plant", "Planta", 2500, false),
            ("carpet_1", "Carpet 1", "Tapete 1", 1000, false),
            ("carpet_2", "Carpet 2", "Tapete 2", 2000, false),
            ("carpet_3", "Carpet 3", "Tapete 3", 5000, false),
            ("tiger_fur", "Tiger Fur", "Pele de tigre", 8000, false),
            ("stuffed_deer", "Stuffed Deer", "Cervo empalhado", 1000, false),
            ("painting", "Painting", "Quadro", 1000, false),
            ("scrolls", "Scrolls", "Pergaminhos decorativos", 5000, false),
            ("poster", "Poster", "Pôster", 10000, false),
            ("wallpaper_1", "Wallpaper 1", "Papel de parede 1", 1000, false),
            ("wallpaper_2", "Wallpaper 2", "Papel de parede 2", 5000, false),
            ("wallpaper_3", "Wallpaper 3", "Papel de parede 3", 3000, false),
            ("sculpture", "Sculpture", "Escultura", 12000, false),
            ("something", "Something", "Alguma coisa", 5000, false),
            ("tv", "TV", "Televisão", 2000, false),
            ("fridge", "Fridge", "Geladeira", 2000, false),
            ("washer", "Washing Machine", "Máquina de lavar", 1500, false),
            ("range", "Range", "Fogão", 1500, false),
            ("light", "Light", "Luminária", 1000, false),
            ("telephone", "Telephone", "Telefone", 5000, false),
            ("trophy", "Trophy", "Troféu", 5000, false),
            ("vest", "Good Vest", "Colete", 500, true),
            ("jacket", "Jacket", "Jaqueta", 1000, true),
            ("trousers", "Trousers", "Calça", 800, true),
            ("shoes", "Shoes", "Sapatos", 500, true),
            ("aura_bike", "Aura Bike", "Moto de aura", 20000, true),
            ("booster", "Booster", "Propulsor", 15000, true),
            ("music_box", "Music Box", "Caixa de música", 700, false),
            // Gifts (item kind 12, ids 11-14; prices from the SLUS item records 0x80072348-0x80072384).
            // Cream is bought here in the original (Ghosh's scene, TOWN.BIN 0x40B2FA); the others share
            // the gift category and are assumed to be sold alongside it.
            ("gift_cream", "Cream", "Creme", 100, false),
            ("gift_roses", "Roses", "Rosas", 400, false),
            ("gift_hand_bag", "Hand Bag", "Bolsa", 1500, false),
            ("gift_ring", "Ring", "Anel", 8000, false)
        };

        private static int GiftSubtype(string id) => id switch
        {
            "gift_cream" => 11, "gift_roses" => 12, "gift_hand_bag" => 13, "gift_ring" => 14, _ => 0
        };

        private GeneralStorePage _generalStorePage;
        private readonly List<int> _generalStoreStockRows = new();
        private readonly List<int> _generalStorePurchasedRows = new();
        private int _generalStoreSelection;
        private bool _generalStoreConfirm;
        private string _generalStoreFeedback;
        private bool InGeneralStore => _interior && _interior.interiorId == GeneralStoreInterior;

        private void SetGeneralStorePage(GeneralStorePage page)
        {
            _generalStorePage = page;
            _generalStoreSelection = 0;
            _generalStoreConfirm = false;
            _generalStoreFeedback = null;
            _generalStoreStockRows.Clear();
            _generalStorePurchasedRows.Clear();
            if (page == GeneralStorePage.Buy)
            {
                int houseRank = CurrentHomeRank;
                for (int i = 0; i < GeneralStock.Length; i++)
                    if (houseRank > 0 || GeneralStock[i].Id is not ("telephone" or "trophy"))
                        _generalStoreStockRows.Add(i);
            }
            else if (page == GeneralStorePage.Purchased)
                for (int i = 0; i < GeneralStock.Length; i++)
                    if (GeneralStoreOwned(GeneralStock[i].Id) > 0) _generalStorePurchasedRows.Add(i);
        }

        private static int GeneralStoreOwned(string item) => TownSaveVariables.GetInt(GeneralStorePurchases + "." + item);

        private int GeneralStoreOptionCount => _generalStorePage switch
        {
            GeneralStorePage.Services => 2, // Buy, Purchases; leaving is the door button
            GeneralStorePage.Buy => _generalStoreStockRows.Count,
            GeneralStorePage.Purchased => _generalStorePurchasedRows.Count,
            _ => 0
        };

        private bool HandleGeneralStoreInput()
        {
            if (_generalStorePage == GeneralStorePage.Closed) return false;
            if (!InGeneralStore)
            {
                SetGeneralStorePage(GeneralStorePage.Closed);
                return false;
            }
            if (_cancel?.WasPressedThisFrame() == true) BackFromGeneralStore();
            else if (_interact?.WasPressedThisFrame() == true)
            {
                if (_generalStoreConfirm) BuyGeneralStoreItem();
                else if (GeneralStoreOptionCount > 0) ChooseGeneralStoreRow(_generalStoreSelection);
            }
            else if (!_generalStoreConfirm && GeneralStoreOptionCount > 0 && InputAvailable)
            {
                int step = MenuDirectionPressed(1) ? -1 : MenuDirectionPressed(2) ? 1 : 0;
                int row = Mathf.Clamp(_generalStoreSelection + step, 0, GeneralStoreOptionCount - 1);
                if (row != _generalStoreSelection) PlayRetailSound(RetailSfx.Cursor);
                _generalStoreSelection = row;
            }
            return true;
        }

        private void BackFromGeneralStore()
        {
            PlayRetailSound(RetailSfx.Cancel);
            if (_generalStoreConfirm)
            {
                _generalStoreConfirm = false;
                _generalStoreFeedback = null;
            }
            else SetGeneralStorePage(_generalStorePage == GeneralStorePage.Services ? GeneralStorePage.Closed : GeneralStorePage.Services);
        }

        private void ChooseGeneralStoreRow(int index)
        {
            if (_generalStorePage == GeneralStorePage.Purchased) return;
            PlayRetailSound(RetailSfx.Confirm);
            if (_generalStorePage == GeneralStorePage.Services)
                SetGeneralStorePage(index == 0 ? GeneralStorePage.Buy :
                    index == 1 ? GeneralStorePage.Purchased : GeneralStorePage.Closed);
            else
            {
                _generalStoreSelection = index;
                _generalStoreConfirm = true;
                _generalStoreFeedback = null;
            }
        }

        private void BuyGeneralStoreItem()
        {
            if (!InGeneralStore || !_generalStoreConfirm || _generalStorePage != GeneralStorePage.Buy) return;
            var item = GeneralStock[_generalStoreStockRows[_generalStoreSelection]];
            int owned = GeneralStoreOwned(item.Id);
            // Music boxes are carried consumables, including in saves that
            // already record a previous purchase; never treat them as unique furniture.
            if (item.Id != "music_box" && item.Unique && owned > 0)
            {
                _generalStoreFeedback = T("You already bought this item.", "Você já comprou este item.");
                PlayTradeSound(false);
                return;
            }
            if (item.Id == "booster" && GeneralStoreOwned("aura_bike") == 0)
            {
                _generalStoreFeedback = T("You need the Aura Bike first.", "Você precisa comprar a Moto de aura primeiro.");
                PlayTradeSound(false);
                return;
            }
            if (_gold < item.Price)
            {
                _generalStoreFeedback = T("You haven't got enough money.", "Você não tem dinheiro suficiente.");
                PlayTradeSound(false);
                return;
            }
            if (GiftSubtype(item.Id) > 0)
            {
                if (!_townInventory.HasSpace())
                {
                    _generalStoreFeedback = T("There is no room in your inventory.", "Não há espaço no inventário.");
                    PlayTradeSound(false);
                    return;
                }
                _townInventory.AddDungeonItem(new AzureDreams.Core.DungeonItemEntry((byte)GiftSubtype(item.Id), 12, 0, 0));
            }
            if (item.Id == "music_box")
            {
                if (!_townInventory.HasSpace())
                {
                    _generalStoreFeedback = T("There is no room in your inventory.", "Não há espaço no inventário.");
                    PlayTradeSound(false);
                    return;
                }
                _townInventory.AddDungeonItem(new AzureDreams.Core.DungeonItemEntry(4, 13, 0, 0));
            }
            if (item.Id.StartsWith("wallpaper_", System.StringComparison.Ordinal))
                TownSaveVariables.SetString(HomeWallpaperKey, item.Id);
            // Gifts are carried items, not furnishings: they never enter the "Purchased" list.
            if (GiftSubtype(item.Id) == 0)
                TownSaveVariables.SetInt(GeneralStorePurchases + "." + item.Id, owned == int.MaxValue ? owned : owned + 1);
            _gold -= item.Price;
            RecordFurPurchase();
            _generalStoreConfirm = false;
            _generalStoreFeedback = T($"Thank you very much!\n{item.English} will be set up at Koh's house.",
                $"Muito obrigada!\n{item.Portuguese} será colocado na casa do Koh.");
            if (item.Id == "music_box")
                _generalStoreFeedback = T("Music Box added to your inventory.", "Caixa de música adicionada ao inventário.");
            else if (item.Id is "vest" or "jacket" or "trousers" or "shoes" or "aura_bike" or "booster")
                // Original: these goods are only recorded as owned; nothing is set up in the house.
                _generalStoreFeedback = T("Thank you very much!", "Muito obrigada!");
            PlayTradeSound(true);
            TownEventBus.Publish(TownEventBus.EventId.ShopPurchased, item.Id);
            if (item.Id == "music_box" && owned == 0 && FindStoryActor("fur") is { } fur && fur)
            {
                SetGeneralStorePage(GeneralStorePage.Closed);
                // TOWN.BIN 0x410744 and 0x4107A9, after buying the music box.
                FurSequence(fur, 4, () => SetGeneralStorePage(GeneralStorePage.Buy),
                    ("It's a gem.  You've got a great sense for quality.", "É uma joia. Você sabe reconhecer qualidade."),
                    ("You've made an excellent purchase if I may say so myself, {name}.", "Foi uma excelente compra, se posso dizer, {name}."));
            }
        }

        [System.Serializable]
        private sealed class GeneralStoreCatalog
        {
            public GeneralStoreCatalogEntry[] entries;
        }

        [System.Serializable]
        private sealed class GeneralStoreCatalogEntry
        {
            public string id;
            public string iconAsset;
            public string description;
            public string descriptionPtBr;
        }

        private readonly System.Collections.Generic.Dictionary<string, Texture2D> _generalStoreIcons = new();
        private Dictionary<string, GeneralStoreCatalogEntry> _generalStoreEntries;

        private GeneralStoreCatalogEntry FindGeneralStoreEntry(string id)
        {
            if (_generalStoreEntries == null)
            {
                _generalStoreEntries = new Dictionary<string, GeneralStoreCatalogEntry>();
                var asset = AssetMode.Load<TextAsset>("Town/GeneralStore/catalog");
                var entries = asset ? JsonUtility.FromJson<GeneralStoreCatalog>(asset.text)?.entries : null;
                if (entries != null)
                    foreach (var entry in entries)
                        if (entry != null && !string.IsNullOrEmpty(entry.id)) _generalStoreEntries[entry.id] = entry;
            }

            return _generalStoreEntries.TryGetValue(id, out var item) ? item : null;
        }

        private Texture2D GeneralStoreIcon(string id)
        {
            if (GiftSubtype(id) > 0) return SuppliedItemSprite("gift_box")?.texture;
            string iconAsset = FindGeneralStoreEntry(id)?.iconAsset;
            string key = string.IsNullOrEmpty(iconAsset) ? id : iconAsset;
            if (!_generalStoreIcons.TryGetValue(key, out var icon))
            {
                string path = key == "music_box" ? "Tower/MusicBox" : "Town/GeneralStore/" + key;
                _generalStoreIcons[key] = icon = AssetMode.Load<Texture2D>(path);
            }
            return icon;
        }

        private string GeneralStoreDescription(string id)
        {
            var entry = FindGeneralStoreEntry(id);
            if (entry == null) return string.Empty;
            string english = entry.description ?? string.Empty;
            return T(english, string.IsNullOrEmpty(entry.descriptionPtBr) ? english : entry.descriptionPtBr);
        }

        private void DrawGeneralStore(float width, float height)
        {
            if (_generalStorePage == GeneralStorePage.Closed) return;
            int count = GeneralStoreOptionCount;
            string title = T("General Store · Fur", "Loja Geral · Fur");
            if (!_generalStoreConfirm && count > GeneralStoreRows)
            {
                int pages = (count + GeneralStoreRows - 1) / GeneralStoreRows;
                title += $" ({_generalStoreSelection / GeneralStoreRows + 1}/{pages})";
            }
            FlexBegin(title);
            if (_generalStoreConfirm)
            {
                var item = GeneralStock[_generalStoreStockRows[_generalStoreSelection]];
                FlexText(_generalStoreFeedback ??
                    T($"Buy {item.English} for {item.Price} G?", $"Comprar {item.Portuguese} por {item.Price} G?"), _bodyStyle);
                FlexText(GeneralStoreDescription(item.Id), icon: GeneralStoreIcon(item.Id));
                FlexPair(0, WithInteractHint("Confirm", "Confirmar"), FlexBack, null, selectedIndex: 0);
                switch (FlexShowCentered(width, height))
                {
                    case 0: BuyGeneralStoreItem(); break;
                    case FlexBack: BackFromGeneralStore(); break;
                }
                return;
            }
            string prompt = _generalStorePage switch
            {
                GeneralStorePage.Services => T("What can I do for you?", "Em que posso ajudar?"),
                GeneralStorePage.Buy => T("Choose an item to buy.", "Escolha um item para comprar."),
                _ => GeneralStoreOptionCount == 0 ? T("You haven't bought anything yet.", "Você ainda não comprou nenhum item.") :
                    T("Your purchases", "Suas compras")
            };
            FlexText(_generalStoreFeedback ?? prompt);
            int first = _generalStoreSelection / GeneralStoreRows * GeneralStoreRows;
            for (int i = first; i < Mathf.Min(first + GeneralStoreRows, count); i++)
            {
                string label;
                Texture2D rowIcon = null;
                if (_generalStorePage == GeneralStorePage.Services)
                    label = i == 0 ? T("Buy", "Comprar") : T("Purchases", "Compras");
                else
                {
                    bool buying = _generalStorePage == GeneralStorePage.Buy;
                    var item = GeneralStock[buying ? _generalStoreStockRows[i] : _generalStorePurchasedRows[i]];
                    rowIcon = GeneralStoreIcon(item.Id);
                    label = T(item.English, item.Portuguese) + (buying ? $"   {item.Price} G" : $"   ×{GeneralStoreOwned(item.Id)}");
                }
                FlexButton(i, label, i == _generalStoreSelection, rowIcon);
            }
            FlexFooter(first > 0, first + GeneralStoreRows < count);
            int picked = FlexShowCentered(width, height);
            switch (picked)
            {
                case -1: break;
                case FlexPrevious: _generalStoreSelection = first - GeneralStoreRows; PlayRetailSound(RetailSfx.Cursor); break;
                case FlexNext: _generalStoreSelection = first + GeneralStoreRows; PlayRetailSound(RetailSfx.Cursor); break;
                case FlexBack: BackFromGeneralStore(); break;
                default: _generalStoreSelection = picked; ChooseGeneralStoreRow(picked); break;
            }
        }
    }
}
