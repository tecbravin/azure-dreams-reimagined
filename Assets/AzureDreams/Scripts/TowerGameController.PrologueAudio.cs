using UnityEngine;

namespace AzureDreamsReimagined
{
    /// <summary>
    /// Prologue music and scene sounds.
    ///  - "Memories of Hero's Father" (OST 2, TOWN.BIN sequence town_1511, exported by Tools/adsnd/export_extra_cue.py as
    ///    Media/Music/MemoriesOfHerosFather.ogg) plays from the birth scene to the end of Guy's talk with young Nico
    ///    and young Koh (user request; the cue -> scene link was not decoded).
    ///  - Scene sounds come from the prologue house bank (TOWN.BIN VAB 0x3D6000; script opcode 1E lo hi plays 0x07hi:lo),
    ///    extracted as Sfx/Retail/Prologue70X.wav by Tools/extract_retail_sfx.py --scene prologue:
    ///      Rain scene (Aunt/Wreath/Grandpa, TOWN.BIN 0x427B17..): 0x705 when the necklace breaks (ominous sting).
    ///      Return in the rain (0x427CDC..): 0x702 four times with waits of 10/60/10/30 ticks (knocks) before
    ///      "A... Guy?"; 0x701 + 0x706 after "......!" (the door opens and the familiar comes in); 0x703 + 0x704 after
    ///      Wreath's "Guy!".
    ///    The rain itself is not a script cue: the looping rain bed (0x704's noise, looped) is the remake's, playing from
    ///    the start of the return scene until the familiar comes in (user request). The fade-in plays once, then only
    ///    the middle-to-end part repeats (Tools/build_prologue_rain_loop.py).
    ///  - Wreath's "Aaaa, ......" / "Guy!" (same window in the original: motions 05 and 09 between the two parts) is
    ///    revealed slowly, and she turns her back to the camera before "Guy!".
    /// </summary>
    public sealed partial class TowerGameController
    {
        private const string PrologueFatherMusicCue = "MemoriesOfHerosFather";
        private const int RainNecklacePage = 6;      // RainLines: "My necklace... it broke..."
        private const int WreathCryPage = 11;        // ReturnInRainLines: "Aaaa, ......\nGuy!"
        private const string PrologueRainData = "Sfx/Retail/Prologue704RainLoop";
        private AudioSource _prologueRainIntro, _prologueRainLoop;
        private bool _prologueRainOn;
        private AudioSource _prologueEffects;
        private (Prologue Phase, int Page) _prologueAudioCue = (Prologue.Off, -1);
        private float _wreathCryStarted = -1f;
        private bool _wreathTurnedAway;

        private AudioClip PrologueSceneSound(int id) => AssetMode.Load<AudioClip>($"Sfx/Retail/Prologue{id:X3}");

        /// <summary>Called whenever the prologue phase or its current page changes.</summary>
        private void UpdatePrologueAudio()
        {
            var cue = (_prologue, _prologueLine);
            if (cue == _prologueAudioCue) return;
            _prologueAudioCue = cue;

            if (_prologue is Prologue.Birth or Prologue.Childhood)
            {
                if (_playingMusicCue != PrologueFatherMusicCue) PlayAreaMusic(PrologueFatherMusicCue);
            }
            else if (_playingMusicCue == PrologueFatherMusicCue) ReleaseAreaMusic();

            bool rainBed = _prologue == Prologue.ReturnInRain && _prologueLine < RainFamiliarArrival;
            SetPrologueRainBed(rainBed);

            if (_prologue == Prologue.Rain && _prologueLine == RainNecklacePage) PlayPrologueSound(0x705);
            if (_prologue == Prologue.ReturnInRain)
            {
                if (_prologueLine == RainDoorReaction) StartCoroutine(PlayPrologueKnocks());
                if (_prologueLine == RainFamiliarArrival) { PlayPrologueSound(0x701); PlayPrologueSound(0x706); }
                if (_prologueLine == WreathCryPage) { _wreathCryStarted = Time.unscaledTime; _wreathTurnedAway = false; }
            }
            if (_prologue is Prologue.Off or Prologue.Wake or Prologue.Blessing) SetPrologueRainBed(false);
        }

        private void PlayPrologueSound(int id, float volume = 1f)
        {
            var clip = PrologueSceneSound(id);
            if (clip) PlayPrologueClip(clip, volume);
        }

        private void PlayPrologueClip(AudioClip clip, float gain)
        {
            if (!Application.isPlaying || _sfxVolume <= 0f) return;
            if (!_prologueEffects)
            {
                _prologueEffects = gameObject.AddComponent<AudioSource>();
                _prologueEffects.playOnAwake = false;
            }
            _prologueEffects.volume = _sfxVolume;
            _prologueEffects.PlayOneShot(clip, gain);
        }

