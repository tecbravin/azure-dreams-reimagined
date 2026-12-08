# Mobile controls

The game detects phones/tablets at startup and creates touch controls only on those devices. Native players use Unity platform/device information. WebGL uses `MobileDevice.jslib`: mobile client hints, Android/iOS user agents, and the iPadOS desktop-user-agent touch check. Touchscreen Windows laptops keep the desktop interface.

`MobileControlsOverlay` initializes an editable safe-area-aware uGUI Canvas prefab using the official Input System `OnScreenStick` and `OnScreenButton` components (already installed in this project). `MobileGameInputDevice` is a dedicated virtual device, so physical gamepad remappings cannot trigger a second action through a touch button. `TowerGameController.MobileInput` adds its bindings to the existing actions; gameplay and tutorials share those actions and touch labels.

Controls include movement, confirm, cancel/jump, attack, inventory, lift, run, turn in place, wait/bike, familiar follow/stay, map, settings, camera rotation and zoom. Holding run while moving and other simultaneous touches are supported. During dialogues/menus only navigation and confirm/cancel stay visible, raised above the dialogue window. Pointer events on touch controls are excluded from the underlying IMGUI interface. Losing focus/pausing releases the on-screen shared state and virtual device; teardown removes the device.

For isolated Editor previews enable the controller's `Preview Mobile Controls` field. Do not use the owner's running game for validation. The UI automatically follows screen dimensions and safe area changes.

Validation (2026-12-07): compilation passed; isolated Input System fixture passed eight checks covering official control setup, independent device, concurrent button holds, release, movement, menu mode, focus reset and teardown. JavaScript detector passed seven desktop/phone/tablet profiles. Landscape and portrait GPU previews inspected; camera/zoom spacing corrected after the initial preview. Evidence: local ignored `Validation/MobileControls/` (Validate.cs, Render.cs, DeviceTest.cjs and results/captures). No physical-device/browser gameplay test or new build was performed.

The initial Edit Mode fixture used SendMessage, which generated a ShouldRunBehaviour assertion; the fixture now calls the focus callback through reflection. Final run passed without new assertions; historical Console entries were retained.


## Device Simulator correction (2026-12-07)

Detection uses `UnityEngine.Device.Application.isMobilePlatform` and `UnityEngine.Device.SystemInfo.deviceType`, and the overlay uses `UnityEngine.Device.Screen` for dimensions/safe area. These wrappers honor Device Simulator, unlike the original native-only calls. In the Editor, RefreshMobileInput also handles Simulator activation after controller initialization; returning to Game view removes the overlay unless preview is forced. Touch bindings are idempotent across recreation.

Source: https://docs.unity.com/en-us/engine/6000.6/script-reference/unityengine/device/application/ismobileplatform

Validation: Editor stopped with actual Simulator active reported nativeMobile=false, simulatedMobile=true, detected=true. Isolated controller Refresh created overlay and all 16 bindings across three recreate cycles without duplication (`Validation/MobileControls/SimulatorValidate.cs`, simulator-result.txt); eight input regressions passed; compilation zero errors/warnings; Console no new errors. No Play, saves or build controlled. Restart Play with Simulator active to use the correction in the current session.


## Direct menu and dialogue taps (2026-12-07)

CaptureMobileGuiTap reads primary touchscreen release directly through Input System, with a mouse-release fallback for Simulator. It ignores the virtual controls' hit regions. The shared PointerButton consumes the tap in the scaled IMGUI coordinate system, covering inventory, title/settings/shop menus and dialogue choices without depending on legacy mouse emulation. Existing native mouse button callbacks consume the same tap token, preventing click-through/double activation; disabled targets and old-frame input are rejected. No per-frame allocations in capture.

DrawContinuePrompt accepts a mobile tap anywhere outside virtual controls. Plain resident, object and visitor dialogues also advance from the free screen area. Choice screens still require tapping the desired row; naming input does not implicitly confirm. Bath dialogue retains its existing pointer-down handler to avoid advancing again on release. Kewne naming now shows an explicit Confirm/Confirmar button on the right with a separate input and a10-unit gap; the mobile OK action also confirms.

Validation/MobileTaps: isolated GUI15checks PASS (scaled shared button, actual two-choice selection, actual continue callback outside panel, one callback per tap, disabled/stale guards, actual Kewne input versus confirmation and retained name). Input System10checks PASS (raw touch begin/end capture/coordinate conversion plus existing buttons/stick/menu/focus/teardown). Compilation zero errors/warnings; no Play, saves, build or physical-device test.


## Prefabs editaveis — cidade e torre (2026-12-07)

Abra com duplo clique no Project:

- `Assets/AzureDreams/Resources/UI/Mobile/CityControls.prefab` — cidade e interiores. Levantar e Virar ficam desativados inicialmente.
- `Assets/AzureDreams/Resources/UI/Mobile/TowerControls.prefab` — torre, com todas as acoes.

