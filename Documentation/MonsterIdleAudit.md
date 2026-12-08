# Auditoria das animacoes de repouso dos monstros — 2026-12-07

Foram conferidas as51folhasHD (46especies, variantes do Troll, Nyuel montado e Beldo), incluindo os seletores MonsterTurnSpriteView e KewneSpriteView. Parado, sem ataque/magia/hit/sono, o seletor retorna a idle; terminar caminhada ou acao nao deve manter a pose anterior.

## Correcoes

- Grineut, Griffon, Zu, Garuda e Golem: o default frameTable nativo aponta ao grupo5, antes tratado apenas como caminhada, enquanto idle usava grupo0. HD agora referencia o ciclo existente; Classic usa as cinco colunas nativas ja presentes, sem carregar novos atlas. O Griffon usa as poses de ciscar. Manifest community e geradores preservam o mapeamento.
- Death e Block: restaurados ciclos HD existentes (3quadros por direcao), anteriormente reduzidos a uma pose pelo passe de idle estatico. Nenhum pixel novo.
- Nyuel (com/sem joquei), Unicorn, Metal, Mandara, Killer e Tyrant: a arteHD atual tem uma unica pose neutra, apesar dos cels nativos adicionais. Foi aplicada respiracao vertical discreta de ate1,4%, periodo1,6s, em torno do pivot, apenas idle. Isso e uma adaptacao de apresentacao, nao novos sprites nem uma reproducao quadro a quadro do original. Acao/sono/movimento/disable/troca de estilo restauram escala. Actor/collider/posicao/MP/AI intocados.
- Os bancos que permanecem com uma pose (por exemplo Snowman/Frog/Troll) nao recebem caminhadas inventadas no lugar de repouso. Flame/Cyclone mantem seus efeitos existentes; Volcano mantem o bob existente.

## Evidencia original

Fonte NTSC-U DUNGEON.BIN SHA256 `3b94aaa7b4f54f2fa9486b2b5ce419a8a399e6957b3452b113723460c71ce537`. As cinco tabelas abaixo possuem bytes `7,6,5,6,7,8,9,8`, conferidos nas sete copias relocadas (passo0x6000). O slot frontal e indice2 -> animacao5. Os cels e pesos sao os registros extraidos em `../extracted_assets/rom_monster_sprites/NN_Name.json`. Nao foram inferidos a partir do nome do grupo community.

| Especie | Arquivo DUNGEON | VRAM slot0 |
|---|---|---|
| Grineut7 |0xA94948|0x80174148|
| Griffon8 |0xABF43C|0x80174C3C|
| Zu38 |0xFAB2D4|0x80174AD4|
| Garuda41 |0x1029080|0x80174880|
| Golem44 |0x10A8710|0x80175F10|

Griffon: `src/dungeon/monster/griffon/update_actor_behavior_and_effect.c` instala `griffon_direction_frames` no repouso; usa a pose estatica alternativa entre repeticoes conforme o contador. O remake repete o ciclo de ciscar; o contador aleatorio original nao foi portado. Classic continua com a amostragem de5cels do atlas legado; HD retem os pesos da sequencia existente.

## Cobertura das folhas HD

