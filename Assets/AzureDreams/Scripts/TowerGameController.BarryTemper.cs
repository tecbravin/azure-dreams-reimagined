using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private static bool BarryCanTemper(DungeonItemEntry item) => item!=null &&
            (CanTemperEquipment(item,false)||CanTemperEquipment(item,true)) && item.Subtype>0 &&
            !(item.Kind==ItemSystem.Kind.Sword && item.Subtype is 14 or 15) && ItemSystem.GetEquipmentModifier(item)<MaximumTemper;
        private static int BarryTemperPrice(DungeonItemEntry item) => TemperStepPrice(item,1);
        // Step n costs the level it reaches times 100 G (at least 100 G).
        private static int TemperStepPrice(DungeonItemEntry item,int step) => Mathf.Max(1,ItemSystem.GetEquipmentModifier(item)+step)*100;
        private static int TemperTotalPrice(DungeonItemEntry item,int steps)
        {
            int total=0;
            for(int step=1;step<=steps;step++)total+=TemperStepPrice(item,step);
            return total;
        }

        private void ReadBarryTemperOffers()
        {
            _barryOffers.Clear();
            var items=_townInventory.DungeonItems;
            for(int i=0;i<items.Count;i++)
                if(BarryCanTemper(items[i]))_barryOffers.Add((i,items[i],BarryTemperPrice(items[i])));
        }

        private bool TryBarryTemper(int index,DungeonItemEntry expected,int steps=1)
        {
            if(_area!=Area.Town || ! _interior || _interior.interiorId!=BlacksmithInterior || expected==null)return false;
            var items=_townInventory.DungeonItems;
            if(index<0||index>=items.Count)return false;
            var item=items[index];
            if(!BarryCanTemper(item)||item.Kind!=expected.Kind||item.Subtype!=expected.Subtype||item.Param!=expected.Param||item.Flags!=expected.Flags)return false;
            if(steps<1||ItemSystem.GetEquipmentModifier(item)+steps>MaximumTemper)return false;
            int price=TemperTotalPrice(item,steps);
            if(_gold<price)return false;
            item.Param=(sbyte)(item.Param+steps);
            if(!_townInventory.ReplaceDungeonItem(index,item.Kind,item))return false;
            _gold-=price;
            PersistTownProgress();
            return true;
        }

        private void OpenBarryTemper(int row)
        {
            _barrySelection=row;
            var offer=_barryOffers[row];
            int most=AffordableSteps(_gold,MaximumTemper-ItemSystem.GetEquipmentModifier(offer.Item),step=>TemperStepPrice(offer.Item,step));
            if(most==0){_barryFeedback=T("You don't have enough money.","Você não tem dinheiro suficiente.");return;}
            _barryFeedback=null;
            _upgradeAmount=new UpgradeAmount
            {
                Title=BarryShopTitle(), Max=most, ActionEn="Temper", ActionPt="Temperar", Cursed=offer.Item,
                Question=count=>T($"Temper {InventoryItemName(offer.Item)} to {offer.Item.Param+count:+0;-0;+0} for {TemperTotalPrice(offer.Item,count)} G?",
                    $"Temperar {InventoryItemName(offer.Item)} para {offer.Item.Param+count:+0;-0;+0} por {TemperTotalPrice(offer.Item,count)} G?"),
                Confirm=count=>TradeBarryTemper(offer.Index,offer.Item,count)
            };
        }

        private void TradeBarryTemper(int index,DungeonItemEntry item,int steps)
        {
            bool done=TryBarryTemper(index,item,steps);
            if(done)PlayRetailSound(RetailSfx.Equip);
            int selection=_barrySelection;
            SetBarryShopPage(BarryShopPage.Temper);
            _barrySelection=Mathf.Clamp(selection,0,Mathf.Max(0,_barryOffers.Count-1));
            _barryFeedback=done ? T($"Improved by +{steps}.",$"Melhorado em +{steps}.") :
                T("That equipment can no longer be tempered.","Esse equipamento não pode mais ser temperado.");
        }

        // Same layout as Barry's buy/sell pages (BarryShop.DrawBarryShop): text 128-210, rows from 212, footer 350.
        private void DrawBarryTemper(float width, float height)
        {
            string title = BarryShopTitle();
            if (_barryOffers.Count > BarryRowsPerPage)
            {
                int pages = (_barryOffers.Count + BarryRowsPerPage - 1) / BarryRowsPerPage;
                title += $" ({_barrySelection / BarryRowsPerPage + 1}/{pages})";
            }
            FlexBegin(title);
            FlexText(_barryFeedback ?? (_barryOffers.Count==0 ?
                T("No swords, shields or Trained Wands below +99.","Nenhuma espada, escudo ou Varinha Treinada abaixo de +99.") :
                T("Temper: +1, up to +99. Cost: resulting level × 100 G.","Temperar: +1, até +99. Preço: nível resultante × 100 G.")));
            int first=(_barrySelection/BarryRowsPerPage)*BarryRowsPerPage;
            for(int i=first;i<Mathf.Min(first+BarryRowsPerPage,_barryOffers.Count);i++)
            {
                var offer=_barryOffers[i];
                FlexButton(i, $"{InventoryItemName(offer.Item)} → +{offer.Item.Param+1}   {offer.Price} G", _barrySelection==i, cursed: offer.Item);
            }
            FlexFooter(first>0, first+BarryRowsPerPage<_barryOffers.Count);
            PickBarryRow(FlexShowCentered(width, height), first);
        }
    }
}
