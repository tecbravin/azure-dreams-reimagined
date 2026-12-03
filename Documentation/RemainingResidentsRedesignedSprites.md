# NPCs restantes HD — Redesigned

71 bancos Retail (1419 poses) e nove bancos de arcade/cassino (183 poses) receberam overlays HD. Inclui hunter1–5, crianças, atendentes, moradores e variantes da piscina.

## Arte e integração

48 fontes novas de imagegen mais a fonte especial SlotAttendant; aliases reutilizam arte somente quando os pixels dos bancos nativos são idênticos. Configuração e proveniência: `ArtExperiments/RemainingResidentsHD/config.json`, referências/gerações/frames em `ArtExperiments/Resident_<bank>HD/FullSheet-v1`. As poses HD são interpretações desenhadas a partir das folhas extraídas; não são extrações HD do original.

A integração amplia a allowlist e o resolvedor de caminhos de `RetailTownResidentSpriteView.Reimagined.cs`. Overlays em `Resources/Reimagined/Town/Residents/`. Frame IDs, clips, direções, pesos e source metadata nativos preservados. Células432px e densidade6x mantêm escala e contato com o chão. O Classic permanece nos assets originais, verificados por SHA256.

Kim.json e Vivian.json da raiz Residents são bancos legados sem referências literais atuais nos scripts; os personagens ativos já usam KimBig/KimLittle e Retail/vivian HD. Todos os bancos Retail agora têm overlay.

## Validação

Objetos isolados e PreviewRenderUtility no Editor; sem Play Mode, PlayerPrefs ou saves.
- 20730 seleções ponderadas, 320 trocas de estilo e 640 renders GPU; erro de bounds máximo2px.
- 71 chamadas ApplyBank idempotentes e nove rotas reais do helper Arcade/Casino.
- Import RGBA32, mipmaps, Trilinear, não legível, overrides Standalone/WebGL.
- Alpha, limites, atlas/frame, hashes e clips verificados offline.
- Compilação e Console atuais: zero erros e zero warnings.

Evidências: `Validation/RemainingResidentsHD/summary.json`, relatórios por banco e `Minigames/minigames-result.json`. Ferramentas: `Tools/install_remaining_npcs_hd.py`, `install_npc_minigame_hd.py`, `install_slot_attendant_hd.py`, `check_remaining_npcs_hd.py`. Revisão visual dentro da partida não executada.

## Bancos incluídos

| Banco | Poses | Fonte HD |
|---|---:|---|
| aniki | 21 | tonka |
| ayasii | 21 | tonka |
| baba | 21 | baba |
| bet | 21 | bet |
| brten | 21 | brten |
| dai | 21 | dai |
| der | 21 | der |
| ethrk | 21 | tonka |
| ett | 21 | ett |
| hal | 21 | hal |
| hunter1 | 21 | hunter1 |
| hunter2 | 21 | bet |
| hunter3 | 21 | hunter1 |
| hunter4 | 21 | bet |
| hunter5 | 21 | hunter1 |
| hush | 21 | hush |
| kei | 33 | kei |
| kicca | 21 | kicca |
| kiku | 21 | kiku |
| kyaku | 21 | dai |
| mie | 33 | mie |
| min | 21 | min |
| miru | 21 | miru |
| nako | 21 | nako |
| narder | 21 | narder |
| neko | 9 | neko |
| nerdia | 21 | nerdia |
| nikotiti | 21 | nikotiti |
| nouhuko | 21 | miru |
| obasan2 | 21 | obasan2 |
| odori1 | 33 | odori1 |
| odori2 | 33 | odori1 |
| odori3 | 33 | odori1 |
| odori4 | 33 | odori1 |
| okami | 21 | okami |
| otouto | 21 | pen |
| oyaji | 21 | tonka |
| ozisan | 21 | tonka |
| pool_aniki | 15 | pool_aniki |
| pool_baba | 15 | pool_baba |
| pool_bary | 15 | pool_bary |
| pool_cheril | 21 | pool_cheril |
| pool_far | 15 | pool_far |
| pool_gigi | 15 | pool_gigi |
| pool_gosh | 15 | pool_gosh |
| pool_hunter1 | 15 | pool_hunter1 |
| pool_kiku | 15 | pool_kiku |
| pool_kimani | 15 | pool_kimani |
| pool_kimotouto | 15 | pool_kimani |
| pool_mia | 15 | pool_mia |
| pool_miru | 15 | pool_miru |
| pool_niko | 15 | pool_niko |
| pool_obasan | 15 | pool_obasan |
| pool_otouto | 15 | pool_otouto |
| pool_oyaji | 15 | pool_aniki |
| pool_paty | 15 | pool_paty |
| pool_selfy | 15 | pool_selfy |
| pool_slot83 | 15 | pool_slot83 |
| pool_slot84 | 15 | pool_slot83 |
| pool_vivian | 15 | pool_vivian |
| ran | 21 | ran |
| romi | 21 | romi |
| roost | 3 | roost |
| selfy | 33 | selfy |
| setumeiin | 21 | pen |
| sinn | 21 | pen |
| slot79 | 21 | slot79 |
| slot80 | 21 | pen |
| slot82 | 21 | miru |
| sun | 21 | sun |
| wata | 21 | pen |
