using System.Collections;
using System.Collections.Generic;
using AzureDreams.Core;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        // Trap cues as the retail game plays them: each handler of the trap table (D_800DF2A8, decomp
        // src/dungeon/effect/trap.c) has its own, there is no shared trigger sound and Bump is silent.
        // Resources/Sfx/Retail/Trap*.wav come from Tools/render_trap_sfx.py.
        private const float RetailTrapTick = 1f / 30f;
        private const int TrapWhistleTick = 12;  // 0x701 while the weight / bars are still falling
        private const int TrapLandingTick = 23;  // 12 + 11: the fall of -0x200 at +2 per tick squared
        private readonly Dictionary<string, AudioSource> _trapVoices = new();

        private static string TrapCue(TowerTrapEffect effect) => effect switch
        {
            TowerTrapEffect.GoUp => "614",
            TowerTrapEffect.Chaos => "611",
            TowerTrapEffect.Slow => "615",
            TowerTrapEffect.Sleep => "520",
            TowerTrapEffect.Blind => "612",
            TowerTrapEffect.Poison => "608",
            TowerTrapEffect.Frog => "613",
            TowerTrapEffect.Seal => "70A",
            TowerTrapEffect.Warp => "705",
            TowerTrapEffect.Bomb => "817",
            // Go Down is a remake addition with no retail cue: it uses the floor-moving rumble.
            TowerTrapEffect.GoDown => "818",
            // Stench is a remake addition: its own sound (_Redesigned assets/SFX/stenchtrap.mp3).
            TowerTrapEffect.Stench => "Stench",
            // Slam, Prison, Rust, Reversal, Crack and Upheaval start their cues where their effect happens.
            _ => null
        };

        // These handlers apply their effect silently while the victim's sprite is off screen (entity flag 0x8000).
        private bool TrapSoundAudible(TowerTrapEffect effect, ActorRecord actor, Vector2Int cell)
        {
            if (effect is not (TowerTrapEffect.Chaos or TowerTrapEffect.Slow or TowerTrapEffect.Sleep or
                TowerTrapEffect.Blind or TowerTrapEffect.Poison or TowerTrapEffect.Frog or TowerTrapEffect.Seal or
                TowerTrapEffect.Prison or TowerTrapEffect.Rust)) return true;
            if (actor == _playerActor || !_gameCamera) return true;
            var point = _gameCamera.WorldToViewportPoint(CellPosition(cell));
            return point.z > 0f && point.x >= 0f && point.x <= 1f && point.y >= 0f && point.y <= 1f;
        }

        // One voice per cue: the retail driver keys a repeated cue off before starting it again.
        private void PlayTrapSound(string cue, Vector3? at = null)
        {
            if (!Application.isPlaying || _sfxVolume <= 0f || cue == null) return;
            if (!_trapVoices.TryGetValue(cue, out var voice) || !voice)
            {
                var clip = AssetMode.Load<AudioClip>($"Sfx/Retail/Trap{cue}");
                if (!clip) return;
                var holder = new GameObject($"Trap sound {cue}");
                holder.transform.SetParent(transform, false);
                voice = holder.AddComponent<AudioSource>();
                voice.playOnAwake = false;
                voice.clip = clip;
                _trapVoices[cue] = voice;
            }
            PlaceVoice(voice, at, _sfxVolume * 0.65f); // same level as PlayRetailSound
            voice.Play();
            if (at.HasValue) PlayRoomEcho(voice.clip, 0.65f);
        }

        // Prison: 0x50D as the four bars appear, 0x701 while they fall, 0x612 when they land.
        private IEnumerator PlayPrisonTrapSounds(Vector3 at)
        {
            int floor = _floor;
            PlayTrapSound("50D", at);
            yield return new WaitForSeconds(TrapWhistleTick * RetailTrapTick);
            if (_area != Area.Tower || _floor != floor) yield break;
            PlayTrapSound("701", at);
            yield return new WaitForSeconds((TrapLandingTick - TrapWhistleTick) * RetailTrapTick);
            if (_area == Area.Tower && _floor == floor) PlayTrapSound("612", at);
        }

        // Reversal rumbles again when the view turns back (advance_timed_z_transition).
        private void ExpireTrapReversal()
        {
            if (_trapReversalUntil == 0 || _trapReversalUntil > _completedTowerTurns) return;
            _trapReversalUntil = 0;
            PlayTrapSound("818");
        }
    }
}
