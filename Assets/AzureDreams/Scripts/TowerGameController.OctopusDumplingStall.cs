using AzureDreams.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using AzureDreamsReimagined.Rendering;

namespace AzureDreamsReimagined
{
    /// <summary>Shin's windmill-quest food stand and its single-item shop.</summary>
    public sealed partial class TowerGameController
    {
        private const string OctopusDumplingStandId = "octopus_dumpling_stall";
        private const byte OctopusDumplingId = 3;
        private const int OctopusDumplingPrice = 100;
        // The retail stall opens on the field northwest of Isaac after the windmill repair.
        private static readonly Vector2 OctopusDumplingStandPosition = new(36f, 55f);

        private bool _octopusDumplingStallOpen;
        private bool _octopusDumplingConfirm;
        private string _octopusDumplingFeedback;

        private bool OctopusDumplingStallAvailable => UsingRetailTown &&
            TownRetailScriptFlags.CreatePersistent().IsFlagSet(WindmillQuestCompleteFlag);

        private static bool IsOctopusDumplings(DungeonItemEntry item) =>
            item != null && item.Kind == QuestItemKind && item.Subtype == OctopusDumplingId;

        private DungeonItemEntry CreateOctopusDumplings() =>
            new(OctopusDumplingId, QuestItemKind, 0, 0);

        private void CreateOctopusDumplingStall()
        {
            if (!OctopusDumplingStallAvailable) return;

            var center = new Vector3(OctopusDumplingStandPosition.x, 0f, OctopusDumplingStandPosition.y);
            center.y = TownTerrainHeight(center);
            var root = new GameObject("Shin's Octopus Dumpling Stand");
            root.transform.SetParent(transform, true);
            root.transform.position = center;
            _generated.Add(root);

            // Reconstructed from the supplied retail screenshot: a low storefront,
            // a projecting counter and three trays, instead of the former awning.
            var art = new GameObject("Shin kiosk art");
            art.transform.SetParent(root.transform, false);
            // Turned around: the counter and Shin face +z (the street side), the kiosk body sits behind them at -z.
            art.transform.localPosition = new Vector3(0f, 0f, -.9f);
            art.transform.localRotation = Quaternion.identity;
            art.AddComponent<TownOctopusStallView>().Configure();
            // Shin (person slot 34, F_act_sinn, bank "sinn") behind the counter: a real resident, so he
            // has his name, can be talked to and speaks the original lines (ShinStall).
            if (!FindStoryActor("shin"))
            {
                var spot = center + new Vector3(0f, 0.025f, -.9f);
                SpawnStoryResident("dar", "shin", "Shin", new Vector2Int(Mathf.RoundToInt(spot.x), Mathf.RoundToInt(spot.z)), spot);
                if (FindStoryActor("shin") is { } shin)
                {
                    shin.transform.position = spot;
                    shin.transform.rotation = Quaternion.LookRotation(Vector3.forward);
                    shin.enabled = false; // stays behind the counter
                    if (shin.TryGetComponent<RetailTownResidentSpriteView>(out var view)) view.ShowFrontPose = true;
                }
            }

            var interaction = root.AddComponent<TownObject>();
            interaction.objectId = OctopusDumplingStandId;
            interaction.message = T("Shin's Octopus Dumplings: 100G.", "Bolinhos de polvo do Shin: 100G.");
            interaction.interactionRadius = 1.65f;
            interaction.persistInteraction = false;
            _townObjects.Add(interaction);
            // One solid block from the counter front to the back wall: nobody can step behind the counter,
            // while the stand interaction (radius from the root) still reaches Shin across it.
            AddTownBuilding(new Rect(center.x - 2.05f, center.z - 3.1f, 4.1f, 3.3f));
        }

        private const int TakoyakiGiftFlag = 4811; // F_takoyaki_morau

