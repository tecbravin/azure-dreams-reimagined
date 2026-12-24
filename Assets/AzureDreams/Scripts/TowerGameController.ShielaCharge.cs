using System;
using System.Collections.Generic;
using AzureDreams.Core;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private const int ShielaBallChargePrice = 200;
        private bool _shielaChargeOpen;

        private void ShielaChargeMenu(NPCController npc)
        {
            _shielaChargeOpen = true;
            var choices = new List<(string Label, Action Apply)>();
            var items = _townInventory.DungeonItems;
            for (int i=0;i<items.Count;i++)
            {
                var ball=items[i];
                if (!CanRechargeBall(ball)) continue;
                int index=i;
                choices.Add(($"{InventoryItemName(ball)} — {BallChargeText(ball)}", () => ShielaConfirmCharge(npc,index,ball)));
            }
            if (choices.Count==0)
            {
                StoryTalk(npc,"You have no orbs that can receive another charge.","Você não tem orbes que possam receber mais uma carga.",()=>ShielaTopics(npc));
                return;
            }
            choices.Add((T("Back","Voltar"),()=>ShielaTopics(npc)));
            StoryAsk(npc,"Choose an orb. Each charge costs 200 G.","Escolha um orbe. Cada carga custa 200 G.",choices.ToArray());
        }

        private void ShielaConfirmCharge(NPCController npc,int index,DungeonItemEntry ball)
        {
            int most=AffordableSteps(_gold,MaxRechargeableBallCharges+1-ball.Param,_=>ShielaBallChargePrice);
            if (most==0)
            {
                StoryTalk(npc,"You don't have enough gold.","Você não tem ouro suficiente.",()=>ShielaChargeMenu(npc));
                return;
            }
            _upgradeAmount=new UpgradeAmount
            {
                Title="Shiela", Max=most, ActionEn="Charge", ActionPt="Carregar",
                Question=count=>T($"Raise the charges of {InventoryItemName(ball)} from {ball.Param} to {ball.Param+count} for {count*ShielaBallChargePrice} G?",
                    $"Aumentar as cargas de {InventoryItemName(ball)} de {ball.Param} para {ball.Param+count} por {count*ShielaBallChargePrice} G?"),
                Back=()=>ShielaChargeMenu(npc),
                Confirm=count=>
                {
                    if (!TryShielaChargeBall(index,ball,count))
                    {
                        StoryTalk(npc,"That orb can no longer be charged.","Esse orbe não pode mais ser carregado.",()=>ShielaChargeMenu(npc));
                        return;
                    }
                    PlayRetailSound(RetailSfx.Restore);
                    StoryTalk(npc,$"Charges added: {count}.",$"Cargas adicionadas: {count}.",()=>ShielaChargeMenu(npc));
                }
            };
        }

        private bool TryShielaChargeBall(int index,DungeonItemEntry expected,int charges=1)
        {
            if (_area!=Area.Town || !_interior || _interior.interiorId!=FortuneHouseInterior || charges<1 || _gold<charges*ShielaBallChargePrice || expected==null) return false;
            var items=_townInventory.DungeonItems;
            if (index<0 || index>=items.Count) return false;
            var ball=items[index];
            if (!CanRechargeBall(ball) || ball.Kind!=expected.Kind || ball.Subtype!=expected.Subtype || ball.Param!=expected.Param || ball.Flags!=expected.Flags) return false;
            if (ball.Param+charges>MaxRechargeableBallCharges+1) return false;
            ball.Param=(sbyte)(ball.Param+charges);
            if (!_townInventory.ReplaceDungeonItem(index,ItemSystem.Kind.Ball,ball)) return false;
            _gold-=charges*ShielaBallChargePrice;
            PersistTownProgress();
            return true;
        }
    }
}
