using System.Collections.Generic;
using UnityEngine;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        // Values are SD_Call selectors in the original PS1 game.
        private enum RetailSfx
        {
            Cursor = 0x502,
            Confirm = 0x503,
            TitleStart = 0x51A,
            TitleOptions = 0x522,
            Pickup = 0x505,
            Equip = 0x508,
            Eat = 0x509,
            Cancel = 0x515,
            CoinBounce = 0x501,
            CasinoBounce = 0x508,
            Jump = 0x50A,
            CasinoJump = Jump,
            SlotReelStop = 0x522,
            CasinoOpen = 0x523,
            SlotSpin = 0x524,
            SlotStart = 0x526,
            WheelTick = 0x701,
            // Koh's evasion hop (update_actor_hop_and_return).
            DodgeHop = 0x701,
            // Critical hit (resolve_attack_damage_and_effects: play_sound_if_enabled(0x700) before the 0x601 hit).
            Critical = 0x700,
            // Carrying (decomp src/dungeon/player/object): try_begin_lift_object 0x511, update_lift_object 0x510
            // when the lift fails, begin_throw_carried_object 0x512, update_put_down_carried_object 0x50C (0x517 on
            // a cell flagged 0x400).
            Lift = 0x511,
            LiftFail = 0x510,
            SandSparkle = 0x600,
            Throw = 0x512,
            PutDown = 0x50C,
            GymMiss = 0x506,
            GymCatch = 0x512,
            GymThrowBack = 0x525,
            CoinPickup = 0x516,
            FeedFamiliar = 0x51E,
            Hit = 0x601,
            // Beldo's flashback script (opcode 1E 02 06).
            BeldoStrike = 0x602,
            WeaponSwing = 0x605,
            Punch = 0x606,
            Rumble = 0x608,
            KrakenShock = 0x60F,
            TrapConfusion = 0x611,
            FallingWeight = 0x612,
            Frog = 0x613,
            TrapTrigger = 0x614,
            // apply_holy_beam_tile_item.c
            HolyTile = 0x816,
            MaliciousTile = 0x60D,
            ScrollFlash = 0x80F,
            TrapSlow = 0x615,
            TrapSleep = 0x520,
            TrapBars = 0x50D,
            TrapRust = 0x70A,
            // Retail use_item_to_increase_attack/defense: create_colored_effect_with_sound(..., 0x616).
            AttributeIncrease = 0x616,
            Restore = 0x702,
            TrapWarp = 0x705,
            Summon = 0x704,
            // Return magic: create_five_point_effect 0x704, finished circle 0x603, familiar crystals 0x802.
            ReturnCircle = 0x704,
            ReturnBeam = 0x603,
            ReturnMagic = 0x802,
            MonsterAttack = 0x804,
            CycloneDash = 0x80E,
            // Picket's theft dash plays the same cue (picket state 0x17: play_sound_if_enabled(0x80E)).
            PicketDash = 0x80E,
            MonsterDefeat = 0x805,
            MonsterDefeatAlt = 0x806,
            BaloonPop = 0x807,
            Spell = 0x816,
            TerrainShift = 0x818,
            // The last stroke of Beldo's sword summon.
            SealBreak = 0x819
        }

        private AudioSource _gameplayAudio;
        private readonly Dictionary<RetailSfx, AudioClip> _retailSounds = new();
        private readonly Dictionary<RetailSfx, int> _retailSoundFrames = new();

        private AudioClip _launchWind;

        private void PreloadCommonSounds()
        {
            _launchWind = AssetMode.Load<AudioClip>("Sfx/Retail/LaunchWind");
            if (_launchWind) _launchWind.LoadAudioData();
            foreach (var sound in new[] { RetailSfx.Cursor, RetailSfx.Confirm, RetailSfx.Cancel, RetailSfx.TitleStart, RetailSfx.TitleOptions,
                         RetailSfx.Hit, RetailSfx.Critical, RetailSfx.DodgeHop, RetailSfx.WeaponSwing, RetailSfx.MonsterAttack, RetailSfx.Spell,
                         RetailSfx.AttributeIncrease, RetailSfx.Lift, RetailSfx.LiftFail, RetailSfx.Throw, RetailSfx.PutDown,
                         RetailSfx.Pickup, RetailSfx.CoinPickup, RetailSfx.SandSparkle, RetailSfx.Equip, RetailSfx.Eat, RetailSfx.FeedFamiliar,
                         RetailSfx.Rumble, RetailSfx.MonsterDefeat, RetailSfx.Jump })
            {
                var clip = AssetMode.Load<AudioClip>($"Sfx/Retail/{(int)sound:X3}");
                if (!clip) continue;
                clip.LoadAudioData();
                _retailSounds[sound] = clip;
            }
        }

        private void PlayRetailSound(RetailSfx sound, float gain = 0.65f, Vector3? at = null)
        {
            if (_planningEarly) { DeferSound(sound, gain, at); return; }
            if (!Application.isPlaying || _sfxVolume <= 0f ||
                (_retailSoundFrames.TryGetValue(sound, out int frame) && frame == Time.frameCount))
                return;

            if (!_retailSounds.TryGetValue(sound, out var clip))
                _retailSounds[sound] = clip = AssetMode.Load<AudioClip>($"Sfx/Retail/{(int)sound:X3}");
            if (!clip) return;
            _retailSoundFrames[sound] = Time.frameCount;
            bool attack = sound is RetailSfx.WeaponSwing or RetailSfx.MonsterAttack or RetailSfx.Punch or RetailSfx.Hit;
            float pitch = attack && _area == Area.Tower ? AttackPitch(sound) : VariesInPitch(sound) ? RepeatedSoundPitch() : 1f;
            if (!at.HasValue && pitch == 1f) { PlayRetailClip(clip, gain); return; }
            PlayPlacedClip(clip, gain, at, pitch); // SpatialSound.cs: from its side of the screen, with the tower's echo
            if (at.HasValue) PlayRoomEcho(clip, gain);
        }

        private void PlayRetailClip(AudioClip clip, float gain)
        {
            if (!Application.isPlaying || _sfxVolume <= 0f) return;
            if (!_gameplayAudio)
            {
                _gameplayAudio = gameObject.AddComponent<AudioSource>();
                _gameplayAudio.playOnAwake = false;
                _gameplayAudio.spatialBlend = 0f;
                _gameplayAudio.volume = _sfxVolume;
            }
            _gameplayAudio.PlayOneShot(clip, gain);
        }
    }
}