        /// <summary>
        /// Shin's lines (TOWN.BIN 0x2DC76A-0x2DCA96, speaker 0x22 = slot 34). First visit after the opening:
        /// a free order for the celebration (sets F_takoyaki_morau). Then the purchase question; without the
        /// money he gives it anyway ("you thief!"). The price is a variable in the script (shown as 100G).
        /// "(...can't wait any longer)" is used when the bag is full (the branch for it was not decoded).
        /// </summary>
        private bool ShinStall(NPCController shin)
        {
            if (!shin) return false;
            var flags = TownRetailScriptFlags.CreatePersistent();
            bool GiveDumplings()
            {
                if (!_townInventory.HasSpace()) return false;
                _townInventory.AddDungeonItem(CreateOctopusDumplings());
                PlayRetailSound(RetailSfx.Confirm);
                PersistTownProgress();
                return true;
            }
            void Full() => StoryTalk(shin, "(...can't wait any longer)", "(...não aguento mais esperar)");
            if (!flags.IsFlagSet(TakoyakiGiftFlag))
                return TownDialogueSequence(shin, null, () =>
                    {
                        if (!GiveDumplings()) { Full(); return; }
                        flags.SetBit(TakoyakiGiftFlag);
                        PersistTownProgress();
                        StoryTalk(shin, "(got octopus ball.)", "(ganhou bolinhos de polvo.)");
                    },
                    ("I started an octopus ball\nrestaurant, thanks to you.", "Abri uma barraca de bolinhos\nde polvo, graças a você."),
                    ("Take some for today's opening\ncelebration.", "Leve alguns para comemorar\na inauguração."));
            return StoryAsk(shin, $"Hey, {{name}}. Octopus balls are\n{OctopusDumplingPrice}G, do you want to buy some?",
                $"Ei, {{name}}. Os bolinhos de polvo custam\n{OctopusDumplingPrice}G, quer comprar?",
                (T("OK, I'll buy some.", "Tá, vou comprar."), () =>
                {
                    if (!_townInventory.HasSpace()) { Full(); return; }
                    if (_gold >= OctopusDumplingPrice)
                    {
                        _gold -= OctopusDumplingPrice;
                        GiveDumplings();
                        TownEventBus.Publish(TownEventBus.EventId.ShopPurchased, "octopus_dumplings");
                        StoryTalk(shin, "Here you go. One order ready\nto go.\n(got octopus ball.)",
                            "Aqui está. Uma porção\npara viagem.\n(ganhou bolinhos de polvo.)");
                        return;
                    }
                    GiveDumplings();
                    StoryTalk(shin, "Don't you have any money?\nWell it's alright, take it,\nyou thief!",
                        "Você não tem dinheiro?\nTudo bem, pode levar,\nseu ladrãozinho!",
                        () => StoryTalk(shin, "(got octopus ball.)", "(ganhou bolinhos de polvo.)"));
                }),
                (T("No thank you.", "Não, obrigado."), () =>
                    StoryTalk(shin, "Is that right?\nWell, next time maybe.", "É mesmo?\nFica pra próxima, então.")));
        }

        private void OpenOctopusDumplingStall()
        {
            // Original flow: Shin's dialogue (the old custom shop window is no longer opened).
            _townObjectDialogueOpen = false;
            _rowanOfferPending = false;
            if (FindStoryActor("shin") is { } shin && ShinStall(shin))
            {
                // The object interaction put the town flow in TownDialogue; the story prompt never releases it
                // (only the old shop window and the notice path did), which froze Koh after buying or cancelling.
                StartCoroutine(ReleaseTownFlowAfterShin());
                return;
            }
            _townObjectDialogueOpen = false;
            _rowanOfferPending = false;
            _octopusDumplingStallOpen = true;
            _octopusDumplingConfirm = false;
            _octopusDumplingFeedback = null;
            if (_townFlow) _townFlow.State.TrySet(TownGameState.State.TownDialogue);
            PlayRetailSound(RetailSfx.Confirm);
        }

        private System.Collections.IEnumerator ReleaseTownFlowAfterShin()
        {
            yield return null;
            while (_storySpeaker || _activeTownNpc) yield return null;
            if (_townFlow && _townFlow.State.Current == TownGameState.State.TownDialogue && !_townObjectDialogueOpen)
                _townFlow.State.TrySet(TownGameState.State.TownIdle);
        }