| Folha | Quadros distintos por direcao | Apresentacao |
|---|---|---|
|Arachne|3,3,3,3,3,3,3,3|Ciclo de sprites|
|Ashra|5,5,5,5,5,5,5,5|Ciclo de sprites|
|Baloon|4,4,4,4,4,4,4,4|Ciclo de sprites|
|Barong|4,4,4,4,4,4,4,4|Ciclo de sprites|
|Battnel|6,6,6,6,6,6,6,6|Ciclo de sprites|
|Beldo|2,2,2,2,2,2,2,2|Ciclo de sprites|
|Block|3,3,3,3,3,3,3,3|Ciclo de sprites|
|Blume|4,4,4,4,4,4,4,4|Ciclo de sprites|
|Clown|5,5,5,5,5,5,5,5|Ciclo de sprites|
|Cyclone|1,1,1,1,1,1,1,1|Quadro unico / efeito proprio quando aplicavel|
|Death|3,3,3,3,3,3,3,3|Ciclo de sprites|
|Dragon|3,3,3,3,3,3,3,3|Ciclo de sprites|
|Dreamin|3,3,3,3,3,3,3,3|Ciclo de sprites|
|Flame|1,1,1,1,1,1,1,1|Quadro unico / efeito proprio quando aplicavel|
|Frog|1,1,1,1,1,1,1,1|Quadro unico / efeito proprio quando aplicavel|
|Garuda|5,5,5,5,5,5,5,5|Ciclo de sprites|
|Glacier|1,1,1,1,1,1,1,1|Quadro unico / efeito proprio quando aplicavel|
|Golem|4,4,4,4,4,4,4,4|Ciclo de sprites|
|Griffon|5,5,5,5,5,5,5,5|Ciclo de sprites|
|Grineut|5,5,5,5,5,5,5,5|Ciclo de sprites|
|Hikewne|4,4,4,4,4,4,4,4|Ciclo de sprites|
|Ifrit|2,2,2,2,2,2,2,2|Ciclo de sprites|
|Kewne|8,8,8,8,8,8,8,8|Ciclo de sprites|
|Kid|3,3,3,3,3,3,3,3|Ciclo de sprites|
|Killer|1,1,1,1,1,1,1,1|Respiracao discreta (adaptacao HD)|
|Kraken|5,5,5,5,5,5,5,5|Ciclo de sprites|
|Mandara|1,1,1,1,1,1,1,1|Respiracao discreta (adaptacao HD)|
|Manoeva|3,3,3,3,3,3,3,3|Ciclo de sprites|
|Maximum|4,4,4,4,4,4,4,4|Ciclo de sprites|
|Metal|1,1,1,1,1,1,1,1|Respiracao discreta (adaptacao HD)|
|Naplass|4,4,4,4,4,4,4,4|Ciclo de sprites|
|Noise|3,3,3,3,3,3,3,3|Ciclo de sprites|
|Nyuel|1,1,1,1,1,1,1,1|Respiracao discreta (adaptacao HD)|
|NyuelMounted|1,1,1,1,1,1,1,1|Respiracao discreta (adaptacao HD)|
|Picket|3,3,3,3,3,3,3,3|Ciclo de sprites|
|Pulunpa|3,3,3,3,3,3,3,3|Ciclo de sprites|
|Saber|4,4,4,4,4,4,4,4|Ciclo de sprites|
|Snowman|1,1,1,1,1,1,1,1|Quadro unico / efeito proprio quando aplicavel|
|Stealth|4,4,4,4,4,4,4,4|Ciclo de sprites|
|TrollBow|1,1,1,1,1,1,1,1|Quadro unico / efeito proprio quando aplicavel|
|TrollHammer|1,1,1,1,1,1,1,1|Quadro unico / efeito proprio quando aplicavel|
|TrollSword|1,1,1,1,1,1,1,1|Quadro unico / efeito proprio quando aplicavel|
|TrollUnarmed|1,1,1,1,1,1,1,1|Quadro unico / efeito proprio quando aplicavel|
|Tyrant|1,1,1,1,1,1,1,1|Respiracao discreta (adaptacao HD)|
|UBoat|4,4,2,3,4,3,2,4|Ciclo de sprites|
|Unicorn|1,1,1,1,1,1,1,1|Respiracao discreta (adaptacao HD)|
|Univern|5,5,5,5,5,5,5,5|Ciclo de sprites|
|Viper|3,3,3,3,3,3,3,3|Ciclo de sprites|
|Volcano|1,1,1,1,1,1,1,1|Quadro unico / efeito proprio quando aplicavel|
|Weadog|4,3,4,4,4,4,4,3|Ciclo de sprites|
|Zu|5,5,5,5,5,5,5,5|Ciclo de sprites|

## Validacao

- Editor parado, compilacao0erros0avisos.
- 55.027checks /51layouts: oito direcoes, cobertura de todos os cels da idle, seletores reais Monster/Kewne, stop/action-complete e respiracao limitada/cleanup. Usa sprites de teste para nao baixar/manter todas as texturasHD na memoria; nao e uma revisao artistica GPU de todos os monstros.
- 50checks com5atlasesClassic reais, LateUpdate em todos os5frames (tempoEditor permitiu), ataque/caminhada/sono/retorno.
- GriffonHD:5capturas GPU com o atlas real e todos os cels do ciclo; `Validation/MonsterIdle/griffon-scratch.png` inspecionado.
- Regressao Pulunpa sono48checks PASS. Demais campos JSON e acoes preservados; ferramentasPython ASTvalidas; nenhuma textura/blob alterada.
- Sem Play/build/saves. Graphify query/atualizacao indisponivel por erro uvtrampoline. Evidencia e backups locais: `Validation/MonsterIdle/`.

Para fidelidade quadro a quadro futura, Nyuel/Unicorn/Metal/Mandara/Killer/Tyrant precisam de desenhosHD extras de idle; o movimento atual e a adaptacao descrita acima.
