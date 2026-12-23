using System.Collections;
using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Owner-requested ending for Bet's boasts (not original): once Koh beats all five records, Bet waits in the
    /// carpenter's shop; when every construction is finished too, Bet gives him a Heelan egg and leaves for good.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const string BetBeatenKey = "bet.beaten.";
        private const string BetEggGivenKey = "bet.dragon_egg_given"; // it was a Dragon egg at first; the key stays for old saves
        private GameObject _betGiftEgg;

        private static readonly (string Game, string RecordKey, int Record)[] BetChallenges =
        {
            ("bowling", BowlingBestKey, BetBowlingRecord),
            ("moles", "arcade.moles.best", BetMoleRecord),
            ("batting", "arcade.batting.best", BetBattingRecord),
            ("racetrack", RaceTotalWon, BetRacePrize),
            ("casino", CasinoTotalWonKey, BetCasinoPrize)
        };

        /// <summary>Marks every game whose record was beaten; true when all of them were.</summary>
        private static bool BeatBetEverywhere()
        {
            bool all = true;
            foreach (var (game, key, record) in BetChallenges)
            {
                if (TownSaveVariables.GetBool(BetBeatenKey + game)) continue;
                if (TownSaveVariables.GetInt(key) > record) TownSaveVariables.SetBool(BetBeatenKey + game, true);
                else all = false;
            }
            return all;
        }

        private static bool EveryConstructionFinished() =>
            System.Array.TrueForAll(BuildingProjects, project => ProjectBuilt(project));

        private void SpawnCarpenterBet()
        {
            if (!BeatBetEverywhere() || TownSaveVariables.GetBool(BetEggGivenKey)) return;
            PlaceExtraResident("carpenter_bet", "Bet", new Vector3(12f, 0f, 15f), Vector3.back);
        }

        private bool CarpenterBetTalk(NPCController npc)
        {
            bool finished = EveryConstructionFinished();
            return StoryTalk(npc,
                "I thought I could beat you at gaming, but you always come out on top, so maybe I could win at charity.",
                "Eu pensei que poderia ganhar de você no jogo, mas você sempre sai por cima, então talvez pudesse ganhar na caridade.",
                () =>
                {
                    if (!finished) { FaceResident(npc, Vector3.back); return; }
                    StoryTalk(npc,
                        "My friend Tonka here says you've helped everyone in town, so the only way to beat that is by helping you.",
                        "Meu amigo Tonka aqui diz que você ajudou todo mundo na cidade, então o único jeito de ganhar disso é ajudando você.",
                        () => StartCoroutine(PlayBetEggGift(npc)));
                });
        }

        private IEnumerator PlayBetEggGift(NPCController bet)
        {
            var room = _interior;
            bool Interrupted() => room != _interior || !bet || !_player;
            _homeFarewellAnimating = true; // holds the input, like the farewell at home
            try
            {
                yield return new WaitForSecondsRealtime(1.2f);
                if (Interrupted()) yield break;
                yield return WaitForStoryLine(bet, "This is a very rare egg, and you'll make better use of it than I would.",
                    "Esse é um ovo muito raro e você vai usá-lo melhor do que eu.", null);
                if (Interrupted()) yield break;
                if (!_townInventory.HasSpace() || _townInventory.TotalItems + FamiliarInventoryCount >= Inventory.SlotCapacity)
                {
                    yield return WaitForStoryLine(bet, "Your bag is full. Make some room and come talk to me again.",
                        "Sua sacola está cheia. Abra espaço e venha falar comigo de novo.", null);
                    yield break;
                }

                var egg = MonsterEgg.Create((byte)MonsterSpecies.HEELAN, true);
                _townInventory.AddDungeonItem(egg);
                TownSaveVariables.SetBool(BetEggGivenKey, true);
                PersistTownProgress();
                var cell = new Vector2Int(Mathf.RoundToInt(_player.transform.position.x), Mathf.RoundToInt(_player.transform.position.z));
                _betGiftEgg = CreateEggView(cell, egg, _player.transform.position.y);
                if (_betGiftEgg) BindGroundItemIcon(_betGiftEgg, ItemIconName(egg.Kind, egg.Subtype, GroundIconSlot(egg.Kind, egg.Subtype)));
                PlayRetailSound(RetailSfx.Lift);
                _message = T($"Received {InventoryItemName(egg)}!", $"Recebeu {InventoryItemName(egg)}!");
                // Koh holds it overhead (PresentLift and the egg's position follow in LateUpdate).
                yield return new WaitForSecondsRealtime(1.6f);
                RemoveBetGiftEgg();
                if (Interrupted()) yield break;

                yield return WaitForStoryLine(bet, "Take good care of it.", "Cuide bem dele.", null);
                if (Interrupted()) yield break;
                // To the front of the doorway first: a straight line would cut the wall beside it.
                var door = HomeEntry(room);
                yield return PlayStoryWalk(bet, RetailTownActorPosition(door + InteriorDoorInward(room) * 1.4f, 0f), 1.1f);
                if (Interrupted()) yield break;
                yield return PlayStoryWalk(bet, RetailTownActorPosition(door, 0f), 0.6f);
                if (bet) bet.gameObject.SetActive(false);
            }
            finally
            {
                RemoveBetGiftEgg();
                _homeFarewellAnimating = false;
            }
        }

        private void RemoveBetGiftEgg()
        {
            if (_betGiftEgg) RemoveGenerated(_betGiftEgg);
            _betGiftEgg = null;
        }
    }
}
