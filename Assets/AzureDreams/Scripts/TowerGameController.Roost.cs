using System;
using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private const string RoostQuestKey = "town.roost.stage";
        private const string RoostFirstRewardDayKey = "town.roost.firstRewardDay";
        private const string RoostClaimedDayKey = "town.roost.claimedDay";
        // User placement: four tiles farther down (+Z), just above the herb rows at Z107..111.
        private static readonly Vector2Int RoostFieldCell = new(80, 105);

        private void SpawnRoost()
        {
            if (!UsingRetailTown || !TownRetailScriptFlags.CreatePersistent().IsFlagSet(WindmillQuestCompleteFlag))
                return;

            var cell = RoostFieldCell;
            for (int radius = 0; radius <= 4; radius++)
            for (int z = -radius; z <= radius; z++)
            for (int x = -radius; x <= radius; x++)
            {
                if (Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) != radius) continue;
                cell = RoostFieldCell + new Vector2Int(x, z);
                if (StoryResidentCellOpen(cell))
                {
                    PlaceRoost(cell);
                    return;
                }
            }
        }

        private void PlaceRoost(Vector2Int cell)
        {
            var root = new GameObject("Roost");
            root.transform.SetParent(transform, false);
            root.transform.position = RetailTownActorPosition(CellPosition(cell), 0f);
            root.transform.rotation = Quaternion.LookRotation(Vector3.forward);
            _generated.Add(root);
            var stats = root.AddComponent<CharacterStats>();
            stats.characterId = "roost";
            stats.displayName = "Roost";
            stats.portraitTexture = Resources.Load<Texture2D>("Town/RoostPortrait");
            var npc = root.AddComponent<NPCController>();
            npc.npcId = "roost";
            npc.ConfigureConversation(_townFlow.State);
            _townPeople.Add(npc);
            _npcCells.Add(cell);
            _townBuildings.Add(new Rect(cell.x - .38f, cell.y - .30f, .76f, .60f));

            // Pixel-art sprite bank (Tools/generate_roost_sprite.py): idle in 4 directions.
            RetailResidentBanks.ApplyBank(root, "roost");
            root.AddComponent<AzureDreamsReimagined.Rendering.ActorSpriteDepth>();
        }

        private bool RoostDialogue(NPCController npc)
        {
            // Turn to face Koh (the sprite picks one of its 4 directions from this).
            if (_player)
            {
                var toward = _player.transform.position - npc.transform.position; toward.y = 0f;
                if (toward.sqrMagnitude > 0.001f) npc.transform.rotation = Quaternion.LookRotation(toward);
            }
            int stage = TownSaveVariables.GetInt(RoostQuestKey);
            if (stage == 0)
            {
                if (HasRoostFamiliar(MonsterSpecies.BLUME))
                    return OfferRoostFamiliar(npc, MonsterSpecies.BLUME);
                return StoryTalk(npc,
                    "Could you help me out? I could use a Blume to tend this herb field. Bring one along if you find one.",
                    "Pode me dar uma mão? Um Blume me ajudaria a cuidar deste campo de ervas. Se encontrar um, traga-o aqui.");
            }

            if (stage == 1 && !HasRoostFamiliar(MonsterSpecies.SNOWMAN))
                return StoryTalk(npc, "A Snowman could keep my herbs cool. Could you bring one?",
                    "Um Snowman poderia manter minhas ervas frescas. Você pode trazer um?", () => ShowRoostExistingReward(npc));
            if (stage == 1 && HasRoostFamiliar(MonsterSpecies.SNOWMAN))
                return OfferRoostFamiliar(npc, MonsterSpecies.SNOWMAN);
            if (StoryDay < TownSaveVariables.GetInt(RoostFirstRewardDayKey) ||
                TownSaveVariables.GetInt(RoostClaimedDayKey, -1) == StoryDay)
                return StoryTalk(npc, "Come see me after your next trip to the Tower.",
                    "Passe aqui quando voltar da próxima viagem à Torre.");

            var random = new System.Random(unchecked(StoryDay * 7919 + 731));
            byte first = (byte)random.Next(1, 8);
            if (stage == 1)
                return StoryTalk(npc, "I've got an herb for you from today's harvest.",
                    "Separei uma erva da colheita de hoje para você.", () => GiveRoostHerb(npc, first));

            byte second = (byte)(((first - 1 + random.Next(1, 7)) % 7) + 1);
            byte third;
            do { third = (byte)random.Next(1, 8); } while (third == first || third == second);
            return StoryAsk(npc, "Pick one herb from today's harvest.", "Escolha uma erva da colheita de hoje.",
                RoostHerbChoice(npc, first), RoostHerbChoice(npc, second), RoostHerbChoice(npc, third),
                (T("Later", "Depois"), null));
        }

        private bool HasRoostFamiliar(MonsterSpecies species) =>
            (_familiarDefinition && _familiarActor.Species == (byte)species && _parkedFamiliarActor == null) ||
            _bagFamiliars.Exists(entry => !entry.Temporary && entry.Actor.Species == (byte)species);

        private bool OfferRoostFamiliar(NPCController npc, MonsterSpecies species)
        {
            bool blume = species == MonsterSpecies.BLUME;
            return StoryAsk(npc,
                blume ? "Is that a Blume? Would you leave it here to help me grow herbs?" :
                    "A Snowman could keep my herbs cool. Would you let it stay here?",
                blume ? "Esse é um Blume? Você o deixaria aqui para me ajudar a cultivar ervas?" :
                    "Um Snowman poderia manter minhas ervas frescas. Você o deixaria ficar aqui?",
                (blume ? T("Give Blume", "Dar Blume") : T("Give Snowman", "Dar Snowman"),
                    () => CompleteRoostTrade(npc, species)),
                (T("Keep my familiar", "Ficar com meu familiar"), () =>
                {
                    if (!blume) ShowRoostExistingReward(npc);
                }));
        }

        private void ShowRoostExistingReward(NPCController npc)
        {
            if (StoryDay < TownSaveVariables.GetInt(RoostFirstRewardDayKey) ||
                TownSaveVariables.GetInt(RoostClaimedDayKey, -1) == StoryDay) return;
            byte herb = (byte)new System.Random(unchecked(StoryDay * 7919 + 731)).Next(1, 8);
            StoryTalk(npc, "I've got an herb for you from today's harvest.",
                "Separei uma erva da colheita de hoje para você.", () => GiveRoostHerb(npc, herb));
        }

        private void CompleteRoostTrade(NPCController npc, MonsterSpecies species)
        {
            bool blume = species == MonsterSpecies.BLUME;
            if (TownSaveVariables.GetInt(RoostQuestKey) != (blume ? 0 : 1) || !HasRoostFamiliar(species)) return;
            var reserve = _bagFamiliars.Find(entry => !entry.Temporary && entry.Actor.Species == (byte)species);
            if (reserve != null)
            {
                _bagFamiliars.Remove(reserve);
                if (reserve == _blueCollarFamiliar) _blueCollarFamiliar = null;
            }
            else
            {
                PutFamiliarInBag();
                _familiarDefinition = null;
                _hatchedSpecies = 0;
                _familiarActor = new ActorRecord();
                _familiarHealth = 0;
                _familiarInBag = _familiarDefeated = _familiarWaiting = false;
                TownSaveVariables.SetString(FamiliarNicknameKey, "");
                if (_bagFamiliars.Count > 0) ActivateBagFamiliar(_bagFamiliars[0]);
            }
            TownSaveVariables.SetInt(RoostQuestKey, blume ? 1 : 2);
            if (blume) TownSaveVariables.SetInt(RoostFirstRewardDayKey, StoryDay + 1);
            RefreshInventoryCommands();
            PersistTownProgress();
            if (!blume) SpawnRoostSnowman();
            StoryTalk(npc, blume ? "Thanks! After your next Tower trip, I'll share my harvest with you." :
                    "Thank you! With Snowman's help, I'll have three herbs for you to choose from.",
                blume ? "Obrigado! Depois da sua próxima viagem à Torre, vou dividir a colheita com você." :
                    "Obrigado! Com a ajuda do Snowman, vou ter três ervas para você escolher.",
                blume ? () => StoryTalk(npc, "A Snowman could keep my herbs cool. Could you bring one?",
                    "Um Snowman poderia manter minhas ervas frescas. Você pode trazer um?") : null);
        }

        private (string Label, Action Apply) RoostHerbChoice(NPCController npc, byte subtype) =>
            (InventoryItemName(RoostHerb(subtype)), () => GiveRoostHerb(npc, subtype));

        private static DungeonItemEntry RoostHerb(byte subtype) =>
            ItemSystem.CreateFloorItem(subtype, ItemSystem.Kind.Herb, 0);

        private void GiveRoostHerb(NPCController npc, byte subtype)
        {
            if (TownSaveVariables.GetInt(RoostClaimedDayKey, -1) == StoryDay) return;
            if (_townInventory.TotalItems + FamiliarInventoryCount >= Inventory.SlotCapacity)
            {
                StoryTalk(npc, "Make some room in your bag first.", "Abra um espaço na sua bolsa primeiro.");
                return;
            }
            var herb = RoostHerb(subtype);
            _townInventory.AddDungeonItem(herb);
            TownSaveVariables.SetInt(RoostClaimedDayKey, StoryDay);
            PersistTownProgress();
            string name = InventoryItemName(herb);
            StoryTalk(npc, $"Here you go: {name}.", $"Aqui está: {name}.");
        }
    }
}
