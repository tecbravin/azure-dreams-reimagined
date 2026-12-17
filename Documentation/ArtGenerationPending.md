# Pendências de arte no HANDOFF — revisão 2026-12-15

Revisão do HANDOFF inteiro, cruzada com CLAUDE.md, MonsterAiCorrections.md e os consumidores atuais. Atualização de implementação: os quatro efeitos abaixo receberam apresentação em 15/12; detalhes, fontes, limites e testes em `SpecialEffectsPresentation.md`. Graphify foi consultado, mas o CLI falhou no uv trampoline.

## Efeitos implementados e limites de fidelidade

| Item | Evidência e o que falta | Próximo passo |
|---|---|---|
| Killer — sequência especial de ataque | Tabelas e tempos4/42/2,108peças dinâmicas e30cels recuperados e integrados ao Classic;811checks adicionais. | HD mantém poses existentes; novas30referências autênticas disponíveis para refazer a sequênciaHD. |
| Garuda — abdução/warp | Apresentação pareada com aproximação/subida/pouso/separação, som na decolagem e commit dos dois atores sobreviventes. 23 checks isolados PASS. | Conferir o ritmo no player; altura/curva de voo adaptadas à escala do remake. |
| Golem — projétil do soco | Animação0x3F recuperada:16 cels originais303–318, zero diferenças de pixels; ida/volta e sete rastros. Pacote base,40 checks e previewGPU PASS. | Conferir no player; offsets dos rastros determinísticos e trajetória adaptada. |
| Holy Scroll — círculo de11luzes | Centro+11luzes na disposição angular nativa, textura radial compartilhada e expiração20turnos;14 checks e previewGPU PASS. | Recortes eCLUTs recuperados, mas geometria/contexto de desenho ainda não certificado; protótipo arquivado fora do build. Brilho/cor/pulso atuais são aproximações documentadas. |

## SpineWall — vinhas da Mandara chefe (arte integrada em 16/12/2026; preview de jogo pendente)

Magia nova do remake (não existe no original): não há referência no disco para extrair. A Mandara chefe (80º andar da segunda torre, paleta `oleem_blue`, azul) ergue vinhas espinhosas em 6 casas em linha reta.

**Entregue em Classic e Redesigned**

1. **Bloco de vinhas espinhosas** (obstáculo que ocupa uma casa): caules grossos trançados com espinhos claros e base no chão, cerca de 1,2 casa. `SpineVine.png`; o broto `SpineVineSprout.png` se transforma no bloco em 0,3 s. Quebra usa `SpineVineBreak.png` por 0,28 s. A instância recebe espelhamento/variação leve determinística a partir da seed.
2. **Vinha que prende a perna**: laço baixo em volta da unidade, até ~0,4 casa. `VineHold.png`; continua usando o crescimento existente.
3. **Efeito da magia**: `SpineVineTrail.png` aparece como rachadura/raiz no chão enquanto cada bloco brota. A ordem/cadência de 0,06 s por casa e a subida de 0,3 s permanecem as da mecânica existente. O sprite inclui poeira/folhas na erupção; o dano e os bloqueios continuam inalterados.

Duas versões: Redesigned (arte HD) e Clássico (pixel art no tamanho dos sprites retail, ~32x48, poucas cores).

**Integração**

- Recursos em `Assets/AzureDreams/Resources/Tower/Retail/Obstacles/` (Classic) e o mesmo caminho em `Resources/Reimagined/` (Redesigned); todos carregados por `AssetMode.Load`.
- `SpineVineView.cs` seleciona sprite por estilo, preserva fallback procedural, atrasos, pivot e crescimento, e executa o burst da quebra. `TowerGameController.Movement.cs` aguarda 0,28 s antes de retirar a vinha destruída.
- `TowerGameController.BossAbilities.cs` mantém o percurso por até seis casas, crescimento em sequência e efeito de prender; não mudou dano, HP, duração, custo ou frequência.
- Rain Fire usa `RainFireMarker.png` para o aviso e `RainFireLavaTile.png` ao impactar; `TowerGameController.IfritBoss.cs` escolhe Classic/Redesigned via `AssetMode`, preservando oito marcas, dano, cooldown e lava.
- Importação: Classic 256 px, filtro Point, sem mipmaps; Redesigned 512 px, Bilinear e mipmaps, transparência ligada. `Documentation/SpineWallRainFireArt.md` registra origem/URNs Adobe.
- Partículas devem respeitar a opção "Partículas" (ver `SpellVfx.cs`).

**Não mudar:** 6 casas, 60 de HP por vinha, 3 turnos presa, dano do LaGrave, custo e frequência.

**Conferir:** `Validation/BossAbilities/Validate.cs` (Editor parado; gera `preview.png` com vinhas e chefes). Unity recompilou sem erros e o Console atual não tem erros/avisos; Graphify falhou no uv trampoline. Preview/jogo dos dois estilos ainda pendente.

## Itens condicionais, não uma lista confirmada de imagens a gerar

- **Pulunpa A7/A8:** falta identificar a variante/gatilho do roteiro. A nota consolidada mistura isto com falta de arte; ainda não há especificação suficiente para gerar poses fiéis. O ataque HD reutilizar poses de idle consta na auditoria como ponto a decidir, não autorização para inventar animação.
- **U-Boat submerso:** UBoatPuddleView já constrói poça/periscópio com primitivas e movimento. Não é personagem semHD; substituir por arte autorada seria melhoria opcional e precisa comparação visual.
- **Plantas pretas da clínica1:** defeito visual antigo não reproduzido, possivelmente alpha/material/UV. Confirmar primeiro; não cadastrar como geração nova.
- **Koh dormindo/perna extra:** antiga nota consolidada foi superada por KohSleepFix (quatro celsHD refeitos em10/12). Resta validação visual em partida, não geração pendente confirmada.
- **Vapor do banho:** nota antiga diz ausente, mas outra entrada registra SteamPlume/Steam.shader implementados. Não listar como arte faltante.

## Personagens já concluídos

Slot81 azul:15quadrosHD instalados15/12, testes no Editor1535checks. Beldo braço/espada:233quadrosBossHD instalados12/12. Guy, pai da Nico, Nico e poses novas das garotas já têm notas de instalação. Mie/Kei/Ett/hunter4/kyaku/baba/obasan também jáHD. Não encontrei outra pendência confirmada de uma folhaHD inteira de personagem no HANDOFF; as pendências acima são efeitos, sequências especiais ou diagnóstico/validação.

Esta revisão não certifica todos os assets do jogo nem substitui a observação no player. Antes de gerar qualquer um dos efeitos, localizar as referências originais e aproveitar arte já extraída quando existir.
