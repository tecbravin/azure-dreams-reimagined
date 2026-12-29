# Conteúdo ligado a flags de quests que falta no remake (2026-12-15)

Método: todo o texto inglês do `TOWN/TOWN.BIN` comparado por trigramas com os textos do projeto
(`Validation/QuestFlagAudit/town_text.txt` e `missing_text.txt`, 462 trechos). Flags em
`../azure-dreams-decomp-master/docs/evidence/script_symbols.tsv`. Nada foi implementado nesta auditoria.

## Conferido também no código (falta mesmo)
1. **Moinhos / pote de óleo** (flags 5214, 5215, 5216; 0x2DB806–0x2DC705): `IsaacStory` usa falas resumidas do remake.
   Faltam a história original do pote, a recusa, as falas do Shin antes da barraca, o presente (Pita grande) e
   os agradecimentos pela colheita. Quem fala cada agradecimento ainda precisa ser decodificado.
2. **Piscina, pedido do Wotta** (flags 1531, 1533, 150, 4604; 0x537B79–0x539199): `PoolService` resume o pedido,
   a recusa, a insistência, a entrega e a reabertura.
3. **Vender o Medalhão da Água** (flag 4600, set_lshop_special_flag_g00699.c; 0x533019): Wotta recompra por 5000 G
   e cobra 1000 G de entrada. A flag 4600 não é usada no remake.
4. **Entrada da piscina** (0x53333E: preço, 10 G, entrar sem dinheiro) e **levar uma garota** (0x53792B, 0x537A19).
5. **Manhã após a visão do Beldo** (flag 5001): só a Nico tem. Faltam Fur 0x419D05, Selfi 0x41A20D, Mia 0x41A450.
6. **Manhã antes do Beldo (39º andar)**: Nico e Fur têm. Faltam Mia 0x41AD0C e Selfi 0x41AE97.

## Segunda parte, conferida no código depois
Falta:
7. **Reencontro final** (0x412097–0x412C89): `BeldoHomecoming.cs` usa diálogo adaptado. As falas originais de cada garota
   (só as que ele conquistou), dos caçadores e do Dai/Kicca não estão lá. O fecho do jogo 0x41586F–0x415AB0 também não.
8. **Nadia depois da cura** (0x6627A0, 0x663EE7): `NadiaStory` repete sempre a mesma fala.
9. **Nico em casa, rota completa** (0x669792–0x669991): `NicoHouseSmallTalk` só tem a pergunta garotas ou aventuras.
10. **Barten** (0x6A1006–0x6A16B6): só serve bebidas. Faltam a maioridade, o bar fechado pela capa (hoje só a Okami
    aparece nessa fase) e o agradecimento.
11. **Biblioteca** (0x43C806–0x43D0B1): os dois leitores usam falas criadas para o remake.
12. **Templo reconstruído** (0x5CBF54–0x5CC502): não há visitantes.
13. **Dai e Kicca em casa** (0x66C01C–0x66CC4D): cena inexistente.

Já está no remake (eram falsos positivos da comparação): Cherrl em casa com a rota completa, mascotes e sonho da cor do céu;
agradecimento do Jorda pelo templo; ideias do cassino e do boliche; agradecimento da Okami na reabertura.

## Situação em 2026-12-26

Todos os pontos desta auditoria foram implementados em `TowerGameController.RetailVisitors.cs`, `TowerGameController.WottaPool.cs` e `TowerGameController.BeldoHomecoming.cs`, incluindo a entrada comum de 10 G da piscina (`TOWN.BIN 0x53333E–0x53358E`, cobrada quando a piscina está aberta sem o passe vitalício `PoolQuestCompleteFlag` e sem o medalhão vendido). Correção: a cena de família é da tia (45), do tio (46) e do avô (47), não de Dai e Kicca.
