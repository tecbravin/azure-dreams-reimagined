# Koh redesigned — reprodução completa em oito direções

## Atual: 2026-12-02 — cabelo e alinhamento estáveis

Os80quadros de caminhada/corrida foram corrigidos pelo imagegen usando o mesmo idle porvista como identidade da cabeça. Mantidos128slots de movimento (80poses+48espelhos),oitofases distintas por ciclo e8idles originais. Registro uniforme pela âncora do cabelo e um apoio comum por ciclo reduzem a trepidação; não se recalcula altura a partir de cada pé. A amplitude medida da âncora X/Y cai de5,5/17,81px para1,5/1,02px no atlas192. JSON/PPU/pivôs/taxas8/10/Classic/ações/metas preservados. Fonte e prompts: ArtExperiments/KohHDBase/Stability-v1; ferramenta Tools/stabilize_koh_gait_hd.py. Ver offline-result.json e Validation/KohHD/Stability para evidência atual. A silhueta nativa conferida na versão anterior não substitui a revisão de continuidade desta correção.

## Histórico: 2026-12-01 — folha guiada pelo original

Substituída a folha anterior pelo estilo do teste reduzido aprovado: 85 poses-base (5 vistas × parado + 8 passos + 8 fases de corrida), das quais 15 aprovadas e 70 novas geradas individualmente com imagegen. Referências nativas smooth/parts/outline por pose, idle HD por vista e contornos conferidos. Fonte de trabalho 8704×2560/células512 em ArtExperiments/KohHDBase/FullSheet-v1; runtime3264×1536/17×8/células192 contém85poses+51espelhos. Oito fases diferentes por ciclo, sem repetir quatro desenhos em oito slots.

JSON atual: PPU144, pivô96/33, rows8, rowByOctant=[4,5,6,7,0,1,2,3], walkRate8/runRate10. Escala48PPU nativa preservada; correções de pivô da corrida e clearance das solas foram incorporadas no PNG antes do espelho. Loader e código de gameplay não alterados. Classic e ações especiais preservados. Backup completo do PNG/JSON/metas anterior em FullSheet-v1/Before e ~/edits/orig/KohHDGuided-20261201.

Validação:85/85IoU>=.80(média.858);544seleções em4trocas de estilo;136comparações de boundsalpha no GPU contra Classic, tolerância.03unidades; equipamento8direções/levelup8/cache/fallback ataque-lift passaram. ImportadorDefaultRGBA32/BilinearClamp/sem mips/nonreadable/max4096;48vistas GPU capturadas em Validation/KohHD/GuidedFull/native-hd-contact.png. Compilação up_to_date, Console groundTruth0erros0avisos; histórico de erros anteriores mantido. Sem Play, saves ou buildWebGL. Prévias completas em FullSheet-v1/walk-eight-directions.gif e run-eight-directions.gif. Medida de silhueta não garante continuidade perfeita de todos os detalhes gerados.

As seções abaixo descrevem versões anteriores, substituídas por essa folha.

O redesigned usa agora a v12 aprovada completa: Resources/Reimagined/Tower/KohLocomotion.png3264x1536,17x8células192px,136poses. Por direção:0parado,1–8caminhada,9–16corrida. Linhas: sul/sudoeste/oeste/noroeste/norte/nordeste/leste/sudeste. JSON define rows8,rowByOctant=[4,5,6,7,0,1,2,3],PPU160,pivotY16/pivotX96,walkRate8/runRate10.

Causa da reprodução parcial reportada dentro do jogo: ainda estava ativo o atlas anterior5linhas, com tabelas de quatro poses repetidas duas vezes. O novo atlas8direções estava apenas nos experimentos. Corrigidos carregamento e seleção:136sprites, oito fases consecutivas por ação e direção, sem remapeamento reduzido. O corpoHD não espelha direções desenhadas explicitamente. O Classic mantém seu atlas original5linhas e espelhamento/timing10/15.

Ataque/lift/swim/sono e demais ações sem folha nova continuam nos sprites existentes. O índice do pose/pivô do equipamento permanece no espaço retail5linhas, e mãos/armas seguem espelhamento próprio por octante, independente do corpoHD. Level-up usa a linhaHD correta. Troca de estilo em sessão suportada, cache criado uma vez e liberado na destruição.

