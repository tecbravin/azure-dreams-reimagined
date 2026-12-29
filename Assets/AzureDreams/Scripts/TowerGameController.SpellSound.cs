using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Spell impact sounds: the original CD recording of each spell (Tools/extract_spell_sounds.py), cut to its strongest
    /// moment. In the original it runs through the whole animation; here it starts when the spell lands.
    /// Also the small pitch change that keeps repeated blows from sounding identical (Redesigned only).
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const int MixtureSoundOffset = 52; // the mixtures have their own table after the spells
        private const float SpellSoundGain = 0.65f, SameSpellSoundGap = 0.15f;

        private Dictionary<int, string> _spellSoundFiles;
        private readonly Dictionary<string, AudioClip> _spellSoundClips = new();
        private readonly Dictionary<string, float> _spellSoundTimes = new();
        private readonly System.Random _soundRandom = new(); // never the run's random numbers
        private int _mixtureSpell; // spell behind the mixture whose cues are being queued

        private AudioClip SpellSound(int index)
        {
            if (index <= 0) return null;
            if (_spellSoundFiles == null)
            {
                _spellSoundFiles = new Dictionary<int, string>();
                var list = AssetMode.Load<TextAsset>("Tower/Spells/cues");
                if (!list) return null;
                foreach (string line in list.text.Split('\n'))
                {
                    int space = line.IndexOf(' ');
                    if (space > 0 && int.TryParse(line[..space], out int cue)) _spellSoundFiles[cue] = line[(space + 1)..].Trim();
                }
            }
            if (!_spellSoundFiles.TryGetValue(index, out string file)) return null;
            if (!_spellSoundClips.TryGetValue(file, out var clip) || !clip)
            {
                _spellSoundClips[file] = clip = AssetMode.Load<AudioClip>("Tower/Spells/" + file);
                if (clip && clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
            }
            return clip;
        }

        /// <summary>The spell as its caster's element casts it; walls and mirrors keep their own identity.</summary>
        private int SpellSoundIndex(int spell, int element) =>
            spell <= 0 ? 0 : spell == SalalSpell ? SpellForElement(26, element) : spell == JinxSpell ? 33 : spell == RageSpell ? 16 : spell == HardbackSpell ? 17 : spell > SalalSpell ? 0 : SpellFamily(spell) is 5 or 6 ? spell : SpellForElement(spell, element);

        private void PlaySpellSound(SpellCue cue)
        {
            if (cue.Sounded) return;
            cue.Sounded = true;
            var clip = SpellSound(cue.Sound);
            if (!clip) return;
            // An area spell lands on many cells at once: one sound, not a pile of them.
            float now = Time.unscaledTime;
            if (_spellSoundTimes.TryGetValue(clip.name, out float last) && now - last < SameSpellSoundGap) return;
            _spellSoundTimes[clip.name] = now;
            PlayPlacedClip(clip, SpellSoundGain, cue.To);
        }

        private static bool VariesInPitch(RetailSfx sound) => sound is RetailSfx.Hit or RetailSfx.MonsterAttack or RetailSfx.WeaponSwing or
            RetailSfx.Punch or RetailSfx.MonsterDefeat or RetailSfx.MonsterDefeatAlt or RetailSfx.CycloneDash or RetailSfx.Jump or
            RetailSfx.Throw or RetailSfx.PutDown or RetailSfx.Lift or RetailSfx.KrakenShock;

        private readonly Dictionary<RetailSfx, float> _attackPitch = new();

        // Keep consecutive swings distinguishable without touching the tower RNG.
        private float AttackPitch(RetailSfx sound)
        {
            float pitch = .97f + .06f * (float)_soundRandom.NextDouble();
            if (_attackPitch.TryGetValue(sound, out var previous) && Mathf.Abs(pitch - previous) < .012f)
                pitch += pitch < 1f ? .025f : -.025f;
            return _attackPitch[sound] = pitch;
        }

        private float RepeatedSoundPitch() => AssetMode.IsReimagined ? 0.96f + 0.08f * (float)_soundRandom.NextDouble() : 1f;
    }
}
