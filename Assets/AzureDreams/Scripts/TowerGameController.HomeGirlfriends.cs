using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Mornings after a tower run: the girls whose route is complete wait in Koh's living room, talk to
    /// him, and all run to him when he tries to leave the house (TOWN.BIN 0x415F73–0x41779A).
    /// Only Nico, Selfi, Fur and Mia do this in the original (the list at 0x80017BD0 is 1, 2, 3, 6);
    /// Patty, Vivian and Cherrl wake him up and go back to work.
    /// </summary>
    public sealed partial class TowerGameController
    {
        internal const string HomeGirlfriendsMorningKey = "home.girlfriends_morning";
        // Wake-up entry, love flag (CountHomeHelpers) and resident id, in the order of the original list.
        private static readonly (int Entry, int LoveFlag, string Id, string Name)[] HomeGirlfriends =
        {
            (1, 5230, "nico", "Nico"), (2, 5234, "selfi", "Selfi"), (3, 5232, "fur", "Fur"), (6, 5236, "mia", "Mia")
        };
        private readonly HashSet<string> _homeGirlfriendsTalked = new();
        private bool _homeFarewellAnimating, _homeFarewellSkipNeedsRelease;
        private Coroutine _homeFarewell;
        private TownInteriorScene _homeFarewellRoom;
        private float _homeFarewellSkipHeld;
        // Two standing bodies plus a little room to pass.
        private const float HomeWalkwayClearance = 2f * TownActorRadius + 0.3f;

        private static bool IsHomeGirlfriend(string id) => Array.Exists(HomeGirlfriends, girl => girl.Id == id);

        private void BeginHomeGirlfriendsMorning()
        {
            TownSaveVariables.SetBool(HomeGirlfriendsMorningKey,
                TownRetailStoryEventSelector.CountHomeHelpers(TownReputation.Read()) > 0);
            _homeGirlfriendsTalked.Clear();
            SpawnHomeGirlfriends();
        }

        private void SpawnHomeGirlfriends()
        {
            if (HouseIndex < 0 || !TownSaveVariables.GetBool(HomeGirlfriendsMorningKey)) return;
            var reputation = TownReputation.Read();
            var places = new List<Vector3>();
            foreach (var girl in HomeGirlfriends)
            {
                if (!reputation.IsFlagSet(girl.LoveFlag) ||
                    _townPeople.Exists(person => person && person.npcId == girl.Id)) continue;
                if (!TryHomeGirlfriendPlace(places, out var point)) continue;
                places.Add(point);
                var cell = new Vector2Int(Mathf.RoundToInt(point.x), Mathf.RoundToInt(point.z));
                SpawnStoryResident(girl.Id, girl.Id, girl.Name, cell, RetailTownActorPosition(point, 0f));
            }
        }

        // The native positions were not decoded. Flood the living-room floor from the door, so every place
        // can be walked to, and keep the door, the passages, the furniture and the family clear.
        private bool TryHomeGirlfriendPlace(List<Vector3> taken, out Vector3 point)
        {
            // The level 1 living room is small: stand closer together there, never on furniture.
            var walkway = HomeWalkway();
            foreach (float room in new[] { 1f, 0.75f, 0.55f })
                if (TryHomeGirlfriendPlace(taken, walkway, room, out point)) return true;
            point = default;
            return false;
        }

        // Koh's way from the bedroom to the street door, on quarter tiles: nobody may stand in it.
        private List<Vector3> HomeWalkway()
        {
            var path = new List<Vector3>();
            var entry = HomeEntry(_interior);
            var bedroom = HomeLayoutCell(HouseIndex, BedroomDoors[HouseIndex]);
            var start = new Vector2Int(Mathf.RoundToInt(entry.x * 4f), Mathf.RoundToInt(entry.z * 4f));
            var goal = bedroom * 4;
            var previous = new Dictionary<Vector2Int, Vector2Int> { [start] = start };
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(start);
            Vector2Int? end = null;
            while (queue.Count > 0 && previous.Count < 20000 && end == null)
            {
                var node = queue.Dequeue();
                foreach (var step in new[] { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left })
                {
                    var next = node + step;
                    if (previous.ContainsKey(next)) continue;
                    var position = new Vector3(next.x * 0.25f, 0f, next.y * 0.25f);
                    bool atDoor = new Vector2(position.x - entry.x, position.z - entry.z).magnitude < 0.6f;
                    if (!atDoor && !TownPositionOpen(position)) continue;
                    previous[next] = node;
                    if ((next - goal).sqrMagnitude <= 4) { end = next; break; }
                    queue.Enqueue(next);
                }
            }
            if (end is not { } last) return path;
            for (var node = last; node != start; node = previous[node])
                path.Add(new Vector3(node.x * 0.25f, 0f, node.y * 0.25f));
            return path;
        }

        private bool TryHomeGirlfriendPlace(List<Vector3> taken, List<Vector3> walkway, float spacing, out Vector3 point)
        {
            point = default;
            var entry = HomeEntry(_interior);
            var start = new Vector2Int(Mathf.RoundToInt(entry.x), Mathf.RoundToInt(entry.z));
            var queue = new Queue<Vector2Int>();
            var seen = new HashSet<Vector2Int> { start };
            queue.Enqueue(start);
            float best = float.MaxValue;
            bool found = false;
            float FlatDistance(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;
            while (queue.Count > 0 && seen.Count < 2048)
            {
                var cell = queue.Dequeue();
                foreach (var step in new[] { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left })
                {
                    var next = cell + step;
                    if (!seen.Add(next) || IsInHomeBedroom(HouseIndex, next)) continue;
                    var candidate = CellPosition(next);
                    candidate.y = TownTerrainHeight(candidate);
                    if (candidate.y is < -0.2f or > 0.2f) continue;
                    // The doorway itself may sit partly outside the walkable grid.
                    if (!TownPositionOpen(candidate) && FlatDistance(candidate, entry) > 1.6f) continue;
                    queue.Enqueue(next);
                    float fromDoor = FlatDistance(candidate, entry);
                    if (fromDoor < 3f * spacing || !TownPositionOpen(candidate) ||
                        FlatDistance(candidate, HomeHutMarker(HouseIndex)) < 2f * spacing ||
                        FlatDistance(candidate, BathDoorPosition(HouseIndex)) < 2f * spacing ||
                        (_player && FlatDistance(candidate, _player.transform.position) < 1.5f) ||
                        HomecomingFurnitureNear(candidate, HomecomingBodyRadius * spacing)) continue;
                    if (_townPeople.Exists(person => person && FlatDistance(person.transform.position, candidate) < 1.4f * spacing) ||
                        taken.Exists(place => FlatDistance(place, candidate) < 1.4f * spacing) ||
                        walkway.Exists(place => FlatDistance(place, candidate) < HomeWalkwayClearance)) continue;
                    // Gather them in the part of the room Koh crosses on his way out.
                    float score = Mathf.Abs(fromDoor - 4.5f);
                    if (score >= best) continue;
                    best = score;
                    point = candidate;
                    found = true;
                }
            }
            return found;
        }

        // Conversation in the living room, before he leaves.
        private bool HomeGirlfriendTalk(NPCController npc)
        {
            if (HouseIndex < 0 || !npc || !IsHomeGirlfriend(npc.npcId) || npc == _wakeUpVisitor ||
                !TownSaveVariables.GetBool(HomeGirlfriendsMorningKey)) return false;
            if (BeforeBeldoMorning) return HomeGirlfriendBeforeBeldo(npc);
            bool first = _homeGirlfriendsTalked.Add(npc.npcId);
            switch (npc.npcId)
            {
                case "nico":
                    // TOWN.BIN 0x415F73–0x41627F.
                    if (first)
                        NicoAsk(npc, NicoNeutral, "Are you going to the tower today too?", "Você vai à torre hoje também?",
                            (T("Yes I’m going", "Sim, eu vou."), () => NicoTalk(npc, NicoNeutral,
                                "Is that so, well, be careful.", "É mesmo? Bom, tome cuidado.")),
                            (T("I’m not going", "Não vou."), () => NicoTalk(npc, NicoPlayful,
                                "That’s great! You’ve got to get some rest once in a while.",
                                "Que bom! Você precisa descansar de vez em quando.", () => WeedyHomeReply("Yup!", "Isso!"))));
                    else
                        NicoPages(npc, NicoNeutral, null,
                            ("I realize that it’s your own decision to go to the tower, {name}, so I’m not going to stop you.",
                                "Eu sei que ir à torre é uma decisão sua, {name}, então não vou impedir você."),
                            ("Don’t exhaust yourself.", "Não se esgote."),
                            ("Don’t give up, but at the same time be careful right to the end.",
                                "Não desista, mas tome cuidado até o fim."),
                            ("I do worry about you.", "Eu me preocupo mesmo com você."));
                    return true;
                case "selfi":
                    // TOWN.BIN 0x41670E–0x4169AF.
                    if (first)
                        SelfiAsk(npc, 0, "Are you on your way out?", "Já está de saída?",
                            (T("I’m going.", "Já vou."), () => SelfiTalkSequence(npc, null,
                                new SelfiStoryLine(0, "Take care, see you later.\nMr. {name}.", "Cuide-se. Até mais,\nSr. {name}."),
                                new SelfiStoryLine(4, "Oh my! What are you doing!? You’re embarrassing me!",
                                    "Minha nossa! O que está fazendo!? Você está me deixando sem graça!"))),
                            (T("I’m not going yet.", "Ainda não vou sair."), () => SelfiTalkSequence(npc, null,
                                new SelfiStoryLine(0, "Well then, watch my beautiful body as you wish, get down on your knees,",
                                    "Pois bem, contemple minha beleza à vontade, ajoelhe-se,"),
                                new SelfiStoryLine(0, "and when I put my foot forward.", "e quando eu puser o pé à frente."),
                                new SelfiStoryLine(4, "Oh! I was being my imaginary self, that was not the real me.",
                                    "Ah! Eu estava fantasiando, aquela não era eu de verdade."))));
                    else SelfiTalk(npc, 0, "Good Luck!", "Boa sorte!");
                    return true;
                case "fur":
                    // TOWN.BIN 0x416EE2–0x416FDE.
                    FurSequence(npc, 0, null,
                        ("You're going to the tower today too, aren't you?\nYou're not the brightest,\nwhich worries me a bit.",
                            "Vai à torre hoje também, né?\nVocê não é dos mais espertos,\ne isso me preocupa um pouco."),
                        ("Go out and make some cash!", "Vá lá e ganhe um bom dinheiro!"));
                    return true;
                default:
                    // TOWN.BIN 0x41745C–0x417531.
                    MiaWakeUpFlustered(npc);
                    return true;
            }
        }

        // Called when Koh touches the front door. True while the girls hold him (or are about to).
        private bool TryStartHomeFarewell()
        {
            if (_homeFarewellAnimating) return true;
            if (HouseIndex < 0 || _changingInterior || _carriedItem != null ||
                !TownSaveVariables.GetBool(HomeGirlfriendsMorningKey)) return false;
            var girls = new List<NPCController>();
            int waker = TownSaveVariables.GetInt(TownReputation.WakeEntryKey);
            foreach (var girl in HomeGirlfriends)
            {
                var npc = _townPeople.Find(person => person && person.isActiveAndEnabled && person.npcId == girl.Id);
                if (!npc) continue;
                // The one who woke him up speaks first.
                if (girl.Entry == waker) girls.Insert(0, npc);
                else girls.Add(npc);
            }
            if (girls.Count == 0) return false;
            if (_wakeUpVisitor) return true; // still walking out of the bedroom
            _homeFarewellSkipHeld = 0f;
            _homeFarewellSkipNeedsRelease = _cancel?.IsPressed() == true;
            _homeFarewellRoom = _interior;
            _homeFarewell = StartCoroutine(PlayHomeFarewell(girls));
            return true;
        }

        private bool HomeFarewellPlaying => _homeFarewell != null && _interior && _interior == _homeFarewellRoom && !_changingInterior;

        // Hold cancel, like every other scene: the girls let him go and he walks out.
        private bool HandleHomeFarewellSkip()
        {
            if (!HomeFarewellPlaying) { _homeFarewell = null; return false; }
            bool held = Application.isFocused && _cancel?.IsPressed() == true;
            if (!held) _homeFarewellSkipNeedsRelease = false;
            if (!held || _homeFarewellSkipNeedsRelease) { _homeFarewellSkipHeld = 0f; return false; }
            _homeFarewellSkipHeld += Time.unscaledDeltaTime;
            if (_homeFarewellSkipHeld < KewneSkipHoldSeconds) return false;
            StopCoroutine(_homeFarewell); // also ends the nested walks and lines
            _homeFarewell = null;
            _homeFarewellAnimating = false;
            CloseStoryPrompt(finishWakeUpVisit: false);
            FinishHomeFarewell();
            return true;
        }

        private void FinishHomeFarewell()
        {
            TownSaveVariables.SetBool(HomeGirlfriendsMorningKey, false);
            TownSaveVariables.Save();
            StartCoroutine(LeaveInterior());
        }

        private IEnumerator PlayHomeFarewell(List<NPCController> girls)
        {
            _homeFarewellAnimating = true;
            var room = _interior;
            bool Interrupted() => room != _interior || !_player;
            try
            {
                var koh = _player.transform.position;
                var inward = InteriorDoorInward(room).normalized;
                var side = Vector3.Cross(Vector3.up, inward);
                // Around Koh, on the room side of the door.
                var spots = new[]
                {
                    koh + inward * 1.1f, koh + inward * 0.75f + side * 0.95f,
                    koh + inward * 0.75f - side * 0.95f, koh + inward * 2f
                };
                TurnKohTowards(inward);

                // The first one calls him, then reaches him.
                yield return HomeFarewellLine(girls[0], HomeFarewellPart.Leaving);
                if (Interrupted()) yield break;
                yield return WalkGirlToKoh(girls[0], spots[0]);
                if (Interrupted()) yield break;
                yield return HomeFarewellLine(girls[0], HomeFarewellPart.TakeCare);
                if (Interrupted()) yield break;
                yield return HugKoh(girls[0]);
                if (Interrupted()) yield break;
                yield return HomeFarewellLine(girls[0], HomeFarewellPart.Kiss);

                // With a rival in the house nobody stays behind: one protests, then all of them cling to him.
                for (int i = 1; i < girls.Count; i++)
                {
                    if (Interrupted()) yield break;
                    yield return WalkGirlToKoh(girls[i], spots[i]);
                    if (Interrupted()) yield break;
                    if (i == 1) yield return HomeFarewellLine(girls[i], HomeFarewellPart.Protest);
                    if (Interrupted()) yield break;
                    yield return HomeFarewellLine(girls[i], HomeFarewellPart.MeToo);
                    if (Interrupted()) yield break;
                    yield return HugKoh(girls[i]);
                }
                if (Interrupted()) yield break;
                if (girls.Count > 1) yield return new WaitForSecondsRealtime(0.5f);
                if (Interrupted()) yield break;

                FinishHomeFarewell();
            }
            finally { _homeFarewellAnimating = false; _homeFarewell = null; }
        }

        private void TurnKohTowards(Vector3 direction)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.0001f) return;
            _townFacing = new Vector2(direction.x, direction.z).normalized;
            if (_kohSprite) _kohSprite.SetFacing(_townFacing);
            _player.GetComponent<ActorLocomotionView>()?.Present(direction, 0f, false);
        }

        private IEnumerator WalkGirlToKoh(NPCController girl, Vector3 spot)
        {
            if (!girl) yield break;
            var room = _interior;
            spot = RetailTownActorPosition(spot, 0f);
            yield return WalkWakeUpVisitor(girl, spot);
            if (!girl || room != _interior) yield break;
            // The route search refuses cells taken by the other girls; cover the last steps directly.
            float left = Vector3.Distance(girl.transform.position, spot);
            if (left > 0.05f) yield return PlayStoryWalk(girl, spot, Mathf.Clamp(left / 5f, 0.1f, 1.2f));
            if (!girl || !_player || room != _interior) yield break;
            FaceGirlToKoh(girl);
            TurnKohTowards(girl.transform.position - _player.transform.position);
        }

        private void FaceGirlToKoh(NPCController girl)
        {
            var facing = _player.transform.position - girl.transform.position;
            facing.y = 0f;
            if (facing.sqrMagnitude > 0.0001f) girl.transform.rotation = Quaternion.LookRotation(facing);
            girl.GetComponent<ActorLocomotionView>()?.Present(facing, 0f, false);
        }

        private IEnumerator HugKoh(NPCController girl)
        {
            if (!girl || !_player) yield break;
            var koh = _player.transform.position;
            var offset = girl.transform.position - koh;
            offset.y = 0f;
            var close = koh + offset.normalized * 0.5f;
            close.y = girl.transform.position.y;
            yield return PlayStoryWalk(girl, close, 0.16f);
            if (girl && _player) FaceGirlToKoh(girl);
        }

        private enum HomeFarewellPart { Leaving, TakeCare, Kiss, Protest, MeToo }

        // Waits for the player to close the line; input is only held between lines.
        private IEnumerator HomeFarewellLine(NPCController girl, HomeFarewellPart part)
        {
            if (!girl) yield break;
            var (expression, english, portuguese) = HomeFarewellText(girl.npcId, part);
            var room = _interior;
            _homeFarewellAnimating = false;
            StoryTalk(girl, english, portuguese, girl.npcId switch
            {
                "nico" => NicoPortrait(expression),
                "selfi" => SelfiPortrait(expression),
                "fur" => FurPortrait(expression),
                _ => MiaPortrait(expression)
            });
            while (_storySpeaker && _storySpeaker == girl && room == _interior) yield return null;
            _homeFarewellAnimating = true;
        }

        // Expressions: the script sets 5 (Nico), 4 (Selfi and Fur) and 2 (Mia) before these lines.
        private static (int Expression, string English, string Portuguese) HomeFarewellText(string id, HomeFarewellPart part) =>
            (id, part) switch
            {
                // 0x416285
                ("nico", HomeFarewellPart.Leaving) => (5, "Ah, {name}, are you leaving now!?", "Ah, {name}, já está de saída!?"),
                ("nico", HomeFarewellPart.TakeCare) => (5, "Take good care of yourself, and be careful.", "Se cuida, hein? E tome cuidado."),
                ("nico", HomeFarewellPart.Protest) => (5, "Hey, ah, wait, don’t get so close like that!", "Ei, ah, espera, não gruda nele desse jeito!"),
                ("nico", HomeFarewellPart.MeToo) => (5, "What do you think you’re doing! Meee tooo!", "O que você pensa que está fazendo!? Eu também!!"),
                // 0x4169B6
                ("selfi", HomeFarewellPart.Leaving) => (4, "Ah, Mr. {name}.  Are you leaving?", "Ah, Sr. {name}. Já vai sair?"),
                ("selfi", HomeFarewellPart.TakeCare) => (4, "I’m going to root for you all the way!", "Vou torcer por você o tempo todo!"),
                ("selfi", HomeFarewellPart.Protest) => (4,
                    "You realize you’re being rude!\nGet away from Mr. {name}!\nCan’t you hear me?  Get away from him!",
                    "Que falta de educação!\nSaia de perto do Sr. {name}!\nNão está me ouvindo? Largue ele!"),
                ("selfi", HomeFarewellPart.MeToo) => (4, "Me too!", "Eu também!"),
                // 0x416FE5
                ("fur", HomeFarewellPart.Leaving) => (4, "Um, {name}, are you off!?", "Ei, {name}, já tá indo!?"),
                ("fur", HomeFarewellPart.TakeCare) => (4, "See you, take care!", "Até mais, se cuida!"),
                ("fur", HomeFarewellPart.Protest) => (4, "Hey, uh, oo, get away!\nDon’t stick so closely!", "Ei, ah, sai daí!\nNão gruda tanto nele!"),
                ("fur", HomeFarewellPart.MeToo) => (4, "What are you doing!\nWo, me too!", "O que você tá fazendo!?\nE-eu também!"),
                // 0x417555
                ("mia", HomeFarewellPart.Leaving) => (2, "Um, ah Mr. {name}.\nAre you on your way out?", "Hum, ah, Sr. {name}.\nVocê já vai sair?"),
                ("mia", HomeFarewellPart.TakeCare) => (2, "...go and do your best!", "...vá e dê o seu melhor!"),
                ("mia", HomeFarewellPart.Kiss) => (2, "Kiss, kiss.\nEeeeeeek\nMy heart’s pounding like a stopwatch!",
                    "Smack, smack.\nKyaaaaa!\nMeu coração está disparado!"),
                ("mia", HomeFarewellPart.Protest) => (2, "Oh no, that’s not the right thing to do!\nPlease, don’t stick so close to me!",
                    "Ah, não, isso não se faz!\nPor favor, não grude tanto nele!"),
                ("mia", HomeFarewellPart.MeToo) => (2, "That’s not fair, me too!", "Não é justo, eu também!"),
                (_, HomeFarewellPart.Kiss) => (id == "nico" ? 5 : 4, "Kiss, kiss.", "Smack, smack."),
                _ => (0, string.Empty, string.Empty)
            };
    }
}
