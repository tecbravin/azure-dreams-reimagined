using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private int _settingsTooltipPage = -1;
        private static readonly string[] MobileFpsChoices = { "30", "60" };
        private void DrawMobilePreferences()
        {
            if (!UseCompactMobileHud && !OnScreenControlsEnabled) return;
            float size = MobileControlPreferences.Size, alpha = MobileControlPreferences.Opacity;
            bool left = MobileControlPreferences.LeftHanded;
            int fps = MobileControlPreferences.FrameRate;
            float nextSize = size, nextAlpha = alpha;
            bool nextLeft = left;
            int nextFps = fps;
            FormNavItem();
            if (HudFormRow(SettingsRowHeight, out var row))
            {
                nextSize = HudFormSlider(row, T("Touch button size", "Tamanho dos botões"), size, .75f, 1.25f, Mathf.RoundToInt(size*100f)+"%");
                HudFormTooltip(row, T("Resize the touch buttons and their spacing.", "Ajusta o tamanho e o espaçamento dos botões de toque."));
            }
            FormNavItem();
            if (HudFormRow(SettingsRowHeight, out row))
            {
                nextAlpha = HudFormSlider(row, T("Touch button opacity", "Opacidade dos botões"), alpha, .25f, 1f, Mathf.RoundToInt(alpha*100f)+"%");
                HudFormTooltip(row, T("Lower values make touch controls more transparent.", "Valores menores deixam os controles mais transparentes."));
            }
            FormNavItem();
            if (HudFormRow(SettingsRowHeight, out row))
            {
                nextLeft = HudFormToggle(row, T("Left-handed controls", "Controles para canhotos"), left);
                HudFormTooltip(row, T("Place movement on the right and actions on the left.", "Coloca o direcional à direita e as ações à esquerda."));
            }
            if (UseCompactMobileHud) FormNavItem();
            if (UseCompactMobileHud && HudFormRow(SettingsRowHeight, out row))
            {
                int pick = HudFormChoice(row, T("Frame rate", "Quadros por segundo"), 180f, false, MobileFpsChoices, fps == 60 ? 1 : 0);
                if (pick >= 0) nextFps = pick == 1 ? 60 : 30;
                HudFormTooltip(row, T("30 saves battery. 60 is smoother but may use more battery and produce more heat.", "30 poupa bateria. 60 é mais suave, mas pode consumir mais bateria e aquecer mais."));
            }
            if (Mathf.Approximately(size,nextSize) && Mathf.Approximately(alpha,nextAlpha) && left == nextLeft && fps == nextFps) return;
            MobileControlPreferences.Save(nextSize,nextAlpha,nextLeft,nextFps);
            if (_mobileControls) _mobileControls.ApplyUserPreferences();
        }

        private string GraphicsOptionDescription(string label)
        {
            if (label == T("Post-processing", "Pós-processamento")) return T("Enable screen effects. Disabling them reduces GPU work.", "Ativa os efeitos de tela. Desligar reduz o trabalho da GPU.");
            if (label == T("Bloom", "Brilho")) return T("Adds a glow around bright areas.", "Adiciona brilho ao redor das áreas claras.");
            if (label == T("Depth of field", "Profundidade de campo")) return T("Blurs objects outside the focus distance.", "Desfoca objetos fora da distância de foco.");
            if (label == T("Ambient occlusion", "Oclusão de ambiente")) return T("Adds contact shadows around nearby surfaces.", "Adiciona sombras de contato entre superfícies próximas.");
            if (label == T("Vignette", "Vinheta")) return T("Darkens the edges of the screen.", "Escurece as bordas da tela.");
            if (label == T("Film grain", "Granulação")) return T("Adds fine film-like noise.", "Adiciona ruído fino semelhante a filme.");
            if (label == T("Chromatic aberration", "Aberração cromática")) return T("Separates color channels near screen edges.", "Separa as cores perto das bordas da tela.");
            if (label.StartsWith("FXAA")) return T("Smooths jagged edges at native resolution.", "Suaviza bordas serrilhadas na resolução nativa.");
            if (label == T("Color grading", "Correção de cor")) return T("Adjusts the overall color palette.", "Ajusta a paleta de cores da imagem.");
            if (label == T("CRT scanlines", "Linhas CRT")) return T("Adds horizontal lines like a CRT display.", "Adiciona linhas horizontais semelhantes às de uma TV de tubo.");
            if (label == T("PS1 vertex snapping", "Encaixe de vértices PS1")) return T("Snaps geometry to a coarse grid for the PS1 look.", "Encaixa a geometria em uma grade para reproduzir o visual PS1.");
            if (label == T("PS1 affine texture warp", "Deformação de textura afim (PS1)")) return T("Reproduces the PS1 texture distortion.", "Reproduz a distorção de texturas do PS1.");
            if (label == T("PS1 color quantization", "Quantização de cores PS1")) return T("Reduces the number of color tones.", "Reduz a quantidade de tons de cor.");
            if (label == T("Low resolution (point filter)", "Baixa resolução (pixels nítidos)")) return T("Renders at lower resolution with sharp pixels.", "Renderiza em resolução menor com pixels nítidos.");
            if (label == T("Particles", "Partículas")) return T("Decorative mist, dust and sparks. Turn off to reduce GPU work.", "Névoa, poeira e faíscas decorativas. Desligue para reduzir o trabalho da GPU.");
            if (label == T("Tower tile relief and soft edges", "Relevo e bordas suaves nos tiles da torre")) return T("Adds depth and soft edges to tower floor tiles.", "Adiciona relevo e bordas suaves ao piso da torre.");
            if (label == T("Temperature", "Temperatura")) return T("Shift the image towards cool blue or warm orange.", "Ajusta a imagem para tons frios ou quentes.");
            if (label == T("Tint", "Matiz")) return T("Shift the image between green and magenta.", "Ajusta a imagem entre verde e magenta.");
            if (label == T("Saturation", "Saturação")) return T("Adjust color vividness.", "Ajusta a vivacidade das cores.");
            if (label == T("Contrast", "Contraste")) return T("Adjust the difference between light and dark.", "Ajusta a diferença entre áreas claras e escuras.");
            if (label == T("Focal distance", "Distância focal")) return T("Set the distance at which objects remain sharp.", "Define a distância em que os objetos ficam nítidos.");
            if (label == T("Threshold", "Limiar")) return T("Minimum brightness that receives bloom.", "Brilho mínimo necessário para receber o efeito de brilho.");
            if (label == T("Bits per channel", "Bits por canal")) return T("More bits preserve more color tones.", "Mais bits preservam mais tons de cor.");
            if (label == T("Dithering", "Pontilhado")) return T("Adds a pattern to soften color banding.", "Adiciona um padrão de pontos para disfarçar faixas de cor.");
            if (label == T("Pixel height", "Altura em pixels")) return T("Number of vertical pixels in the low resolution image.", "Quantidade de pixels verticais da imagem em baixa resolução.");
            if (label == T("Snap resolution", "Resolução do encaixe")) return T("Lower values make vertex snapping more visible.", "Valores menores deixam o encaixe dos vértices mais visível.");
            return T("Adjust the strength of this effect: ", "Ajusta a força deste efeito: ") + label;
        }
    }
}
