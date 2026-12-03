# Auditoria de cobertura HD dos monstros — 2026-11-30

Auditoria estática dos arquivos e código de seleção, sem alterar arte/runtime e sem Play Mode.

## Cobertura

- Todos os45monstros regulares (IDs1–45) possuem arteHD e rota de carregamento. Kewne(ID2) usa KewneSpriteView.Reimagined; os demais estão em HdSpeciesName.
- Frog(ID46) e Beldo(ID56) também estão instalados e mapeados.
-51pares PNG/JSON em Resources/Reimagined/Monsters/HD: inclui4equipamentosTroll e Nyuel montado/semmontaria. Todos possuem7ações; dimensões/células e índices/ticks referenciados passaram na inspeção. Isto não substitui teste visual na partida.
- Takopoo está instalado separadamente em Reimagined/Town/Minigames/TakopooOriginal e ArcadeOriginalSpriteView usa AssetMode.Load.

## Pendências identificadas na auditoria inicial (concluídas abaixo)

| Categoria | Item | Evidência / próximo passo |
|---|---|---|
| Criar HD | Soilclaw, criatura do arcade (fora do elenco regular da torre) | Só Town/Minigames/SoilclawOriginal; nenhum overlay Reimagined nem ArtExperiments/Soilclaw. Criar e integrar folha. |
| Integrar correção | Kewne normalizado v2 | ArtExperiments/KewneSpriteHD/FullSheet-v2-aligned/README.md declara que o runtime foi preservado. Empacotar e instalar versão menor/alinhada. Kewne já temHDantigo em uso. |
| Integrar correção | Troll espada/besta | Corrections-v2/README.md e Corrections-v3/README.md declaram que atlas do jogo não foi reempacotado. Levar correções de mãos/empunhadura e besta ao runtime; HDantigo já está instalado. |
| Validar no Editor | Kid, Dragon, Barong, Frog, Takopoo | HANDOFFneeds test e ausência de runtime-result.json nas respectivas pastas. Arte e integração existem; executar validadores isolados foraPlay. |

## Nota de documentação

O item aberto antigo de paletas no HANDOFF e introdução de MonsterHDColorVariants.md estão desatualizados: HdSpeciesName já inclui o elenco completo e SetHdPaletteProperties carrega máscara/LUT por nome genericamente.48atlases possuem4LUTs cada; Kewne/Hikewne/Beldo têm cores fixas documentadas. Não confundir esse texto antigo com ausência atual de integração.

Evidência estruturada: Validation/MonsterHDCoverage/audit.json. Rotas: MonsterTurnSpriteView.Reimagined.cs, KewneSpriteView.Reimagined.cs, ArcadeOriginalSpriteView.cs. Nenhum novo teste de animação/compilação foi necessário nesta inspeção sem alteração de código.

## Fechamento2026-11-30

Todas as lacunas desta auditoria foram concluídas:SoilclawHD criado/integrado;Kewnev2-aligned eTrollv2/v3 instalados;Kid/Dragon/Barong/Frog/Takopoo passaram nos testesEditor eoffline. Kewne100/Troll200pixels conferidos contra fontes. Compilação/Consoleatual0errors0warnings;semPlay/PlayerPrefs. As tabelas anteriores são histórico da identificação, não pendências atuais.
