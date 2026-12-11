using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Graphics option "Particles": the decorative particle systems of the remake (interior dust and
    /// light shafts, tower mist and falling dust, bath/meal steam, swimming ripples, spell trails and
    /// impact bursts, hit sparks, Aura Bike dust). Gameplay feedback that is not particles (damage
    /// numbers, flashes, the original FX) stays. Default on for desktop, off on phones.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const string ParticlesPreference = "ad_settings_particles";
        private static bool? _particlesEnabled;

        internal static bool ParticlesEnabled =>
            _particlesEnabled ??= PlayerPrefs.GetInt(ParticlesPreference, MobileProfile.Active ? 0 : 1) != 0;

        private void DrawParticlesSetting()
        {
            bool value = GraphicsToggle(T("Particles", "Partículas"), ParticlesEnabled);
            if (value == ParticlesEnabled) return;
            _particlesEnabled = value;
            PlayerPrefs.SetInt(ParticlesPreference, value ? 1 : 0);
            PlayerPrefs.Save();
            if (!value) StopDecorativeParticles();
        }

        private void StopDecorativeParticles()
        {
            if (_dustMotes) _dustMotes.gameObject.SetActive(false);
            if (_towerMist) _towerMist.gameObject.SetActive(false);
            if (_towerDust) _towerDust.gameObject.SetActive(false);
            foreach (var plume in FindObjectsByType<SteamPlume>(FindObjectsInactive.Exclude))
                if (plume) Destroy(plume.gameObject);
        }
    }
}