Importador configurado via Editor: textura Default, entradaAlpha/alphaIsTransparency, Bilinear/Clamp, sem mipmaps/ReadWrite/NPOTscale, máximo4096,RGBA32 em WebGL/Standalone.

Validação sem Play/PlayerPrefs: Validate8Directions.cs passou544combinações de pose/direção em Classic->Reimagined->Classic->Reimagined, conferindo coluna exata (oito fases sem pular/repetir), linha correta,PPU,espelhamento,136sprites carregados, ataque/lift/cache; equipamento e level-up validados nos oito octantes. Compilação sem erros; Console sem novos erros, avisoUAC0005 de PipelineDisconnectedResponseTests fora do escopo. Não houve validação numa partida, e a anatomia/fluidez dos desenhos gerados ainda depende de revisão visual.

Backups da versão anterior em Validation/KohHD/Before8Directions. Script importador Validation/KohHD/Import.cs atualizado para1536de altura. Original SHA25664984C76D17CEC628D9621AF6195C135D31142C2726714BF19DE347545743692 preservado.


## 2026-11-30 — Koh no estilo de Patty e Guy
136 poses de locomocao refeitas com imagegen e integradas somente ao Redesigned. Referencias: Patty poses-contact, Guy preview e Koh v12 aprovado. Nova arte em ArtExperiments/KohWalkHD/FullSheet-PattyGuy-v1, com fontes, prompts, atlas, GIFs, validacao e backup da antiga HD. Tres botas cortadas na geracao foram resolvidas com nova linha sudeste desenhada por imagegen, recortada/alinhada tecnicamente. Mantidos layout192px/17x8, PPU160, taxas8/10, JSON e recursos Classic. Ataques e acoes especiais existentes preservados. Editor importou3264x1536; Validate8Directions passou544 selecoes/136sprites,8direcoes, ciclos completos,4trocas estilo, equipamento/level-up e cache. Sem Play/PlayerPrefs; nao testado numa partida.


## 2026-11-30 — Correcao da alternancia dos pes Koh HD
O teste anterior544selecoes verificava indices, nao anatomia. A folhaPattyGuy-v1 frontal tinha sempre a mesma bota a frente. Imagegen refez64poses-chave de caminhada/corrida, estudos frontal/traseiro e diagonais separados; quatro poses por ciclo mantidas dois ticks cada nos128slots de locomocao. Oitoidle permanecem intactos. Nao afirmar128posesunicas ou oito desenhos novos por ciclo. Layout17x8/192px/160PPU e taxas8/10 preservados, Classic e acoes especiais inalterados.
Tools/install_koh_alternating_gait.py alinha cabeca/base, preserva escala por linha e valida limites. Checagem de profundidade das botas frontal/traseira passou4ciclos: valores positivos e negativos, incluindo caminhadafrontal +28/+22/-28/-22px. Editor import3264x1536 e Validate8Directions544selecoes/136sprites/4trocas/8equipamentos e levelup/cache passaram. Sem Play/PlayerPrefs; nao validado em partida. Quatro poses principais limitam a suavidade frente a uma animacao autorada com oito desenhos. GIFs e folhas numeradas em ArtExperiments/KohWalkHD/AlternatingGait-v2; backupHD anterior preservado.

## Folhas adicionais de ações (geração separada)

As seis folhas de ataque, sentado/refeição, levantar/carregar/empurrar, queda/sono, reação a dano e aquecer ovos estão em `ArtExperiments/KohActionsHD/Guided-v1`. Foram guiadas pelas poses nativas e pelo mesmo Koh HD aprovado: 150 desenhos únicos cobrem 257 posições de origem. O pacote inclui masters 8×, versões compactas 3×, onze GIFs e prompts do imagegen integrado. Veja o README e `final-validation.json` nesse diretório.

Esta entrega gera arte separada. Não instala essas ações nem altera a locomação integrada acima; integração futura requer adaptar os loaders às células HD e validar equipamento/pivôs no Editor.
