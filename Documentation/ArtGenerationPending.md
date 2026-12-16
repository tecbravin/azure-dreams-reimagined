# Pendências de arte no HANDOFF — revisão 2026-12-15

Revisão do HANDOFF inteiro, cruzada com CLAUDE.md, MonsterAiCorrections.md e os consumidores atuais. Atualização de implementação: os quatro efeitos abaixo receberam apresentação em 15/12; detalhes, fontes, limites e testes em `SpecialEffectsPresentation.md`. Graphify foi consultado, mas o CLI falhou no uv trampoline.

## Efeitos implementados e limites de fidelidade

| Item | Evidência e o que falta | Próximo passo |
|---|---|---|
| Killer — sequência especial de ataque | Tabelas e tempos4/42/2,108peças dinâmicas e30cels recuperados e integrados ao Classic;811checks adicionais. | HD mantém poses existentes; novas30referências autênticas disponíveis para refazer a sequênciaHD. |
| Garuda — abdução/warp | Apresentação pareada com aproximação/subida/pouso/separação, som na decolagem e commit dos dois atores sobreviventes. 23 checks isolados PASS. | Conferir o ritmo no player; altura/curva de voo adaptadas à escala do remake. |
| Golem — projétil do soco | Animação0x3F recuperada:16 cels originais303–318, zero diferenças de pixels; ida/volta e sete rastros. Pacote base,40 checks e previewGPU PASS. | Conferir no player; offsets dos rastros determinísticos e trajetória adaptada. |
| Holy Scroll — círculo de11luzes | Centro+11luzes na disposição angular nativa, textura radial compartilhada e expiração20turnos;14 checks e previewGPU PASS. | Recortes eCLUTs recuperados, mas geometria/contexto de desenho ainda não certificado; protótipo arquivado fora do build. Brilho/cor/pulso atuais são aproximações documentadas. |

## Itens condicionais, não uma lista confirmada de imagens a gerar

- **Pulunpa A7/A8:** falta identificar a variante/gatilho do roteiro. A nota consolidada mistura isto com falta de arte; ainda não há especificação suficiente para gerar poses fiéis. O ataque HD reutilizar poses de idle consta na auditoria como ponto a decidir, não autorização para inventar animação.
- **U-Boat submerso:** UBoatPuddleView já constrói poça/periscópio com primitivas e movimento. Não é personagem semHD; substituir por arte autorada seria melhoria opcional e precisa comparação visual.
- **Plantas pretas da clínica1:** defeito visual antigo não reproduzido, possivelmente alpha/material/UV. Confirmar primeiro; não cadastrar como geração nova.
- **Koh dormindo/perna extra:** antiga nota consolidada foi superada por KohSleepFix (quatro celsHD refeitos em10/12). Resta validação visual em partida, não geração pendente confirmada.
- **Vapor do banho:** nota antiga diz ausente, mas outra entrada registra SteamPlume/Steam.shader implementados. Não listar como arte faltante.

## Personagens já concluídos

Slot81 azul:15quadrosHD instalados15/12, testes no Editor1535checks. Beldo braço/espada:233quadrosBossHD instalados12/12. Guy, pai da Nico, Nico e poses novas das garotas já têm notas de instalação. Mie/Kei/Ett/hunter4/kyaku/baba/obasan também jáHD. Não encontrei outra pendência confirmada de uma folhaHD inteira de personagem no HANDOFF; as pendências acima são efeitos, sequências especiais ou diagnóstico/validação.

Esta revisão não certifica todos os assets do jogo nem substitui a observação no player. Antes de gerar qualquer um dos efeitos, localizar as referências originais e aproveitar arte já extraída quando existir.
