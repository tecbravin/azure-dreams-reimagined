# Mapeamento de entrada

Configurações > Mapeamento de controles oferece dois atalhos para cada ação em cada dispositivo. Teclado/mouse e controle têm páginas, preferências e restauração independentes. No menu, esquerda/direita seleciona o atalho 1 ou 2; as linhas finais alternam dispositivo, limpam o atalho selecionado, restauram os padrões do dispositivo ou voltam.

A captura aguarda a liberação do botão que abriu a edição. Esc cancela; sem entrada, cancela após 10 segundos. Os números do teclado numérico continuam reservados para depuração. Botões usados por outra ação são rejeitados. Confirmar, cancelar e configurações conservam pelo menos um atalho por dispositivo para evitar perder acesso ao menu.

## Padrões

| Ação | Teclado/mouse | Controle |
|---|---|---|
| Movimento | WASD / setas | Direcional / analógico esquerdo |
| Interagir / confirmar | E / Enter | Botão inferior (A / Cross) |
| Cancelar / salto na cidade | Q / Espaço | Botão direito (B / Circle) |
| Correr | Shift esquerdo | LB / L1 |
| Levantar / ordenar / salto no arcade | X | RB / R1 |
| Atacar / arremessar / salto na corrida | F | Botão esquerdo (X / Square) |
| Inventário | I | Botão superior (Y / Triangle) |
| Familiar seguir / esperar | J | Clique do analógico esquerdo |
| Mapa | M | Select / View |
| Virar sem andar | C | LT / L2 |
| Passar turno / chamar AuraBike | T | RT / R2 |
| Girar câmera | K / L | Analógico direito: esquerda / direita |
| Zoom | Roda do mouse: cima / baixo | Analógico direito: cima / baixo |
| Configurações | O / Esc | Start / Menu |

Os espaços secundários não listados começam vazios. As dicas de ações usam os atalhos atuais do dispositivo usado mais recentemente. Campos de nome mantêm entrada textual pelo teclado; o controle pode confirmar o nome existente. Não foi adicionado teclado virtual.

## Implementação e compatibilidade

- `PlayerInputMapping.cs`: catálogo, dois slots, conflitos, importação das preferências antigas `ad_settings_key_*`, persistência `ad_input_v2_*`, limpeza e restauração por dispositivo.
- `TowerGameController.InputBindings.cs`: ações do controle, captura, seleção do dispositivo das dicas e navegação com repetição limitada.
- `TowerGameController.Settings.cs`: formulário e seleção dos atalhos. As ações existentes continuam usadas em movimento, inventário, diálogos e minijogos; Espaço é o segundo atalho de cancelar/pular. Os botões IMGUI continuam sem a confirmação implícita por Espaço, evitando confirmar e cancelar juntos.
- As preferências antigas são lidas sem serem apagadas ao carregar. Restaurar o teclado remove os overrides antigos correspondentes; restaurar o controle preserva o teclado.

## Validação (2026-12-05)

Editor parado, sem conduzir partida ou escrever saves. `Validation/DualInput/CatalogValidation.cs` usa armazenamento em memória e dispositivos virtuais para verificar atalhos simultâneos, remapeamento, conflitos, migração, reload, limpeza e restauração independente. `ControllerValidation.cs` verifica a integração com controlador inativo: movimento/menu, título, dicas, slot 2, captura e escolhas do Jorda. As fixtures restauram o processamento de entrada do Editor e removem os dispositivos que criaram.

Regressões de Jorda e de Space/Enter/clique passaram. Compilação passou e Console sem novos erros. Controle físico e comportamento específico dos navegadores/WebGL ainda não foram exercitados.