        private void ReleasePrologueAudio()
        {
            SetPrologueRainBed(false);
            ReleaseRainSource(ref _prologueRainIntro);
            ReleaseRainSource(ref _prologueRainLoop);
            if (_prologueEffects)
            {
                _prologueEffects.Stop();
                Destroy(_prologueEffects);
                _prologueEffects = null;
            }
            _prologueBabyCry = null;
        }

        private void ReleaseRainSource(ref AudioSource source)
        {
            if (!source) return;
            var clip = source.clip;
            source.clip = null;
            Destroy(source);
            if (clip) Destroy(clip);
            source = null;
        }

        private System.Collections.IEnumerator PlayPrologueKnocks()
        {
            // 1E 02 07 54 0A 55 / 1E 02 07 54 3C 55 / 1E 02 07 54 0A 55 / 1E 02 07 54 1E 55 (waits in 30 Hz ticks).
            foreach (int wait in new[] { 10, 60, 10, 30 })
            {
                if (_prologue != Prologue.ReturnInRain) yield break;
                PlayPrologueSound(0x702);
                yield return new WaitForSecondsRealtime(wait / 30f);
            }
        }

        private void SetPrologueRainBed(bool on)
        {
            if (on == _prologueRainOn) return;
            if (!on)
            {
                _prologueRainOn = false;
                _prologueRainIntro.Stop();
                _prologueRainLoop.Stop(); // also cancels a loop that is still only scheduled
                return;
            }
            if (!_prologueRainLoop && !CreatePrologueRainBed()) return;
            _prologueRainOn = true;
            double start = AudioSettings.dspTime + 0.05;
            var intro = _prologueRainIntro.clip;
            _prologueRainIntro.PlayScheduled(start);
            _prologueRainLoop.PlayScheduled(start + (double)intro.samples / intro.frequency);
        }

        /// <summary>Data: int32 sample rate, int32 loop start, int16 mono samples (intro followed by the loop).</summary>
        private bool CreatePrologueRainBed()
        {
            var data = AssetMode.Load<TextAsset>(PrologueRainData);
            if (!data) return false;
            byte[] bytes = data.bytes;
            int rate = System.BitConverter.ToInt32(bytes, 0);
            int loopStart = System.BitConverter.ToInt32(bytes, 4);
            int count = (bytes.Length - 8) / 2;
            _prologueRainIntro = CreatePrologueRainSource("Prologue rain intro", bytes, rate, 0, loopStart, false);
            _prologueRainLoop = CreatePrologueRainSource("Prologue rain loop", bytes, rate, loopStart, count - loopStart, true);
            return true;
        }

        private AudioSource CreatePrologueRainSource(string clipName, byte[] bytes, int rate, int first, int length, bool loop)
        {
            var samples = new float[length];
            for (int i = 0; i < length; i++)
                samples[i] = System.BitConverter.ToInt16(bytes, 8 + (first + i) * 2) / 32768f;
            var clip = AudioClip.Create(clipName, length, 1, rate, false);
            clip.SetData(samples, 0);
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0f;
            source.volume = 0.45f;
            source.clip = clip;
            return source;
        }

        /// <summary>
        /// Characters of Wreath's cry to show: "Aaaa, ......" slowly, a pause while she turns away, then "Guy!".
        /// Returns -1 when the current page is not the cry.
        /// </summary>
        private int WreathCryVisibleCharacters(string body)
        {
            if (_prologue != Prologue.ReturnInRain || _prologueLine != WreathCryPage || _wreathCryStarted < 0f) return -1;
            const float charsPerSecond = 7f, turnPause = 1.1f;
            int split = body.IndexOf('\n');
            if (split < 0) split = body.Length;
            float elapsed = Time.unscaledTime - _wreathCryStarted;
            float firstPart = split / charsPerSecond;
            if (elapsed < firstPart) return Mathf.FloorToInt(elapsed * charsPerSecond);
            if (!_wreathTurnedAway && elapsed >= firstPart + 0.3f) TurnWreathAway();
            if (elapsed < firstPart + turnPause) return split;
            int shown = split + Mathf.FloorToInt((elapsed - firstPart - turnPause) * charsPerSecond);
            if (shown >= body.Length && _wreathCryStarted > 0f)
            {
                PlayPrologueSound(0x703);
                PlayPrologueSound(0x704);
                _wreathCryStarted = 0f; // sounds once; stay fully shown
                return body.Length;
            }
            return Mathf.Min(shown, body.Length);
        }

        private void TurnWreathAway()
        {
            _wreathTurnedAway = true;
            var wreath = _townPeople.Find(person => person && person.npcId == "wreath");
            if (!wreath || !_gameCamera) return;
            Vector3 away = _gameCamera.transform.forward;
            away.y = 0f;
            if (away.sqrMagnitude < 0.0001f) return;
            wreath.transform.rotation = Quaternion.LookRotation(away);
            wreath.GetComponent<ActorLocomotionView>()?.Present(away, 0f, false);
        }
    }
}
