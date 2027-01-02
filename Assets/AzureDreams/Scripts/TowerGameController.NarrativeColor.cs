using UnityEngine;
using AreaGrade = PostProcessingController.AreaGrade;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Reimagined-only narrative color direction (GRIS-inspired) layered smoothly on top
    /// of the per-area grade in TowerGameController.Atmosphere.cs. Classic mode is untouched.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private enum NarrativeMood : byte
        {
            None,
            CherrlFaint,
            RomanticDate
        }

        private NarrativeMood _narrativeMood;
        private float _rareTreasurePulseUntil = -10f;
        private const float RareTreasurePulseDuration = 0.80f;

        private void SetNarrativeMood(NarrativeMood mood) => _narrativeMood = mood;

        private void TriggerRareTreasureGradePulse()
        {
            if (!AssetMode.IsReimagined) return;
            _rareTreasurePulseUntil = Time.unscaledTime + RareTreasurePulseDuration;
        }

        private AreaGrade ApplyNarrativeColorGrade(AreaGrade grade)
        {
            if (!AssetMode.IsReimagined) return grade;

            // 1. Prólogo com Guy: tons quentes, sombras suaves e sensação de memória.
            if (_prologue != Prologue.Off)
            {
                var memory = new AreaGrade
                {
                    exposure = 1.03f,
                    saturation = 0.88f,
                    contrast = 1.02f,
                    vignette = 0.16f,
                    shadowTint = new Color(1.06f, 0.96f, 0.84f),
                    highlightTint = new Color(1.14f, 1.04f, 0.86f),
                };
                return AreaGrade.Lerp(grade, memory, 0.85f);
            }

            // 2. Chuva após a batalha (BeldoHomecoming): paleta azul-acinzentada e reflexos suaves.
            if (_homecomingScene is >= HomecomingScene.Exterior and <= HomecomingScene.Closing)
            {
                var rain = new AreaGrade
                {
                    exposure = 0.90f,
                    saturation = 0.78f,
                    contrast = 1.04f,
                    vignette = 0.18f,
                    shadowTint = new Color(0.86f, 0.93f, 1.08f),
                    highlightTint = new Color(0.90f, 0.96f, 1.06f),
                };
                return AreaGrade.Lerp(grade, rain, 0.80f);
            }

            // 3. Aparição / confronto de Beldo: sombras violetas e redução da luminosidade ambiente.
            bool beldoPresence = _beldoScene is BeldoScene.Vision or BeldoScene.Introduction ||
                (_area == Area.Tower && _floor == 40 && !InSecondTower && _beldoBeaten == null && _beldoScene == BeldoScene.None);
            if (beldoPresence)
            {
                var beldo = grade;
                beldo.exposure *= 0.91f;
                beldo.saturation *= 0.93f;
                beldo.vignette = Mathf.Max(beldo.vignette, 0.18f);
                beldo.shadowTint = Color.Lerp(beldo.shadowTint, new Color(1.06f, 0.84f, 1.18f), 0.72f);
                beldo.highlightTint = Color.Lerp(beldo.highlightTint, new Color(0.98f, 0.90f, 1.08f), 0.45f);
                return beldo;
            }

            // 4. Derrota de Beldo (Reunion / Farewell): recuperação gradual e luminosa das cores.
            if (_beldoScene is BeldoScene.Reunion or BeldoScene.Farewell)
            {
                var recovery = grade;
                recovery.exposure = Mathf.Lerp(grade.exposure, 1.06f, 0.65f);
                recovery.saturation = Mathf.Lerp(grade.saturation, 1.08f, 0.65f);
                recovery.vignette *= 0.5f;
                recovery.highlightTint = Color.Lerp(grade.highlightTint, new Color(1.10f, 1.05f, 0.95f), 0.6f);
                return recovery;
            }

            // 5. Humor narrativo explícito (Cherrl desmaiando / Encontros românticos).
            if (_narrativeMood == NarrativeMood.CherrlFaint)
            {
                var faint = grade;
                faint.exposure *= 0.94f;
                faint.saturation *= 0.72f;
                faint.vignette = Mathf.Max(faint.vignette, 0.20f);
                faint.shadowTint = Color.Lerp(faint.shadowTint, new Color(0.84f, 0.92f, 1.10f), 0.65f);
                return faint;
            }
            if (_narrativeMood == NarrativeMood.RomanticDate)
            {
                var warm = grade;
                warm.exposure = Mathf.Lerp(warm.exposure, 1.06f, 0.55f);
                warm.saturation = Mathf.Lerp(warm.saturation, 1.08f, 0.55f);
                warm.contrast = Mathf.Lerp(warm.contrast, 1.01f, 0.5f);
                warm.highlightTint = Color.Lerp(warm.highlightTint, new Color(1.14f, 1.01f, 0.88f), 0.6f);
                return warm;
            }

            // 6. Descoberta de tesouro raro: breve redução da saturação ao redor + realce cálido.
            float rareRem = _rareTreasurePulseUntil - Time.unscaledTime;
            if (rareRem > 0f)
            {
                float w = Mathf.Sin(Mathf.Clamp01(rareRem / RareTreasurePulseDuration) * Mathf.PI);
                grade.saturation = Mathf.Lerp(grade.saturation, 0.84f, 0.55f * w);
                grade.vignette = Mathf.Lerp(grade.vignette, Mathf.Max(grade.vignette, 0.22f), 0.65f * w);
                grade.highlightTint = Color.Lerp(grade.highlightTint, new Color(1.12f, 1.06f, 0.90f), 0.5f * w);
            }

            return grade;
        }
    }
}