Edite no Prefab Mode, fora do Play. O jogo instancia o prefab correspondente automaticamente; nao precisa adicionar uma copia a cena. Alteracoes na instancia durante Play nao sao salvas no prefab.

Em `Safe area/Navigation/Movement`, mova ou dimensione o conjunto do direcional; `Stick base` e `Move` sao base e alavanca. Ajuste `Movement` para mover ambos juntos. Os botoes ficam em `Navigation` (confirmar/cancelar) e `Gameplay actions`. `RectTransform` controla posicao/tamanho/ancoras, `Image` controla cor/transparencia/sprite, `Label/Text` controla texto/fonte. O `controlPath` do componente oficial OnScreenButton/OnScreenStick define a acao.

As referencias do layout sao serializadas no componente `MobileControlsOverlay`; `Build` apenas inicializa os controles, sem reconstruir a hierarquia ou repor posicoes/cores. Rotulos padrao sao traduzidos uma vez; textos personalizados sao mantidos. O campo `Menu Navigation Offset` do componente desloca a navegacao durante dialogos/menus e restaura o layout original ao fechar.

A troca cidade/torre libera toques pressionados antes de substituir o Canvas. A deteccao mobile/Simulator e o Preview Mobile Controls continuam iguais. Existe um fallback gerado por codigo se o prefab estiver ausente.

Validacao: compilacao0erros0avisos;71checks nos dois prefabs (referencias, preservar edicoes, menus, troca cidade/torre/cidade, bindings sem duplicacao e cleanup),10checksInputSystem com prefab real (multitoque/stick/foco/desligamento), previewGPU1280x720 da torre inspecionada. Validation/MobilePrefabs. Fixtures iniciais Input/Render tentaram adicionar um segundo Overlay ao prefab e falharam; corrigidas para GetComponent, rodadas finais PASS. Sem Play/build/saves/teste celular fisico.


## Gestos e intensidade do direcional (2026-12-07)

- Juntar dois dedos aproxima o zoom; afastar os dedos reduz o zoom (sentido solicitado pelo usuario). A alteracao e continua e respeita os limites existentes0.55..1.8 de distancia.
- Deslizar um dedo para cima gira a camera45graus a esquerda; para baixo45graus a direita. Mais percurso pode produzir mais passos, mantendo a suavizacao de camera existente.
- Os dedos precisam comecar fora dos controles virtuais. Um dedo no direcional e outro na cena permitem andar e girar a camera ao mesmo tempo. Dois dedos livres fazem pinch; o dedo restante ao terminar nao vira um swipe. Gestos/release nao avancam dialogos. Menus e travas existentes da camera continuam respeitados; deltas nao usados sao descartados no proximo frame.
- Direcional com intensidade menor anda; a partir de75% corre e volta a andar abaixo de60% (histerese para evitar tremedeira). Usa a magnitude bruta do stick, incluindo diagonais. A intensidade prevalece sobre autorun na cidade. Corrida manual de teclado/controle/botao continua funcionando; corrida analogica nao ativa o atalho manual de acelerar turnos com levantar. As restricoes existentes de corrida na torre permanecem.

No Prefab Mode de CityControls/TowerControls, `MobileControlsOverlay` expoe **Run Threshold** e **Walk Threshold**. O novo componente `MobileTouchGestures` expoe **Pinch Sensitivity** e **Swipe Threshold** (fracao do menor lado da tela). O layout editado pelo usuario foi preservado: cidade7botoes, torre15 no momento desta tarefa; os controles nao foram recriados.

`TowerGameController.MobileGestures.cs` integra intensidade e polling de gestos. `MobileTouchGestures.cs` mantem16slots fixos e identifica ownership no inicio do toque, sem alocacoes por frame. Zoom/rotacao sao consumidos uma unica vez nas rotinas de camera ja existentes. O canvas WebGL usa `touch-action:none`, restrito ao jogo, para evitar que o navegador consuma o pinch.

Validacao isolada no Editor: compile0erros0avisos;21checks de gestos por layout (42total),21de intensidade/teclado/gamepad/foco/autorun,63de preservacao dos prefabs/troca e15de menus+10deinputanteriores PASS. Entrada real simulada por Touchscreen/InputSystem; sem Play, build ou saves. Sem teste em celular fisico/WebGL compilado. Evidencia `Validation/MobileGestures`. Uma tentativa inicial da fixture usou delta event em bitfield de tecla e foi corrigida para KeyboardState/GamepadState. A fixture de prefabs antiga esperava15botoes tambem na cidade; a revisada respeita a quantidade atual editada pelo usuario.


2026-12-07: botão waitTurn/Moto na cidade só aparece com compra aura_bike registrada. Na torre permanece Passar turno, independente de possuir a moto. Alteração aplicada em runtime, preservando layout dos prefabs. Validado:24 cenários isolados de disponibilidade, menus e layout; compilação sem erros/avisos. Sem Play/build/saves.
