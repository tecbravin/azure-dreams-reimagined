using UnityEngine;
using FogSettings = PostProcessingController.FogSettings;
using AreaGrade = PostProcessingController.AreaGrade;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Per-area atmosphere fed to the post-process composite (PostProcessingController.Atmosphere.cs):
    ///  - Fog. Classic follows the retail dungeon view setup (init_dungeon_view.c / setup.c):
    ///    SetFarColor(0, 0, 0) and SetFogFar(0x1000, 0x200) -> black, reaching full at 0x1000 units.
    ///    0x1000 units at 64 per world unit (the tower height scale, TowerGroundY = height / 64) is 64.
    ///    The near point and the 0.7 cap are tuned by eye (8..64 at full strength read as too heavy);
    ///    the GTE depth-cue curve itself was not measured. Reimagined uses a coloured fog per area.
    ///  - Area grade (part of "Color grading"): tower darker with a light red cast, town brighter and
    ///    sunny, interiors warm oil-lamp light with a faint flicker and a deeper vignette.
    /// Values blend over about half a second when the area changes.
    /// </summary>
    public sealed partial class TowerGameController
    {
        private enum AtmosphereZone { Neutral, Tower, TowerVolcanic, TowerCrystal, TowerDeepForest, Town, Interior }

        private FogSettings _fogNow;
        private AreaGrade _gradeNow = AreaGrade.Neutral;
        private bool _atmosphereStarted;

        private static readonly FogSettings ClassicFog = new()
            { enabled = true, color = Color.black, start = 16f, end = 64f, density = 0.7f, background = 0f };

        private static FogSettings ReimaginedFog(AtmosphereZone zone) => zone switch
        {
            // Dark red-black depth haze; also veils distant silhouettes in the tower.
            AtmosphereZone.Tower => new FogSettings
                { enabled = true, color = new Color(0.07f, 0.025f, 0.03f), start = 11f, end = 30f, density = 0.35f, background = 0.16f },
            // Warm volcanic magma haze.
            AtmosphereZone.TowerVolcanic => new FogSettings
                { enabled = true, color = new Color(0.14f, 0.038f, 0.015f), start = 10f, end = 28f, density = 0.34f, background = 0.18f },
            // Cool sapphire-amethyst cavern mist.
            AtmosphereZone.TowerCrystal => new FogSettings
                { enabled = true, color = new Color(0.04f, 0.065f, 0.15f), start = 11f, end = 31f, density = 0.32f, background = 0.16f },
            // Damp emerald deep-forest mist.
            AtmosphereZone.TowerDeepForest => new FogSettings
                { enabled = true, color = new Color(0.025f, 0.075f, 0.042f), start = 11f, end = 30f, density = 0.33f, background = 0.16f },
            // Warm, bright sun haze in the distance.
            AtmosphereZone.Town => new FogSettings
                { enabled = true, color = new Color(0.93f, 0.86f, 0.70f), start = 16f, end = 55f, density = 0.16f, background = 0.05f },
            // Smoky amber darkness away from the lamps.
            AtmosphereZone.Interior => new FogSettings
                { enabled = true, color = new Color(0.11f, 0.06f, 0.025f), start = 9f, end = 24f, density = 0.2f, background = 0f },
            _ => default,
        };

        private static AreaGrade ZoneGrade(AtmosphereZone zone) => zone switch
        {
            AtmosphereZone.Tower => new AreaGrade
            {
                exposure = 0.84f, saturation = 1.04f, contrast = 1.06f, vignette = 0.1f,
                shadowTint = new Color(1.10f, 0.90f, 0.88f), highlightTint = new Color(1.04f, 0.97f, 0.95f),
            },
            AtmosphereZone.TowerVolcanic => new AreaGrade
            {
                exposure = 0.88f, saturation = 1.10f, contrast = 1.08f, flicker = 0.015f, vignette = 0.12f,
                shadowTint = new Color(1.14f, 0.88f, 0.82f), highlightTint = new Color(1.12f, 0.96f, 0.84f),
            },
            AtmosphereZone.TowerCrystal => new AreaGrade
            {
                exposure = 0.88f, saturation = 1.08f, contrast = 1.07f, vignette = 0.10f,
                shadowTint = new Color(0.88f, 0.94f, 1.14f), highlightTint = new Color(0.94f, 1.02f, 1.12f),
            },
            AtmosphereZone.TowerDeepForest => new AreaGrade
            {
                exposure = 0.87f, saturation = 1.08f, contrast = 1.05f, vignette = 0.11f,
                shadowTint = new Color(0.88f, 1.08f, 0.92f), highlightTint = new Color(1.04f, 1.06f, 0.90f),
            },
            AtmosphereZone.Town => new AreaGrade
            {
                exposure = 1.08f, saturation = 1.10f, contrast = 1.03f,
                shadowTint = new Color(0.97f, 0.99f, 1.04f), highlightTint = new Color(1.07f, 1.02f, 0.90f),
            },
            AtmosphereZone.Interior => new AreaGrade
            {
                exposure = 0.94f, saturation = 0.95f, contrast = 1.05f, flicker = 0.02f, vignette = 0.25f,
                shadowTint = new Color(1.06f, 0.93f, 0.80f), highlightTint = new Color(1.12f, 1.00f, 0.80f),
            },
            _ => AreaGrade.Neutral,
        };

        // Reimagined time of day in the open town (the original has no clock): each town day (a return
        // from the tower) starts in a cool, bright morning, reaches the normal sunny grade after ~5 min
        // played in town and turns into a golden late afternoon after ~15 min.
        private int _timeOfDayStoryDay = -1;
        private float _timeOfDaySeconds;

        private AreaGrade TownTimeOfDay(AreaGrade noon)
        {
            if (_timeOfDayStoryDay != StoryDay) { _timeOfDayStoryDay = StoryDay; _timeOfDaySeconds = 0f; }
            if (_area == Area.Town) _timeOfDaySeconds += Time.unscaledDeltaTime;
            var morning = noon;
            morning.exposure = 1.1f; morning.saturation = 1.02f;
            morning.shadowTint = new Color(0.94f, 0.98f, 1.07f); morning.highlightTint = new Color(1.02f, 1.03f, 1.02f);
            var evening = noon;
            evening.exposure = 0.98f; evening.saturation = 1.16f; evening.contrast = 1.06f; evening.vignette = 0.12f;
            evening.shadowTint = new Color(0.98f, 0.92f, 1.04f); evening.highlightTint = new Color(1.16f, 0.98f, 0.78f);
            float minutes = _timeOfDaySeconds / 60f;
            if (minutes < 5f) return AreaGrade.Lerp(morning, noon, Mathf.SmoothStep(0f, 1f, minutes / 5f));
            return AreaGrade.Lerp(noon, evening, Mathf.SmoothStep(0f, 1f, (minutes - 10f) / 8f));
        }

        private FogSettings TownTimeOfDayFog(FogSettings noon)
        {
            var morning = noon;
            morning.color = new Color(0.84f, 0.90f, 0.96f);
            morning.density = 0.14f;
            var evening = noon;
            evening.color = new Color(0.95f, 0.68f, 0.44f);
            evening.density = 0.21f;
            float minutes = _timeOfDaySeconds / 60f;
            if (minutes < 5f) return FogSettings.Lerp(morning, noon, Mathf.SmoothStep(0f, 1f, minutes / 5f));
            return FogSettings.Lerp(noon, evening, Mathf.SmoothStep(0f, 1f, (minutes - 10f) / 8f));
        }

        private AtmosphereZone CurrentAtmosphereZone()
        {
            if (_titlePage != TitlePage.Closed || _prologue != Prologue.Off) return AtmosphereZone.Neutral;
            if (_area == Area.Tower)
            {
                if (InVolcanicFloor) return AtmosphereZone.TowerVolcanic;
                if (InCrystalFloor) return AtmosphereZone.TowerCrystal;
                if (InDeepForestFloor) return AtmosphereZone.TowerDeepForest;
                return AtmosphereZone.Tower;
            }
            return _interior ? AtmosphereZone.Interior : AtmosphereZone.Town;
        }

        private void UpdateAtmosphere()
        {
            TickFoliageShockwave();
            if (!_cameraEffects) return;
            var zone = CurrentAtmosphereZone();
            var fog = zone == AtmosphereZone.Neutral ? default :
                AssetMode.IsReimagined ? ReimaginedFog(zone) : ClassicFog;
            var grade = ZoneGrade(zone);
            if (AssetMode.IsReimagined && zone != AtmosphereZone.Neutral)
            {
                // Balance warm light with cooler shade. Keep the biome highlight colours.
                grade.shadowTint = zone switch
                {
                    AtmosphereZone.Tower => new Color(.94f, .97f, 1.06f),
                    AtmosphereZone.TowerVolcanic => new Color(1.06f, .91f, .96f),
                    AtmosphereZone.TowerCrystal => new Color(.87f, .97f, 1.12f),
                    AtmosphereZone.TowerDeepForest => new Color(.88f, 1.04f, 1.02f),
                    AtmosphereZone.Town => new Color(.94f, .99f, 1.06f),
                    _ => new Color(.99f, .96f, .94f),
                };
                grade.contrast += .055f;
            }
            if (zone == AtmosphereZone.Town && AssetMode.IsReimagined)
            {
                grade = TownTimeOfDay(grade);
                fog = TownTimeOfDayFog(fog);
            }
            grade = ApplyNarrativeColorGrade(grade);
            float t = _atmosphereStarted ? 1f - Mathf.Exp(-Time.unscaledDeltaTime * 4f) : 1f;
            _atmosphereStarted = true;
            _fogNow = FogSettings.Lerp(_fogNow, fog, t);
            if (!fog.enabled && _fogNow.density < 0.002f) _fogNow.enabled = false;
            _gradeNow = AreaGrade.Lerp(_gradeNow, grade, t);
            _cameraEffects.atmosphereFog = _fogNow;
            _cameraEffects.areaGrade = _gradeNow;
            // Protect a band in camera space, including both ends of a conversation.
            if (!AssetMode.IsReimagined || zone == AtmosphereZone.Neutral || !_player || !_gameCamera)
            {
                _cameraEffects.dialogueDof = 0f;
                return;
            }
            var cameraTransform = _gameCamera.transform;
            var forward = cameraTransform.forward;
            var feet = _player.transform.position;
            float focus = Vector3.Dot(feet - cameraTransform.position, forward);
            float speakerOffset = _storySpeaker ? Vector3.Dot(_storySpeaker.transform.position - feet, forward) : 0f;
            float near = Mathf.Min(-3.2f, speakerOffset - 2f);
            float far = Mathf.Max(2.8f, speakerOffset + 1.6f);
            // Expand immediately, ease back after a distant speaker leaves.
            _cameraEffects.focusNear = Mathf.Min(near, Mathf.Lerp(_cameraEffects.focusNear, near, t));
            _cameraEffects.focusFar = Mathf.Max(far, Mathf.Lerp(_cameraEffects.focusFar, far, t));
            _cameraEffects.dialogueFocus = focus;
            // Shift only the rendered range. Keep the biome blend independent of zoom.
            if (_fogNow.enabled && focus > 0f)
            {
                var visibleFog = _fogNow;
                float shift = Mathf.Max(0f, focus + _cameraEffects.focusFar - visibleFog.start);
                visibleFog.start += shift;
                visibleFog.end += shift;
                _cameraEffects.atmosphereFog = visibleFog;
            }
            if (MobileProfile.Active)
            {
                _cameraEffects.dialogueDof = 0f;
                return;
            }
            float amount = _storySpeaker ? .86f : zone == AtmosphereZone.Interior ? .28f : .42f;
            _cameraEffects.dialogueDof = Mathf.MoveTowards(_cameraEffects.dialogueDof, amount, Time.unscaledDeltaTime * 2f);
        }
    }
}