        private void CloseOctopusDumplingStall()
        {
            _octopusDumplingStallOpen = false;
            _octopusDumplingConfirm = false;
            _octopusDumplingFeedback = null;
            if (_townFlow) _townFlow.State.TrySet(TownGameState.State.TownIdle);
        }

        private bool HandleOctopusDumplingStallInput()
        {
            if (!_octopusDumplingStallOpen) return false;
            if (_area != Area.Town || !OctopusDumplingStallAvailable)
            {
                CloseOctopusDumplingStall();
                return false;
            }

            if (_cancel?.WasPressedThisFrame() == true)
            {
                PlayRetailSound(RetailSfx.Cancel);
                if (_octopusDumplingConfirm)
                {
                    _octopusDumplingConfirm = false;
                    _octopusDumplingFeedback = null;
                }
                else CloseOctopusDumplingStall();
            }
            else if (_interact?.WasPressedThisFrame() == true)
            {
                if (_octopusDumplingConfirm) BuyOctopusDumplings();
                else
                {
                    _octopusDumplingConfirm = true;
                    _octopusDumplingFeedback = null;
                    PlayRetailSound(RetailSfx.Confirm);
                }
            }
            return true;
        }

        private void BuyOctopusDumplings()
        {
            if (!_octopusDumplingStallOpen || !_octopusDumplingConfirm) return;
            if (_gold < OctopusDumplingPrice)
            {
                _octopusDumplingFeedback = T("You don't have enough gold.", "Você não tem ouro suficiente.");
                PlayTradeSound(false);
                return;
            }
            if (!_townInventory.HasSpace())
            {
                _octopusDumplingFeedback = T("Your inventory is full.", "Seu inventário está cheio.");
                PlayTradeSound(false);
                return;
            }

            _townInventory.AddDungeonItem(CreateOctopusDumplings());
            _gold -= OctopusDumplingPrice;
            PersistTownProgress();
            _octopusDumplingConfirm = false;
            _octopusDumplingFeedback = T("Thank you. Enjoy the dumplings!", "Obrigado. Aproveite os bolinhos!");
            PlayRetailSound(RetailSfx.Confirm);
            TownEventBus.Publish(TownEventBus.EventId.ShopPurchased, "octopus_dumplings");
        }

        private void DrawOctopusDumplingStall(float width, float height)
        {
            if (!_octopusDumplingStallOpen) return;
            FlexBegin(T("Shin's Octopus Dumplings", "Bolinhos de polvo do Shin"));
            if (_octopusDumplingConfirm)
            {
                FlexText(_octopusDumplingFeedback ?? T("Buy Dumplings for 100G?", "Comprar bolinhos por 100G?"));
                FlexPair(0, WithInteractHint("Confirm", "Confirmar"), FlexBack, null, selectedIndex: 0);
                switch (FlexShowCentered(width, height))
                {
                    case 0: BuyOctopusDumplings(); break;
                    case FlexBack:
                        _octopusDumplingConfirm = false;
                        _octopusDumplingFeedback = null;
                        PlayRetailSound(RetailSfx.Cancel);
                        break;
                }
                return;
            }

            FlexText(_octopusDumplingFeedback ??
                T("Delicious Octopus Dumplings. They restore HP and MP in the Tower.",
                    "Deliciosos bolinhos de polvo. Eles recuperam PV e PM na Torre."));
            FlexButton(0, T("Dumplings   100G", "Bolinhos de polvo   100G"), selected: true);
            FlexFooter(false, false);
            switch (FlexShowCentered(width, height))
            {
                case 0:
                    _octopusDumplingConfirm = true;
                    _octopusDumplingFeedback = null;
                    PlayRetailSound(RetailSfx.Confirm);
                    break;
                case FlexBack: CloseOctopusDumplingStall(); break;
            }
        }
    }
}
