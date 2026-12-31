using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Theater audience and Vivian's dance staging, from the theater overlay (TOWN.BIN; script VA -> file =
    /// VA - 0x80010000 + 0x4AD188).
    ///  - Speaker table 0x4A1574: (u32 speaker, u32 script) for aniki 57, otouto 58, hunter1 52 and romi 33,
    ///    in three sets. The sets follow the theater's story (comedy only / Vivian newly dancing / Vivian's
    ///    fans). The flag that selects a set was not decoded, so the set is chosen from Vivian's route
    ///    stage (an inference). Text 0x4BD5D8-0x4BDE6E.
    ///  - Backup dancers: Mie and Kei (slots 39/40) beside Vivian, odori1 and odori2 (70/71) outside.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private static readonly Vector3 TheaterStageCentre = new(26.5f, 1f, 14.5f);
        private readonly List<(NPCController Npc, Vector3 Offset)> _theaterDancers = new();

        // ------------------------------------------------------------ audience
        private int TheaterAudienceSet
        {
            get
            {
                int stage = StoryStage("vivian");
                if (stage >= StoryComplete) return 2;
                return stage >= 5 && stage != 8 ? 1 : 0;
            }
        }

        private void SpawnTheaterAudience()
        {
            // Seat cells of the captured mesh (tiers X20..32 / Z22..27, stage up the screen at Z10..19):
            // row Z24 (y 1.0) and row Z25 (y 1.5), seats at X21, 24-25, 28-29, 32. Koh reaches the
            // audience through the foyer door (X18..19, Z20..21) and talks to them from the front rows.
            AddTheaterEntranceWall();
            var seats = new List<(string Id, string Name, Vector3 Seat)>
            {
                ("theater_aniki", T("Spectator", "Espectador"), new Vector3(24.5f, 1f, 24.5f)),
                ("theater_otouto", T("Spectator", "Espectador"), new Vector3(25.5f, 1f, 24.5f)),
                ("theater_hunter", T("Hunter", "Caçador"), new Vector3(32.5f, 1f, 24.5f)),
                // Mother and kids (added by request; not in the original theater).
                ("theater_mother", T("Woman", "Mulher"), new Vector3(28.5f, 1f, 24.5f)),
                ("theater_kid_1", T("Kid", "Criança"), new Vector3(29.5f, 1f, 24.5f)),
                ("theater_kid_2", T("Kid", "Criança"), new Vector3(29.5f, 1.5f, 25.5f)),
                ("theater_baba", OldLadyName, new Vector3(21.8f, 1f, 24.5f)), // owner request
            };
            if (TheaterAudienceSet == 0) seats.Add(("theater_romi", T("Old man", "Velho"), new Vector3(20.9f, 1f, 24.5f))); // shares the bench with the old lady
            foreach (var (id, name, position) in seats)
            {
                if (FindStoryActor(id)) continue;
                SpawnStoryResident("monster_shop_hunter", id, name, default, position);
                var npc = FindStoryActor(id);
                if (!npc) continue;
                npc.transform.position = position;
                npc.transform.rotation = Quaternion.LookRotation(Vector3.back);
                npc.GetComponent<ActorLocomotionView>()?.Present(Vector3.back, 0f, false);
            }
            RefreshTownNpcCells();
        }

        private bool TheaterAudienceTalk(NPCController npc)
        {
            if (StoryRoom != TheaterRoom || npc == null || !npc.npcId.StartsWith("theater_")) return false;
            if (npc.npcId == "theater_baba") return ForgottenResidentTalk(npc);
            var aniki = FindStoryActor("theater_aniki");
            var otouto = FindStoryActor("theater_otouto");
            var hunter = FindStoryActor("theater_hunter");
            var nico = FindStoryActor("nico_theater");
            int set = TheaterAudienceSet;
            switch (npc.npcId)
            {
                case "theater_mother" or "theater_kid_1" or "theater_kid_2": // added by request
                {
                    var mother = FindStoryActor("theater_mother");
                    var kid = npc.npcId == "theater_mother" ? FindStoryActor("theater_kid_1") : npc;
                    if (!mother) mother = npc;
                    if (!kid) kid = npc;
                    return StoryTalk(mother, "You two had better keep quiet, or I won't bring you here anymore!",
                        "É bom vocês ficarem quietos ou não trago mais vocês aqui!",
                        () => StoryTalk(kid, "Look, Mom, I can do Vivian's dance!\nChoo choo choo!",
                            "Olha, mãe, eu sei fazer a dança da Vivian!\nTchuu tchuu tchuu!",
                            () => StoryTalk(mother, "Oh, dear...", "Ai, ai...")));
                }
                case "theater_aniki" when set == 0: // 0x4BD5D8
                    return StoryTalk(npc, "Stand-up comedy is so much fun!\nI can't wait for it to start.",
                        "Comédia stand-up é muito divertida!\nMal posso esperar para começar.");
                case "theater_otouto" when set == 0: // 0x4BD655
                    return TownDialogueSequence(npc, null, null,
                        ("I really look forward to coming\nhere.", "Eu adoro vir\naqui."),
                        ("I can even put up with work\nknowing I can come here for a\ngood time.",
                            "Até aguento o trabalho\nsabendo que posso vir aqui\nme divertir."),
                        ("I'm so glad that guy built this\nplace.", "Que bom que aquele cara construiu\neste lugar."));
                case "theater_hunter" when set == 0: // 0x4BD777
                    return TownDialogueSequence(npc, null, null,
                        ("Hey, you're in the way.", "Ei, você está atrapalhando."),
                        ("Oh!  You!  I hear you built\nthis theater.", "Ah! Você! Ouvi dizer que você construiu\neste teatro."),
                        ("You've really done well in\nbuilding such a great place.", "Você mandou muito bem\nconstruindo um lugar tão bom."));
                case "theater_romi": // 0x4BD86C
                    return TownDialogueSequence(npc, null, null,
                        ("I'm in heaven, I'm in heaven.\nTo be able to see beautiful\ngirls in this beautiful dance.",
                            "Estou no céu, estou no céu.\nPoder ver lindas moças\nnesta linda dança."),
                        ("I'm in heaven, I've got to be\nin heaven.", "Estou no céu, só posso estar\nno céu."));

                case "theater_aniki" when set == 1: // 0x4BD970
                    return StoryTalk(npc, "The dancing is great, but I\ncan't wait to hear the stand-up\ncomedy.",
                        "A dança é ótima, mas mal posso\nesperar pelo número de\ncomédia.");
                case "theater_otouto" when set == 1: // 0x4BD9F8
                    return StoryTalk(npc, "All right!  Let's go, let's go,\none, two, three.", "Isso aí! Vamos lá, vamos lá,\num, dois, três.",
                        () => StoryTalk(aniki ? aniki : npc, "You fool.\nGet a grip on yourself.", "Seu bobo.\nSe controla.",
                            () => StoryTalk(npc, "Sorry, dude.", "Foi mal, cara.")));
                case "theater_hunter" when set == 1: // 0x4BDAC2
                    return StoryTalk(npc, "Vivian...\nShe was so much livelier when\nshe danced at the night club.",
                        "Vivian...\nEla era bem mais animada quando\ndançava na casa noturna.");

                case "theater_aniki" or "theater_otouto": // 0x4BDB50 / 0x4BDB7C (set 2)
                {
                    var big = aniki ? aniki : npc;
                    var little = otouto ? otouto : npc;
                    if (npc.npcId == "theater_aniki")
                        return StoryTalk(big, "Vivian!  I love you!", "Vivian! Eu te amo!", () => VivianFanChant(big, little));
                    return VivianFanChant(big, little);
                }
                case "theater_hunter": // 0x4BDC99 (set 2): the hunter, then Nico (speaker 11)
                {
                    var second = nico ? nico : npc;
                    return StoryTalk(npc, "Phew!  This is some kinda show,\nalright!", "Ufa! Que espetáculo,\nhein!",
                        () => TownDialogueSequence(second, null, null,
                            ("I hear that {name} made this\ntheater.", "Ouvi dizer que o {name} fez este\nteatro."),
                            ("Yup!  It certainly has the\nsmell of culture to it.", "Pois é! Tem mesmo um\ncheiro de cultura."),
                            ("I truly hope this will bring\nmore comfort to the people of\nthis city.",
                                "Espero mesmo que isto traga\nmais conforto para o povo\ndesta cidade."),
                            ("Man, {name} really is a\ncultural kind of guy.", "Puxa, o {name} é mesmo um\ncara culto.")));
                }
            }
            return false;
        }

        private bool VivianFanChant(NPCController big, NPCController little) =>
            StoryTalk(little, "Yeah!  Vivian's dancing is just\nawesome!", "É! A dança da Vivian é\ndemais!",
                () => StoryTalk(little, "L - O - V - E\nLove Me!", "A - M - O - R\nMe ame!",
                    () => StoryTalk(little, "V - I - V - I - A - N - !", "V - I - V - I - A - N - !",
                        () => StoryTalk(big, "You fool!\nYou're too loud!", "Seu bobo!\nVocê está alto demais!",
                            () => StoryTalk(little, "Sorry, dude.", "Foi mal, cara.")))));

        /// <summary>
        /// The captured mesh has no wall right of the entrance mat (X18..20, Z28..30): the foyer opened onto
        /// the strip outside the auditorium. A wall with the foyer's own wall texture closes it; it uses the
        /// interior's see-through shader and gets an occluder, so Koh shows through it like the other walls.
        /// </summary>
        private void AddTheaterEntranceWall()
        {
            if (!_interior || _interior.transform.Find("Theater entrance wall")) return;
            var interiorRenderer = _interior.GetComponent<MeshRenderer>();
            var materials = interiorRenderer ? interiorRenderer.sharedMaterials : null;
            var material = materials != null && materials.Length > 19 ? materials[19] : null;
            if (!material) return;
            var mesh = new Mesh { name = "Theater entrance wall" };
            Vector3 min = new(18f, 0f, 28f), max = new(20f, 4f, 30f);
            var vertices = new List<Vector3>(); var uv = new List<Vector2>(); var triangles = new List<int>();
            void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float width, float height)
            {
                int start = vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(width, 0)); uv.Add(new Vector2(width, height)); uv.Add(new Vector2(0, height));
                triangles.AddRange(new[] { start, start + 2, start + 1, start, start + 3, start + 2 });
            }
            float w = max.x - min.x, d = max.z - min.z, h = max.y;
            Face(new(min.x, 0, max.z), new(max.x, 0, max.z), new(max.x, h, max.z), new(min.x, h, max.z), w, h); // front (+Z)
            Face(new(max.x, 0, min.z), new(min.x, 0, min.z), new(min.x, h, min.z), new(max.x, h, min.z), w, h); // back
            Face(new(min.x, 0, min.z), new(min.x, 0, max.z), new(min.x, h, max.z), new(min.x, h, min.z), d, h); // foyer side
            Face(new(max.x, 0, max.z), new(max.x, 0, min.z), new(max.x, h, min.z), new(max.x, h, max.z), d, h); // outside
            Face(new(min.x, h, max.z), new(max.x, h, max.z), new(max.x, h, min.z), new(min.x, h, min.z), w, d); // top
            mesh.SetVertices(vertices); mesh.SetUVs(0, uv); mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var wall = new GameObject("Theater entrance wall");
            wall.transform.SetParent(_interior.transform, false);
            wall.AddComponent<MeshFilter>().sharedMesh = mesh;
            _constructionGeometry.Add(mesh);
            wall.AddComponent<MeshRenderer>().sharedMaterial = material;
            var occluder = new GameObject("See-through occluder") { layer = WallOccluderLayer };
            occluder.transform.SetParent(wall.transform, false);
            var collider = occluder.AddComponent<MeshCollider>();
            collider.sharedMesh = mesh;
            _wallOccluders.Add(collider);
        }

        // ------------------------------------------------------------ Vivian's dance
        private void SetupTheaterDance(NPCController vivian)
        {
            ClearTheaterDancers();
            // Two dancers on each side, a step behind her (further up the stage).
            var offsets = new[] { new Vector3(-2.6f, 0f, -1.6f), new Vector3(-1.3f, 0f, -1.1f),
                new Vector3(1.3f, 0f, -1.1f), new Vector3(2.6f, 0f, -1.6f) };
            for (int i = 0; i < 4; i++)
            {
                string id = "theater_dancer_" + (i + 1);
                var position = _theaterStage + offsets[i];
                SpawnStoryResident("monster_shop_hunter", id, i == 1 ? "Mie" : i == 2 ? "Kei" : T("Dancer", "Dançarina"), default, position);
                var dancer = FindStoryActor(id);
                if (!dancer) continue;
                // odori1 gold, odori2 red; Mie (blue) and Kei (green) keep their own colours.
                if (i is 0 or 3) dancer.GetComponent<RetailTownResidentSpriteView>()?.SetTheaterCostume(i == 3 ? 1 : 0);
                dancer.transform.position = position;
                dancer.enabled = false;
                _theaterDancers.Add((dancer, offsets[i]));
            }
            // Spotlight on Vivian (it follows her in AnimateTheaterDancers).
            var fixture = new GameObject("Dance spotlight");
            fixture.transform.SetParent(transform, false);
            var light = fixture.AddComponent<Light>();
            _lightPoolRescan = 0;
            light.type = LightType.Spot;
            light.range = 10f;
            light.spotAngle = 34f;
            light.intensity = 3f;
            light.color = new Color(1f, .95f, .82f);
            light.shadows = LightShadows.None;
            _comedyLights.Add(fixture);
            PlaceDanceSpotlight();
            RefreshTownNpcCells();
        }

        private void PlaceDanceSpotlight()
        {
            if (!_theaterPerformer) return;
            foreach (var fixture in _comedyLights)
            {
                if (!fixture || fixture.name != "Dance spotlight") continue;
                var target = _theaterPerformer.transform.position;
                fixture.transform.position = target + new Vector3(0f, 5f, 2f);
                fixture.transform.LookAt(target + Vector3.up * .6f);
            }
        }

        /// <summary>The dancers copy Vivian's moves a beat later (same path around their own spot).</summary>
        private void AnimateTheaterDancers(float elapsed)
        {
            PlaceDanceSpotlight();
            if (_theaterDancers.Count == 0) return;
            float t = Mathf.Max(0f, elapsed - 0.18f);
            var step = new Vector3(Mathf.Sin(t * 2.8f) * 0.55f, Mathf.Abs(Mathf.Sin(t * 4.3f)) * 0.27f, Mathf.Sin(t * 1.4f) * 0.35f);
            var direction = new Vector3(Mathf.Cos(t * 2.8f), 0f, Mathf.Cos(t * 1.4f));
            foreach (var (npc, offset) in _theaterDancers)
            {
                if (!npc) continue;
                npc.transform.position = _theaterStage + offset + step;
                npc.GetComponent<ActorLocomotionView>()?.Present(direction, t * 5.5f, true);
            }
        }

        private void ClearTheaterDancers()
        {
            foreach (var (npc, _) in _theaterDancers)
                if (npc) { _townPeople.Remove(npc); RemoveGenerated(npc.gameObject); }
            _theaterDancers.Clear();
        }

        /// <summary>Darkens the house around a lit circle on the stage (same look as the comedy spotlight).</summary>
        private void DrawStageSpotlight(Vector3 focus, float width, float height, float radiusFactor)
        {
            if (Event.current.type != EventType.Repaint) return;
            Vector2 center = TheaterGuiPoint(focus, width, height);
            float radius = Mathf.Min(width, height) * radiusFactor * 0.5f;
            var hole = new Rect(center.x - radius * 1.25f, center.y - radius, radius * 2.5f, radius * 2f);
            DrawSpotlightMask(hole, width, height);
        }

        /// <summary>
        /// One full-screen draw of the spotlight texture, mapped so its lit circle lands on <paramref name="hole"/>;
        /// the clamped dark edge covers the rest. The old version framed the circle with four dark rectangles,
        /// and their seams (fractional GUI coordinates after scaling) showed as a vertical tear beside it.
        /// </summary>
        private void DrawSpotlightMask(Rect hole, float width, float height)
        {
            if (hole.width <= 0f || hole.height <= 0f) return;
            var texCoords = new Rect(-hole.x / hole.width, 1f - (height - hole.y) / hole.height,
                width / hole.width, height / hole.height);
            GUI.DrawTextureWithTexCoords(new Rect(0f, 0f, width, height), SpotlightTexture(), texCoords, true);
        }
    }
}
