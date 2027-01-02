using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Video;
using AzureDreams.Core;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        private enum Prologue { Off, Angel, Name, Confirm, Farewell, BirthFilm, Birth, Childhood, StormFilm, Rain, TowerFilm, ReturnInRain, TimeSkipFilm, Wake, Blessing, Transition }

        private static readonly string[] PrologueFilms = { "JO001_WS.mp4", "JO002_WS.mp4", "JO003_WS.mp4", "LOP2_WS.mp4" };
        private Texture2D _prologueAngel;
        private AudioClip _prologueBabyCry;
        private float _prologueAngelStarted;
        private Texture2D _prologueClouds;
        private Texture2D _prologueSky;
        private RenderTexture _prologueAngelSoftAura;
        private Texture2D _prologueAngelSoftAuraSource;
        private Material _prologueAngelAuraMaterial;
        [System.Serializable]
        private sealed class OpeningAngelAlignment
        {
            public int atlasWidth, atlasHeight;
            public float[] xOffsets;
        }
        private OpeningAngelAlignment _prologueAngelAlignment;
        private bool _prologueAngelAlignmentLoaded;
        private GUIStyle _prologueNameInputStyle;
        private GUIStyle _prologueNameConfirmStyle;
        private readonly GUIContent _prologueConfirmContent = new();
        private const string AngelMusicCue = "AngelSong";
        [SerializeField] private GameObject _prologuePriest;

        private const string HeroNameKey = "opening.hero_name";
        private const string DefaultHeroName = "Koh";
        private const int AngelNameLine = 2;
        private const int BrokenAmuletLine = 6;
        private const string HeroNameControl = "PrologueHeroName";
        private static string HeroName => ShownHeroName(TownSaveVariables.GetString(HeroNameKey, DefaultHeroName));
        /// <summary>The default name is written as in the Japanese game (柯 in Chinese, Ко in Russian); a name the player typed never changes.</summary>
        private static string ShownHeroName(string name) => name != DefaultHeroName ? name
            : GameLanguage.IsJapanese ? "コウ" : GameLanguage.IsChinese ? "柯" : GameLanguage.IsRussian ? "Ко" : name;
        private static string ResolveHeroName(string line) =>
            (line ?? string.Empty).Replace("{name}", HeroName);

        private Prologue _prologue;
        private int _prologueLine;
        private string _prologueName = DefaultHeroName;
        private bool _focusPrologueName;
        private bool EditingPrologueName => _prologue == Prologue.Name ||
            (_prologue == Prologue.Angel && _prologueLine == AngelNameLine);
        private bool _prologueSkipNeedsRelease;
        private float _prologueHold;
        private float _prologueBlack;
        private float _prologueStarted;
        private VideoPlayer _prologuePlayer;
        // Keep prologue movies in an explicit render target.  Letting the platform
        // choose its presentation surface can leave a stale native overlay behind
        // while IMGUI is also drawing VideoPlayer.texture.
        private RenderTexture _prologueFilmTexture;
        private Coroutine _prologueRoutine;
        private GameObject _prologueCast;
        private SpriteRenderer _prologueAunt;
        private SpriteRenderer _prologueGrandpa;
        private bool _prologueWorldReady;
        private bool _prologueHomeLoaded;
        private int _prologueChoice;
        private Vector3 _prologueStanding;
        private bool _jordaImpactPlaying;
        private float _jordaImpactStarted;
        private Texture2D _jordaImpactStar;

        private static readonly (string Speaker, string En, string Pt)[] AngelLines =
        {
            ("Angel", "Oh, you're awake.", "Ah, você acordou."),
            ("Angel", "You are about to be reborn.", "Você está prestes a renascer."),
            ("Angel", "All you can decide on is your name.", "Você só pode escolher o seu nome."),
            ("Angel", "What star you will be born under can only be determined by God.", "Só Deus pode decidir sob qual estrela você vai nascer."),
            ("Angel", "Please hurry up and decide. I want to finish my job and take a nap.", "Por favor, decida logo. Quero terminar meu trabalho e tirar uma soneca.")
        };

        private static readonly (string Speaker, string En, string Pt)[] FarewellLines =
        {
            ("Angel", "All right, {name}! Your new life is about to begin!", "Tudo certo, {name}! Sua nova vida está prestes a começar!"),
            ("Angel", "Your own life. Your own story.", "Sua própria vida. Sua própria história."),
            ("Angel", "Make sure you're positive, make every effort, and live life happily and joyfully to the fullest.", "Mantenha o otimismo, dê o seu melhor e aproveite a vida com alegria."),
            ("Angel", "Or else!", "É bom mesmo!"),
            ("Angel", "On your way! Enjoy!", "Pode ir! Divirta-se!")
        };

        private const int BirthDefaultNameSuggestion = 3;
        private const int BirthChosenNameSuggestion = 5;
        private static readonly (string Speaker, string En, string Pt)[] BirthLines =
        {
            ("", "Whaaaa, whaaaa.", "Uááá, uááá."),
            ("Guy", "Wreath! You did well! He’s a boy!\nHa ha, he looks just like me.",
                "Wreath! Você foi muito bem! É um menino!\nHa, ha! Ele é a minha cara."),
            ("Wreath", "Have you thought of a name?", "Você já pensou em um nome?"),
            ("Guy", "Let’s see...\nHow does Koh sound?", "Deixe-me pensar...\nQue tal Koh?"),
            ("Wreath", "Koh... no.\nI feel there is a name that better fits him.", "Koh... não.\nSinto que outro nome combina melhor com ele."),
            ("Guy", "I’ve got it!\n{name}! How’s that!?", "Já sei!\n{name}! O que acha?!"),
            ("Wreath", "That’s good! His name is {name}.\nIt’s as if God had already picked that name for him a long time ago!",
                "Que bom! O nome dele é {name}.\nÉ como se Deus já tivesse escolhido esse nome para ele há muito tempo!")
        };

        private static readonly (string Speaker, string En, string Pt)[] ChildhoodLines =
        {
            ("Nico", "{name}'s Dad!", "Pai do {name}!"),
            ("Guy", "Yeah, what’s the matter Nico?", "Sim, o que foi, Nico?"),
            ("Nico", "Sob!\n{name} is teasing me.", "Snif!\nO {name} está me provocando."),
            ("Guy", "Listen, {name}.\nA man must take good care of women.",
                "Escute, {name}.\nUm homem deve tratar bem as mulheres.")
        };

        // TOWN.BIN 0x427B17–0x427CA2.
        private const int AuntNoticesNecklace = 5;
        private static readonly (string Speaker, string En, string Pt)[] RainLines =
        {
            ("Aunt", "I wonder if Guy made it to the top level?", "Será que Guy chegou ao último andar?"),
            ("Wreath", "What?\nOh... yes.", "O quê?\nAh... sim."),
            ("Aunt", "Guy’s the only one that could possibly make it to the top.", "Guy é o único que conseguiria chegar ao topo."),
            ("Wreath", "Guy...", "Guy..."),
            ("Wreath", "Huh!?", "Hã!?"),
            ("Aunt", "What’s the matter?", "O que houve?"),
            ("Wreath", "My necklace...\nit broke...", "Meu colar...\nele quebrou...")
        };

        // TOWN.BIN 0x427CDC–0x4283EF.
        private const int AuntAnswersGrandpa = 4;
        private const int RainDoorReaction = 6;
        private const int RainFamiliarArrival = 7;
        private const int AuntAfterGuysReturn = 12;
        private static readonly (string Speaker, string En, string Pt)[] ReturnInRainLines =
        {
            ("Grandpa", "It’s been decades since it rained like this\nin this desert city of Monsbaiya", "Faz décadas que não chove assim\nem Monsbaiya, esta cidade no deserto"),
            ("Grandpa", "......", "......"),
            ("Grandpa", "Wreath is one tough woman.", "Wreath é uma mulher muito forte."),
            ("Grandpa", "She must be worried sick about those strange occurrences the day before yesterday,\nat that ancient tower Guy went to.", "Ela deve estar morrendo de preocupação com as coisas estranhas que aconteceram anteontem,\nnaquela torre antiga para onde Guy foi."),
            ("Aunt", "Don’t be silly, Grandpa.\nWreath is a woman, after all!", "Não diga bobagem, vovô.\nWreath é uma mulher, afinal!"),
            ("Aunt", "Can’t you see that she is worried out of her mind about her husband, that it’s just enough to keep those tears back!?", "Não vê que ela está tão preocupada com o marido que mal consegue conter as lágrimas!?"),
            ("Wreath", "A...\nGuy?", "A...\nGuy?"),
            ("Wreath", "......!", "......!"),
            ("Aunt", "... you’re...", "... você é..."),
            ("Grandpa", "It’s Guy’s Familiar!\nHe’s got Guy’s [Monster Tamer’s Collar] on him!", "É o familiar de Guy!\nEle está com o [Colar de Domador de Monstros] de Guy!"),
            ("Grandpa", "Why is a familiar with Guy’s collar here with no sign of Guy!", "Por que um familiar está aqui com o colar de Guy, sem nenhum sinal dele!"),
            ("Wreath", "Aaaa, ......\nGuy!", "Aaah, ......\nGuy!")
            // The scene ends on Wreath's cry ("Aaaa, ......" / "Guy!") and her turning away (user request): the original
            // goes on with the Aunt/Wreath exchange (TOWN.BIN, end of 0x427CDC–0x4283EF), left out here.
        };

        // TOWN.BIN 0x412CE9–0x412F1C.
        private const int WakeGreeting = 4;
        private const int WakeTomboyReply = 5;
        private static readonly (string Speaker, string En, string Pt)[] WakeLines =
        {
            ("Nico", "Get up!", "Levante!"),
            ("", "Pow!", "Paf!"),
            ("Nico", "Today is your fifteenth birthday.", "Hoje é seu aniversário de quinze anos."),
            ("Nico", "It’s the day you’ve become an adult!", "É o dia em que você vira adulto!"),
            ("Weedy", "Yup!", "Isso!"),
            ("Nico", "I can’t help my tomboy attitude, so there!", "É meu jeito de moleca, e pronto!"),
            ("Nico", "The priest is already here!", "O padre já chegou!"),
            ("Nico", "Get up and greet him, hurry!", "Levante e vá cumprimentá-lo, depressa!"),
            ("Weedy", "Yup!", "Isso!")
        };

        private (string Speaker, string En, string Pt)[] PrologueLines => _prologue switch
        {
            Prologue.Angel => AngelLines,
            Prologue.Farewell => FarewellLines,
            Prologue.Birth => BirthLines,
            Prologue.Childhood => ChildhoodLines,
            Prologue.Rain => RainLines,
            Prologue.ReturnInRain => ReturnInRainLines,
            Prologue.Wake => WakeLines,
            _ => null
        };

        private static bool IsAngelPhase(Prologue phase) =>
            phase is >= Prologue.Angel and <= Prologue.Farewell;

        private void SetPrologue(Prologue phase)
        {
            _dialogueTextScroll = Vector2.zero;
            if (IsAngelPhase(_prologue) && !IsAngelPhase(phase)) ReleaseAngelPresentation();
            StopPrologueAct();
            _rainCameraZ = RainCameraDepth;
            _prologue = phase;
            _focusPrologueName = phase == Prologue.Name;
            _prologueLine = 0;
            _prologueChoice = 0;
            _prologueStarted = Time.unscaledTime;
            if (phase is Prologue.Wake or Prologue.Blessing) StartFirstFloorPreload();
            if (phase == Prologue.Birth)
            {
                if (!_prologueBabyCry) _prologueBabyCry = AssetMode.Load<AudioClip>("Sfx/Prologue/BabyCry");
                if (_prologueBabyCry) PlayPrologueClip(_prologueBabyCry, 0.85f);
            }
            if (phase is Prologue.Rain or Prologue.ReturnInRain)
            {
                PresentRainCast();
                UpdateCameraFollow(snap: true);
            }
            if (phase == Prologue.Blessing)
            {
                _blessingRepeatingBasics = _blessingRepeatingSecrets = false;
                _blessingPitaReceiptShown = false;
            }
        }

        private void StartPrologue()
        {
            _prologueWorldReady = false;
            _prologueHomeLoaded = false;
            _prologueName = DefaultHeroName;
            _prologueSkipNeedsRelease = false;
            _prologueHold = 0f;
            _prologueBlack = 0f;
            // Textura grande (sprite sheet da animacao de voo) agora vem de StreamingAssets - pode nao
            // estar pronta neste frame; o timer so e sincronizado quando ela chega de verdade, em
            // DrawPrologueAngel (senao a animacao perderia os primeiros quadros do voo).
            if (!_prologueAngel) _prologueAngel = StreamMediaTexture("Title/AngelOpeningFrames", FilterMode.Point, TextureWrapMode.Clamp);
            _prologueAngelStarted = Time.unscaledTime;
            SetPrologue(Prologue.Angel);
            PlayAreaMusic(AngelMusicCue);
            StartProloguePreload();
        }

        private void ReleaseAngelPresentation()
        {
            if (_playingMusicCue == AngelMusicCue) ReleaseAreaMusic();
            if (_prologueClouds) Destroy(_prologueClouds);
            _prologueClouds = null;
            if (_prologueSky) Destroy(_prologueSky);
            _prologueSky = null;
            ReleasePrologueAngelAura();
            _prologueAngel = null;
            ReleaseStreamedTexture("Title/AngelOpeningFrames");
        }

        private IEnumerator PlayPrologueFilm(int index, Prologue next)
        {
            yield return null;
            if (index >= 0 && index < PrologueFilms.Length)
            {
                // A film phase owns exactly one player. Dispose any stale player
                // before preparing the next clip so two video layers cannot remain.
                ReleasePrologueFilm();
                bool finished = false;
                _prologueFilmSkipRequested = false;
                _prologuePlayer = gameObject.AddComponent<VideoPlayer>();
                _prologuePlayer.playOnAwake = false;
                _prologuePlayer.renderMode = VideoRenderMode.APIOnly;
                _prologuePlayer.source = VideoSource.Url;
                _prologuePlayer.url = StreamedMediaUrl("Prologue/" + PrologueFilms[index]);
                ConfigureCinematicAudio(_prologuePlayer);
                _prologuePlayer.loopPointReached += _ => finished = true;
                _prologuePlayer.errorReceived += (_, __) => finished = true;
                _prologuePlayer.Prepare();
                float deadline = Time.realtimeSinceStartup + 8f;
                while (!finished && !_prologueFilmSkipRequested && !_prologuePlayer.isPrepared && Time.realtimeSinceStartup < deadline) yield return null;
                if (!finished && !_prologueFilmSkipRequested && _prologuePlayer.isPrepared)
                {
                    ConfigurePrologueFilmTexture();
                    PlayCinematic(_prologuePlayer);
                    float duration = (float)_prologuePlayer.length;
                    deadline = Time.realtimeSinceStartup + (float.IsFinite(duration) && duration > 0f ? duration + 8f : 100f);
                    while (!finished && !_prologueFilmSkipRequested && Time.realtimeSinceStartup < deadline) yield return null;
                }
                ReleasePrologueFilm();
            }
            _prologueRoutine = null;
            switch (next)
            {
                case Prologue.Birth: BeginPrologueTransition(EnterPrologueHome()); break;
                case Prologue.Rain: BeginPrologueTransition(StagePrologueRain()); break;
                case Prologue.Wake: StagePrologueWake(); break;
                default: SetPrologue(next); break;
            }
        }

        private void ReleasePrologueFilm()
        {
            if (_prologuePlayer)
            {
                // Disabling the component takes down any native video surface in
                // this frame; Destroy alone is deferred until the end of it.
                _prologuePlayer.Stop();
                _prologuePlayer.targetTexture = null;
                _prologuePlayer.url = string.Empty;
                _prologuePlayer.enabled = false;
                Destroy(_prologuePlayer);
                _prologuePlayer = null;
            }
            if (_prologueFilmTexture)
            {
                _prologueFilmTexture.Release();
                Destroy(_prologueFilmTexture);
                _prologueFilmTexture = null;
            }
        }

        private void ConfigurePrologueFilmTexture()
        {
            if (!_prologuePlayer || _prologueFilmTexture) return;

            int width = Mathf.Max(1, (int)_prologuePlayer.width);
            int height = Mathf.Max(1, (int)_prologuePlayer.height);
            _prologueFilmTexture = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32)
            {
                name = "Prologue Film",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            _prologueFilmTexture.Create();
            _prologuePlayer.renderMode = VideoRenderMode.RenderTexture;
            _prologuePlayer.targetTexture = _prologueFilmTexture;
        }

        private bool HandlePrologueInput()
        {
            UpdatePrologueAudio();
            if (_prologue == Prologue.Off) return _prologueBlack > 0f;
            // The prologue normally consumes input before Settings in Update.
            // Keep the lesson paused for the entire frame, including the close key.
            if (_settingsOpen)
            {
                HandleSettingsInput();
                return true;
            }
            if (HandleNameKeyboard()) return true;
            // The prologue uses the same hold-to-skip control as dialogue:
            // Cancel (Q by default), rather than the map button.
            bool held = Application.isFocused && _cancel?.IsPressed() == true;
            if (!held)
            {
                _prologueHold = 0f;
                _prologueSkipNeedsRelease = false;
            }
            if (_prologue == Prologue.Transition || _prologueBlack > 0f) return true;
            if (held && !_prologueSkipNeedsRelease)
            {
                _prologueHold += Time.unscaledDeltaTime;
                if (_prologueHold >= KewneSkipHoldSeconds) SkipPrologue();
                return true;
            }
            var keys = Keyboard.current;
            if (PrologueChoices().First != null &&
                (MenuDirectionPressed(3) || MenuDirectionPressed(4) ||
                 MenuDirectionPressed(1) || MenuDirectionPressed(2)))
                _prologueChoice = 1 - _prologueChoice;
            bool enter = keys != null && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame);
            if (enter || ((!EditingPrologueName || _usingGamepad) && ConfirmPressed))
                AdvancePrologue();
            return true;
        }

        private void SkipPrologue()
        {
            _prologueSkipNeedsRelease = true;
            _prologueHold = 0f;
            if (_prologueRoutine != null) StopCoroutine(_prologueRoutine);
            _prologueRoutine = null;
            ReleasePrologueFilm();
            if (_prologue <= Prologue.Farewell)
            {
                _prologueName = DefaultHeroName;
                BeginPrologueTransition(EnterPrologueHome());
            }
            else if (_prologue == Prologue.Blessing)
                BeginPrologueTransition(FinishPrologue());
            else
                BeginPrologueTransition(WakeFromPrologueBed(false));
        }

        private (string First, string Second) PrologueChoices()
        {
            if (_prologue == Prologue.Confirm) return (T("Yes", "Sim"), T("No", "Não"));
            if (_prologue == Prologue.Wake && _prologueLine == WakeGreeting)
                return (T("Good Morning. Nico.", "Bom dia, Nico."), T("Can’t you be bit more gentle?", "Não dá para ter um pouco mais de cuidado?"));
            if (_prologue == Prologue.Blessing) return BlessingHasMoreParts ? default : BlessingChoices();
            return default;
        }

        private void AdvancePrologue()
        {
            if (_settingsOpen) return;
            if (_prologueHold > 0f || _prologueBlack > 0f || _prologueActing) return;
            _dialogueTextScroll = Vector2.zero;
            if (EditingPrologueName)
                _prologueName = string.IsNullOrWhiteSpace(_prologueName) ? DefaultHeroName : _prologueName.Trim();
            if (_prologue == Prologue.Confirm && _prologueChoice == 1)
            {
                SetPrologue(Prologue.Name);
                return;
            }
            if (_prologue == Prologue.Wake && _prologueLine == WakeGreeting && _prologueChoice == 0)
            {
                _prologueLine = WakeTomboyReply + 1;
                return;
            }
            if (_jordaImpactPlaying) return;
            bool blessing = _prologue == Prologue.Blessing;
            if (blessing && (NextBlessingPart() || TryBranchBlessing())) return;
            int lineCount = blessing ? BlessingPages.Length : PrologueLines?.Length ?? 0;
            if (_prologueLine + 1 < lineCount)
            {
                _prologueLine++;
                if (_prologue == Prologue.Birth && _prologueLine == BirthDefaultNameSuggestion &&
                    string.Equals(_prologueName?.Trim(), DefaultHeroName, System.StringComparison.OrdinalIgnoreCase))
                    _prologueLine = BirthChosenNameSuggestion;
                if (blessing)
                {
                    if (CurrentBlessingCue == BlessingCue.Impact) StartCoroutine(PlayJordaImpact());
                    if (CurrentBlessingCue == BlessingCue.PitaReceipt) _blessingPitaReceiptShown = true;
                }
                _focusPrologueName = EditingPrologueName;
                _prologueChoice = 0;
                if (_prologue is Prologue.Rain or Prologue.ReturnInRain)
                    PresentRainCast();
                if (_prologue == Prologue.Childhood && _prologueLine == ChildhoodGuyAnswers)
                    BeginPrologueAct(PrologueGuyAnswersNico());
                if (_prologue == Prologue.Childhood && _prologueLine == ChildhoodGuyScolds)
                    BeginPrologueAct(PrologueGuyConfrontsKoh());
                if (_prologue == Prologue.Wake && _prologueLine == 1)
                    BeginPrologueTransition(WakeFromPrologueBed(true, continueWakeDialogue: true), fade: false);
                // Koh jumps out of bed right after Nico's "Get up and greet him" line (Weedy's "Yup!" follows).
                if (_prologue == Prologue.Wake && _prologueLine == WakeLines.Length - 1 && _wakingInBed)
                    BeginPrologueTransition(WakeFromPrologueBed(true, resumeLine: _prologueLine), fade: false);
                return;
            }

            switch (_prologue)
            {
                case Prologue.Angel:
                case Prologue.Name: SetPrologue(Prologue.Confirm); break;
                case Prologue.Confirm: SetPrologue(Prologue.Farewell); break;
                case Prologue.Farewell: StartPrologueFilm(Prologue.BirthFilm, 0, Prologue.Birth); break;
                case Prologue.Birth: BeginPrologueTransition(StagePrologueChildhood()); break;
                case Prologue.Childhood: StartPrologueFilm(Prologue.StormFilm, 1, Prologue.Rain); break;
                case Prologue.Rain: StartPrologueFilm(Prologue.TowerFilm, 2, Prologue.ReturnInRain); break;
                case Prologue.ReturnInRain: StartPrologueFilm(Prologue.TimeSkipFilm, 3, Prologue.Wake); break;
                case Prologue.Wake: BeginPrologueTransition(WakeFromPrologueBed(true), fade: false); break;
                case Prologue.Blessing: BeginPrologueTransition(FinishPrologue()); break;
            }
        }

        private void StartPrologueFilm(Prologue phase, int index, Prologue next)
        {
            if (_prologueRoutine != null || _prologue == phase) return;
            if (phase == Prologue.BirthFilm && AssetMode.IsReimagined && StreamedTextures.Async)
                StreamedTextures.Get(PrologueGuyArt);
            SetPrologue(phase);
            _prologueRoutine = StartCoroutine(PlayPrologueFilm(index, next));
        }

        private void BeginPrologueTransition(IEnumerator transition, bool fade = true)
        {
            SetPrologue(Prologue.Transition);
            _prologueRoutine = StartCoroutine(PlayPrologueTransition(transition, fade));
        }

        private IEnumerator PlayPrologueTransition(IEnumerator transition, bool fade)
        {
            if (fade)
            {
                while (_prologueBlack < 1f)
                {
                    _prologueBlack = Mathf.MoveTowards(_prologueBlack, 1f, Time.unscaledDeltaTime * 4f);
                    yield return null;
                }
            }
            yield return transition;
            while (_prologueBlack > 0f)
            {
                _prologueBlack = Mathf.MoveTowards(_prologueBlack, 0f, Time.unscaledDeltaTime * 4f);
                yield return null;
            }
            _prologueRoutine = null;
        }

        private IEnumerator EnterPrologueHome()
        {
            // Also request the field sprite when the first film was skipped.
            bool waitForGuyArt = AssetMode.IsReimagined && StreamedTextures.Async && StreamedTextures.Handles(PrologueGuyArt);
            if (waitForGuyArt) StreamedTextures.Get(PrologueGuyArt);
            if (!_prologueBabyCry) _prologueBabyCry = AssetMode.Load<AudioClip>("Sfx/Prologue/BabyCry");
            if (_prologueBabyCry) _prologueBabyCry.LoadAudioData();
            StreamPortrait(WreathBirthPortrait);
            StreamMediaSprite("Title/WreathResting", 96f);
            StreamMediaSprite("Title/Newborn", 96f);
            foreach (string actor in new[] { "Aunt", "Grandpa" })
                foreach (string direction in new[] { "Front", "Side" })
                    StreamMediaSprite($"Title/RainCast/{actor}{direction}", 48f);
            yield return LoadPrologueBedroom();
            double deadline = Time.realtimeSinceStartupAsDouble + StreamedRevealGraceSeconds;
            while (_prologueHomeLoaded && Time.realtimeSinceStartupAsDouble < deadline &&
                   (!StreamMediaSprite("Title/WreathResting", 96f) || !StreamMediaSprite("Title/Newborn", 96f) ||
                    !StreamPortrait(WreathBirthPortrait) ||
                    (_prologueBabyCry && _prologueBabyCry.loadState == AudioDataLoadState.Loading) ||
                    (waitForGuyArt && !StreamedTextures.IsLoaded(PrologueGuyArt) &&
                     !StreamedTextures.HasTerminalFailure(PrologueGuyArt))))
                yield return null;
            if (_prologueHomeLoaded)
            {
                _prologueStanding = _player.transform.position;
                _player.SetActive(false);
                SetPrologueResidentVisible("wreath", false);
                SetPrologueResidentVisible("weedy", false);
                ClearPrologueCast();
                Vector3 bed = CellPosition(HomeLayoutCell(HouseIndex, WakeUpBeds[HouseIndex]));
                _player.transform.position = bed;
                // Stand at the upper outer corner, facing down towards Wreath.
                // Keep the upright sprite behind the far edge of the mattress, including its depth lead.
                var birthGuy = PlacePrologueActor("guy", bed + Vector3.left * 1.05f + Vector3.back * 1.15f);
                PresentPrologueActor(birthGuy, Vector3.forward, 0f, false);
                Vector3 mattress = bed + Vector3.up * MattressHeight;
                PlaceBirthSprite("WreathResting", mattress + Vector3.forward * 0.18f);
                PlaceBirthSprite("Newborn", mattress + Vector3.right * 0.34f + Vector3.back * 0.24f);
                UpdateCameraFollow(snap: true);
            }
            SetPrologue(Prologue.Birth);
        }

        private void PlaceBirthSprite(string name, Vector3 position)
        {
            // WreathResting e Newborn usam spritePixelsToUnits: 96 no importer original (conferido
            // nos .meta antes de mover os arquivos) - precisa bater aqui ou a escala em cena fica errada.
            var sprite = StreamMediaSprite("Title/" + name, 96f);
            if (!sprite) return;
            var pose = new GameObject(name);
            pose.transform.SetParent(_prologueCast.transform, false);
            pose.transform.position = position;
            pose.AddComponent<Rendering.CameraFacingSprite>();
            var renderer = pose.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            pose.transform.position += Vector3.up * sprite.bounds.extents.y;
            if (name == "WreathResting") PlaceBirthBlanket(pose.transform, renderer);
        }

        private static void PlaceBirthBlanket(Transform mother, SpriteRenderer motherRenderer)
        {
            var quilt = AssetMode.Load<Sprite>("Town/Prologue/BirthBlanket");
            if (!quilt) return;
            var cover = new GameObject("Original bed blanket");
            cover.transform.SetParent(mother, false);
            // Same billboard as Wreath: cover the chest-to-feet pixels, leaving her face visible.
            cover.transform.localPosition = new Vector3(16f / 96f, -1f / 96f, -.01f);
            cover.transform.localScale = new Vector3(1.4f, 1f, 1f);
            var renderer = cover.AddComponent<SpriteRenderer>();
            renderer.sprite = quilt;
            renderer.sharedMaterial = motherRenderer.sharedMaterial;
            renderer.sortingLayerID = motherRenderer.sortingLayerID;
            renderer.sortingOrder = motherRenderer.sortingOrder + 1;
        }

        private void ClearPrologueCast()
        {
            DestroyPrologueCast();
            _prologueCast = new GameObject("Prologue cast");
            _prologueCast.transform.SetParent(transform, false);
        }

        private void DestroyPrologueCast()
        {
            if (_prologueCast) { _prologueCast.SetActive(false); Destroy(_prologueCast); }
            _prologueCast = null;
            _childhoodGuy = _childhoodGuyKneeling = _childhoodKoh = _childhoodNico = null;
            _prologueAunt = null;
            _prologueGrandpa = null;
        }

        private void SetPrologueResidentVisible(string id, bool visible)
        {
            var resident = _townPeople.Find(person => person && person.npcId == id);
            if (resident) resident.gameObject.SetActive(visible);
        }

        private GameObject PlacePrologueActor(string id, Vector3 point)
        {
            var prefab = id == "jorda" && _prologuePriest ? _prologuePriest : FindStoryResidentPrefab(id);
            if (!prefab) return null;
            var actor = Instantiate(prefab, new Vector3(point.x, TownTerrainHeight(point), point.z), Quaternion.identity, _prologueCast.transform);
            // Scripted cast bypasses SpawnActor, which normally installs upright billboard depth.
            // Without it a camera-facing head can intersect the house behind the actor's feet.
            if (!actor.TryGetComponent<Rendering.ActorSpriteDepth>(out var depth))
                depth = actor.AddComponent<Rendering.ActorSpriteDepth>();
            depth.SetInterior(_interior);
            // Jorda's dedicated prologue prefab bypasses the normal town bank route.
            // HD bank yoda retains F_act_yoda's native tables (TOWN.BIN0x47ea8).
            if ((id == "jorda" || id == "nico") && AssetMode.IsReimagined) RetailResidentBanks.Apply(actor, id);
            foreach (var collider in actor.GetComponentsInChildren<Collider>()) collider.enabled = false;
            if (id == "guy")
            {
                RetailResidentBanks.Apply(actor, id);
                var cam = _gameCamera ? _gameCamera : Rendering.ActorVisualBudget.Camera;
                var right = cam ? cam.transform.right : Vector3.right;
                var retail = actor.GetComponent<RetailTownResidentSpriteView>();
                retail?.Present(right, false);
                var facing = actor.GetComponentInChildren<Rendering.CameraFacingSprite>(true);
                if (facing) facing.FaceMonster(right);
            }
            if (id is "youngkoh" or "youngnico")
            {
                var adult = _player ? _player.GetComponentInChildren<SpriteRenderer>(true) : null;
                var child = actor.GetComponentInChildren<SpriteRenderer>();
                var retailChild = actor.GetComponent<RetailTownResidentSpriteView>();
                float childHeight = retailChild ? retailChild.VisibleBodyHeight() : child ? child.bounds.size.y : 0f;
                if (adult && adult.sprite && child && child.sprite && childHeight > 0f)
                    actor.transform.localScale *= adult.bounds.size.y * 0.5f / childHeight;
                else actor.transform.localScale *= 0.5f;
            }
            return actor;
        }

        private IEnumerator StagePrologueChildhood()
        {
            ClearPrologueCast();
            if (_prologueHomeLoaded) yield return LeaveInterior();
            _prologueHomeLoaded = false;
            Vector3 home = HomeReturnPosition();
            _player.transform.position = home;
            _player.SetActive(false);
            StageChildhoodCast(home);
            GuyDialoguePortrait(GuyKneelingPortrait);
            SetPrologue(Prologue.Childhood);
            UpdateCameraFollow(snap: true);
            BeginPrologueAct(PrologueChildrenArrive());
        }

        private Vector3 PrologueScreenRight() => Quaternion.Euler(0f, CameraYaw(), 0f) * Vector3.right;

        private IEnumerator LoadPrologueBedroom()
        {
            if (_prologueHomeLoaded) yield break;
            if (!_prologueWorldReady)
            {
                TownSaveVariables.SetString(HeroNameKey, _prologueName);
                StartPlayableGame();
                _prologueWorldReady = true;
            }
            yield return LoadInterior(CurrentHomeScene(), HomeReturnPosition());
            _prologueHomeLoaded = _interior && HouseIndex >= 0;
            if (_prologueHomeLoaded) _prologueStanding = _player.transform.position;
        }

        private IEnumerator StagePrologueRain()
        {
            yield return LoadPrologueBedroom();
            ClearPrologueCast();
            if (_prologueHomeLoaded)
            {
                _player.SetActive(false);
                SetPrologueResidentVisible("weedy", false);
            }
            FindDialoguePortrait("Aunt");
            FindDialoguePortrait("Grandpa");
            StreamPortrait(WreathPregnantPortrait);
            StreamPortrait(WreathAmuletPortrait);
            SetPrologue(Prologue.Rain);
        }

        private Vector3 RainCastPosition(float x, float z)
        {
            Vector3 point = HouseIndex == 0 ? HomeLayoutPoint(0, new Vector3(x, 0f, z)) :
                _prologueStanding + new Vector3(18.7f - x, 0f, z - 12f);
            point.y = TownTerrainHeight(point);
            return point;
        }

        private Vector3 FrameRainPrologue(Vector3 target) =>
            _prologueHomeLoaded && (_prologue is Prologue.Rain or Prologue.ReturnInRain)
                ? RainCastPosition(18.8f, _rainCameraZ)
                : target;

        private void PresentRainCast()
        {
            if (!_prologueHomeLoaded || !_prologueCast) return;
            int page = _prologueLine;
            if (_prologue == Prologue.Rain)
            {
                SetRainPose(ref _prologueAunt, "Aunt", page < AuntNoticesNecklace ? "Front" : "Side",
                    RainCastPosition(18.1f, 9.9f), 1.42f);
                SetRainPose(ref _prologueGrandpa, "Grandpa", "Front", RainCastPosition(17.25f, 10.55f), 1.25f);
                return;
            }

            if (page == 0)
            {
                var youngKoh = PlacePrologueActor("youngkoh", RainCastPosition(18.55f, 10.65f));
                youngKoh?.GetComponent<ActorLocomotionView>()?.Present(Vector3.back, 0f, false);
            }
            bool auntFacesWreath = page >= AuntAnswersGrandpa && (page < RainDoorReaction || page >= AuntAfterGuysReturn);
            SetRainPose(ref _prologueAunt, "Aunt", auntFacesWreath ? "Side" : "Front",
                RainCastPosition(17.9f, 11.5f), 1.42f);
            string grandpaPose = page == 0 ? "Side" : page < AuntAnswersGrandpa ? "Front" :
                page < RainDoorReaction ? "Side" : "Front";
            SetRainPose(ref _prologueGrandpa, "Grandpa", grandpaPose, RainCastPosition(20.75f, 12.8f),
                1.25f, flipX: page == 0);
            if (page == RainFamiliarArrival) BeginPrologueAct(PrologueFamiliarEntrance());
        }

        // Directional cels isolated from the PS1 prologue capture at 05:55–07:50.
        private void SetRainPose(ref SpriteRenderer actor, string name, string direction, Vector3 position,
            float height, bool flipX = false)
        {
            // Todo o elenco de RainCast usa spritePixelsToUnits: 48 no importer original.
            var sprite = StreamMediaSprite($"Title/RainCast/{name}{direction}", 48f);
            if (!sprite) return;
            if (!actor)
            {
                var view = new GameObject(name);
                view.transform.SetParent(_prologueCast.transform, false);
                view.AddComponent<Rendering.CameraFacingSprite>();
                actor = view.AddComponent<SpriteRenderer>();
            }
            actor.sprite = sprite;
            actor.flipX = flipX;
            actor.transform.position = position + Vector3.up * (height * 0.5f + 0.025f);
            actor.transform.localScale = Vector3.one * (height / sprite.bounds.size.y);
        }

        private void StagePrologueWake()
        {
            ClearPrologueCast();
            ReleaseEarlyPrologueAssets();
            if (_prologueHomeLoaded)
            {
                var bed = HomeLayoutCell(HouseIndex, WakeUpBeds[HouseIndex]);
                _playerCell = bed;
                _player.transform.position = CellPosition(bed) + Vector3.up * (MattressHeight + TownActorFootOffset);
                _player.SetActive(true);
                SetPrologueResidentVisible("wreath", true);
                SetPrologueResidentVisible("weedy", true);
                _townFacing = Vector2.right;
                if (_kohSprite) _kohSprite.SetFacing(_townFacing);
                SetKohInBed(true);
                // Nico arrives from the screen-right side of the bed, on the floor beside the mattress.
                var nicoSpot = CellPosition(bed) + PrologueScreenRight() * 2.2f + Vector3.back * 0.25f;
                var wakeNico = PlacePrologueActor("nico", nicoSpot);
                var nicoFacing = wakeNico ? wakeNico.GetComponentInChildren<Rendering.CameraFacingSprite>(true) : null;
                if (nicoFacing) nicoFacing.FaceMonster(-PrologueScreenRight());
                wakeNico?.GetComponent<RetailTownResidentSpriteView>()?.Present(-PrologueScreenRight(), false);
                UpdateCameraFollow(snap: true);
            }
            SetPrologue(Prologue.Wake);
        }

        private IEnumerator WakeFromPrologueBed(bool animate, bool continueWakeDialogue = false, int resumeLine = -1)
        {
            yield return LoadPrologueBedroom();
            if (_prologueHomeLoaded)
            {
                // Wake scene order: Nico hits Koh (continueWakeDialogue) and he stays lying in bed through the
                // birthday lines; he only jumps up after her last "Get up and greet him" line.
                if (animate && !continueWakeDialogue && !_wakingInBed)
                {
                    StagePrologueBlessing();
                    yield break;
                }
                if (!_wakingInBed) StagePrologueWake();
                SetPrologue(Prologue.Transition);
                var bed = HomeLayoutCell(HouseIndex, WakeUpBeds[HouseIndex]);
                var exit = FindWakeUpCell(bed, MattressHeight);
                var start = _player.transform.position;
                var end = exit.x >= 0 ? RetailTownActorPosition(CellPosition(exit), TownActorFootOffset) : _prologueStanding;
                var nico = animate && continueWakeDialogue && _prologueCast && _prologueCast.transform.childCount > 0
                    ? _prologueCast.transform.GetChild(0) : null;
                Vector3 nicoOrigin = nico ? nico.position : Vector3.zero;
                Vector3 strike = nicoOrigin;
                if (nico)
                {
                    // Nico's two-handed blow from her bank: action_07 raises both fists over her head and brings
                    // them down (4-tick frames); the impact lands on the last frames, then action_08 recovers.
                    var nicoView = nico.GetComponent<RetailTownResidentSpriteView>();
                    strike = Vector3.Lerp(nicoOrigin, start, 0.45f);
                    strike.y = nicoOrigin.y;
                    if (nicoView) nicoView.PlayClip("action_07");
                    const float windUp = 0.40f; // action_07 = 7 frames x 4 ticks; the fists land on the last frame
                    for (float t = 0f; t < windUp; t += Time.unscaledDeltaTime)
                    {
                        nico.position = Vector3.Lerp(nicoOrigin, strike, t / windUp);
                        yield return null;
                    }
                    nico.position = strike;
                }
                if (animate && continueWakeDialogue)
                {
                    PlayRetailSound(RetailSfx.Punch);
                    ShakeCamera(0.1f, 0.25f);
                    if (nico)
                    {
                        // Koh stays in bed while the blow lands and Nico pulls back; he only jumps up afterwards.
                        yield return new WaitForSecondsRealtime(0.2f);
                        var recover = nico ? nico.GetComponent<RetailTownResidentSpriteView>() : null;
                        if (recover) recover.PlayClip("action_08");
                        yield return new WaitForSecondsRealtime(0.3f);
                    }
                }
                if (continueWakeDialogue)
                {
                    // Blow landed: Nico steps back, Koh stays in bed while the dialogue continues.
                    if (nico)
                    {
                        const float backDuration = 0.25f;
                        for (float t = 0f; t < backDuration; t += Time.unscaledDeltaTime)
                        {
                            nico.position = Vector3.Lerp(strike, nicoOrigin, t / backDuration);
                            yield return null;
                        }
                        nico.position = nicoOrigin;
                    }
                    PlayAreaMusic("Town");
                    SetPrologue(Prologue.Wake);
                    _prologueLine = 1;
                    yield break;
                }
                SetKohInBed(false);
                if (animate)
                {
                    const float riseDuration = 0.35f;
                    for (float t = 0f; t < riseDuration; t += Time.unscaledDeltaTime)
                    {
                        float amount = t / riseDuration;
                        if (nico) nico.position = Vector3.Lerp(strike, nicoOrigin, amount);
                        _player.transform.position = Vector3.Lerp(start, end, amount) + Vector3.up * (0.3f * Mathf.Sin(amount * Mathf.PI));
                        yield return null;
                    }
                    if (nico) nico.position = nicoOrigin;
                }
                _player.transform.position = end;
                _playerCell = exit.x >= 0 ? exit : new Vector2Int(Mathf.RoundToInt(end.x), Mathf.RoundToInt(end.z));
                UpdateCameraFollow(snap: true);
            }
            PlayAreaMusic("Town");
            if (continueWakeDialogue || resumeLine >= 0)
            {
                SetPrologue(Prologue.Wake);
                _prologueLine = continueWakeDialogue ? 1 : resumeLine;
            }
            else StagePrologueBlessing();
        }

        private void StagePrologueBlessing()
        {
            if (_prologueHomeLoaded)
            {
                _player.transform.position = _prologueStanding;
                _playerCell = new Vector2Int(Mathf.RoundToInt(_prologueStanding.x), Mathf.RoundToInt(_prologueStanding.z));
                ClearPrologueCast();
                var jordaSpot = _prologueStanding - PrologueScreenRight() * 1.3f;
                var jorda = PlacePrologueActor("jorda", jordaSpot);
                if (jorda)
                {
                    // Jorda stands beside Koh (screen left) and looks at him.
                    var toKoh = (_prologueStanding - jorda.transform.position).normalized;
                    jorda.GetComponent<RetailTownResidentSpriteView>()?.Present(toKoh, false);
                    jorda.GetComponent<ActorLocomotionView>()?.Present(toKoh, 0f, false);
                    var jordaFacing = jorda.GetComponentInChildren<Rendering.CameraFacingSprite>(true);
                    if (jordaFacing) jordaFacing.FaceMonster(toKoh);
                }
                PlacePrologueActor("nico", jordaSpot - PrologueScreenRight() * 1.1f);
                var wreath = _townPeople.Find(person => person && person.npcId == "wreath");
                var weedy = _townPeople.Find(person => person && person.npcId == "weedy");
                if (wreath) wreath.transform.position = RetailTownActorPosition(_prologueStanding + PrologueScreenRight(), 0f);
                if (weedy) weedy.transform.position = RetailTownActorPosition(_prologueStanding + Vector3.forward + PrologueScreenRight(), 0f);
                UpdateCameraFollow(snap: true);
            }
            SetPrologue(Prologue.Blessing);
        }

        private IEnumerator PlayJordaImpact()
        {
            _jordaImpactPlaying = true;
            _jordaImpactStarted = Time.unscaledTime;
            PlayRetailSound(RetailSfx.Hit);
            if (_kohSprite) _kohSprite.PresentSleep(true);
            yield return new WaitForSecondsRealtime(0.5f);
            yield return new WaitForSecondsRealtime(2f);
            if (_kohSprite) _kohSprite.PresentSleep(false);
            _jordaImpactPlaying = false;
        }

        private IEnumerator FinishPrologue()
        {
            bool showedPitaReceipt = _prologue == Prologue.Blessing && _blessingPitaReceiptShown;
            DestroyPrologueCast();
            ReleaseEarlyPrologueAssets();
            _jordaImpactStar = null;
            ReleaseStreamedTexture("Title/JordaImpactStar");
            if (_prologueHomeLoaded) yield return LeaveInterior();
            _townInventory.AddDungeonItem(ItemSystem.CreateFloorItem(ItemSystem.Id.PitaFruit, ItemSystem.Kind.Fruit, 40));
            TownSaveVariables.SetBool(WreathFruitAvailable, false);
            PersistTownProgress();
            _message = showedPitaReceipt ? string.Empty : T("Pita Fruit obtained.", "Fruta Pita obtida.");
            SetPrologue(Prologue.Off);
            ReleasePrologueOnlyArt();
        }

        // Paintings and the monster that only the prologue shows (~25 MB). They stayed until something else needed
        // the room; the faces used every day at home and in the town (Wreath, Weedy, Nico, Jorda, the aunt) are kept.
        private static readonly string[] PrologueOnlyArt =
        {
            "Media/Reimagined/Portraits/Dialogue/Guy_", "Media/Reimagined/Portraits/Dialogue/Nico_variant7_",
            "Media/Reimagined/Portraits/Dialogue/Wreath_variant1_", "Media/Reimagined/Portraits/Dialogue/Wreath_variant2_"
        };

        private void ReleasePrologueOnlyArt()
        {
            var paths = new System.Collections.Generic.List<string>();
            foreach (string prefix in PrologueOnlyArt) StreamedTextures.CollectPaths(prefix, paths);
            foreach (string path in paths)
            {
                if (_portraitLeaseOwner) StreamedTextures.ReleaseOwnerPath(path, _portraitLeaseOwner);
                _hdPortraitUsed.Remove(path);
                StreamedTextures.ReleaseExclusive(path, pinnedToo: true);
            }
            foreach (string path in new[] { PrologueGuyArt, "Town/Residents/Retail/gy_kneel", "Town/Residents/Prologue/YoungNico",
                "Town/Residents/Prologue/YoungKoh", "Monsters/HD/Univern", "Monsters/HD/Univern_VariantMask" })
                StreamedTextures.ReleaseExclusive(path, pinnedToo: true);
        }

        private void ReleaseEarlyPrologueAssets()
        {
            ReleasePrologueFilm();
            ReleaseStreamedTexture("Title/WreathResting");
            ReleaseStreamedTexture("Title/Newborn");
            ReleaseStreamedTextureFolder("Title/RainCast/");
            ReleasePrologueAudio();
            AssetMode.ReleasePrologueResources();
            foreach (string path in new[] { PrologueGuyArt, "Town/Residents/Retail/gy_kneel",
                "Town/Residents/Prologue/YoungNico", "Town/Residents/Prologue/YoungKoh" })
                StreamedTextures.ReleaseExclusive(path);
        }

        private void DrawJordaImpactStars(float width, float height)
        {
            if (!_jordaImpactPlaying || !_player || Event.current.type != EventType.Repaint) return;
            if (!_jordaImpactStar) _jordaImpactStar = StreamMediaTexture("Title/JordaImpactStar", AssetMode.IsReimagined ? FilterMode.Bilinear : FilterMode.Point, TextureWrapMode.Clamp);
            var camera = _gameCamera ? _gameCamera : Camera.main;
            if (!_jordaImpactStar || !camera) return;
            Vector3 point = camera.WorldToScreenPoint(_player.transform.position + Vector3.up * 1.3f);
            if (point.z <= 0f) return;
            // Prologue UI uses scaled coordinates, while the projection is in screen pixels.
            float centerX = point.x * width / Screen.width;
            float centerY = height - point.y * height / Screen.height;
            float angle = (Time.unscaledTime - _jordaImpactStarted) * 5f;
            for (int i = 0; i < 3; i++)
            {
                float orbit = angle + i * Mathf.PI * 2f / 3f;
                float x = centerX + Mathf.Cos(orbit) * 25f;
                float y = centerY + Mathf.Sin(orbit) * 9f;
                GUI.DrawTexture(new Rect(x - 9f, y - 9f, 18f, 18f), _jordaImpactStar);
            }
        }

        private void DrawPrologue(float width, float height)
        {
            var screen = new Rect(0f, 0f, width, height);
            if (IsAngelPhase(_prologue))
            {
                DrawPrologueSky(screen);
                DrawPrologueClouds(screen);
                DrawPrologueAngel(screen);
            }
            else if (_prologue is Prologue.BirthFilm or Prologue.StormFilm or Prologue.TowerFilm or Prologue.TimeSkipFilm)
                DrawHudFill(screen, Color.black);
            if ((_prologue is Prologue.BirthFilm or Prologue.StormFilm or Prologue.TowerFilm or Prologue.TimeSkipFilm) &&
                _prologueFilmTexture && Event.current.type == EventType.Repaint)
                DrawPrologueFilm(screen, _prologueFilmTexture);
            DrawJordaImpactStars(width, height);
            if ((_prologue is Prologue.Rain or Prologue.ReturnInRain) && Event.current.type == EventType.Repaint)
            {
                DrawHudFill(screen, new Color(0.04f, 0.06f, 0.13f, 0.47f));
                for (int i = 0; i < 80; i++)
                {
                    float age = Time.unscaledTime - _prologueStarted;
                    float x = Mathf.Repeat(i * 137.53f - age * 105f, width);
                    float y = Mathf.Repeat(i * 83.21f + age * 380f, height);
                    DrawHudFill(new Rect(x, y, 1f, 15f), new Color(0.55f, 0.65f, 0.85f, 0.55f));
                }

            }

            var line = _prologue == Prologue.Blessing ? CurrentBlessingDialogue() : PrologueLines?[_prologueLine];
            if (_prologueActing) line = null; // the actors move first, then the window opens
            bool editingName = EditingPrologueName;
            float nameRowHeight = editingName ? PrologueNameRowHeight() : 0f;
            string name = _prologue <= Prologue.Farewell ? ShownHeroName(_prologueName) : HeroName;
            string body = line.HasValue ? GameLanguage.Dialogue(line.Value.Speaker, line.Value.En, line.Value.Pt).Replace("{name}", name) :
                editingName ? T("Have you decided on a name?", "Já escolheu um nome?") :
                T($"So you will be {_prologueName}. Is that okay?", $"Então seu nome será {_prologueName}. Tudo bem?");
            float boxWidth = width * 0.87f;
            if (line.HasValue && _prologue == Prologue.Blessing) body = BlessingPart(body, boxWidth - 26f);
            var choices = PrologueChoices(); // the answers wait for the last page of the line
            float controlsHeight = editingName ? nameRowHeight + 10f : choices.First != null ?
                2f * DialogueChoiceRowHeight + 5f : DialogueChoiceRowHeight + 4f;
            float textHeight = CachedTextHeight(_dialogueTextStyle, body, boxWidth - 26f);
            float boxHeight = Mathf.Clamp(textHeight + controlsHeight + 18f + WindowDesignSystem.Footer, height * 0.23f, height * 0.65f);
            var box = StandardDialogueRect(width, height, boxHeight);
            if (line.HasValue)
            {
                string speaker = line.Value.Speaker;
                var portrait = speaker switch
                {
                    "Aunt" when AssetMode.IsReimagined => StreamPortrait("Dialogue/Aunt_variant2_frame0"),
                    "Nico" when _prologue == Prologue.Childhood => PrologueNicoPortrait(NicoChild),
                    "Nico" when _prologue == Prologue.Wake && _prologueLine == WakeTomboyReply =>
                        PrologueNicoPortrait(NicoPlayful),
                    "Nico" => PrologueNicoPortrait(NicoNeutral),
                    "Guy" when _prologue == Prologue.Childhood && _prologueLine == ChildhoodLines.Length - 1 =>
                        GuyDialoguePortrait(GuyKneelingPortrait),
                    "Jorda" => JordaDialoguePortrait(_prologueStarted),
                    "Wreath" when _prologue == Prologue.Birth => StreamPortrait(WreathBirthPortrait),
                    // TOWN.BIN 0x427B06, 0x427C71, 0x427CD0: the retail
                    // portrait-variant changes for Wreath are 1, 2, then 1.
                    "Wreath" when _prologue == Prologue.Rain && _prologueLine >= BrokenAmuletLine =>
                        StreamPortrait(WreathAmuletPortrait) ?? StreamPortrait(WreathAmuletOriginalPortrait),
                    "Wreath" when _prologue is Prologue.Rain or Prologue.ReturnInRain =>
                        StreamPortrait(WreathPregnantPortrait),
                    _ => FindDialoguePortrait(speaker)
                };
                float portraitScale = speaker == "Wreath" && _prologue == Prologue.Birth ? 72f / 128f : 1f;
                int cryShown = WreathCryVisibleCharacters(body);
                DrawPrologueLine(box, speaker, cryShown >= 0 ? body.Substring(0, cryShown) : body, portrait, controlsHeight,
                    portraitScale, body);
                if (!editingName && choices.First == null) DrawContinuePrompt(box, AdvancePrologue);
            }
            else if (_prologue == Prologue.Name || _prologue == Prologue.Confirm)
            {
                DrawPrologueLine(box, "Angel", body, null, controlsHeight);
            }
            if (editingName)
            {
                float y = box.yMax - nameRowHeight - 10f - WindowDesignSystem.Footer;
                _prologueConfirmContent.text = T("Confirm", "Confirmar");
                float buttonWidth = Mathf.Min(box.width * .45f,
                    Mathf.Max(140f, _prologueNameConfirmStyle.CalcSize(_prologueConfirmContent).x + 16f));
                var confirm = new Rect(box.xMax - 14f - buttonWidth, y, buttonWidth, nameRowHeight);
                var input = new Rect(box.x + 14f, y, Mathf.Min(260f, confirm.x - box.x - 36f), nameRowHeight);
                GUI.SetNextControlName(HeroNameControl);
                _prologueName = NameField(input, _prologueName, 12, _prologueNameInputStyle, T("Your name", "Seu nome"));
                if (_focusPrologueName && !NameKeyboardOpen && Event.current.type == EventType.Repaint)
                {
                    GUI.FocusControl(HeroNameControl);
                    _focusPrologueName = false;
                }
                if (DrawInventoryButton(confirm, _prologueConfirmContent.text, true, _prologueNameConfirmStyle))
                    AdvancePrologue();
            }
            if (!editingName && choices.First != null)
            {
                var rows = new Rect(box.x + 13f, box.yMax - controlsHeight - 4f - WindowDesignSystem.Footer, box.width - 26f, controlsHeight);
                int picked = DrawDialogueChoices(rows, _prologueChoice, choices.First, choices.Second);
                if (picked >= 0)
                {
                    _prologueChoice = picked;
                    AdvancePrologue();
                }
            }
            if (NameKeyboardOpen)
            {
                DrawNameKeyboard(width, height);
                _focusPrologueName = true; // typing on the keyboard goes straight to the field again
            }
            else if (_prologue is not (Prologue.Off or Prologue.Transition)) DrawDialogueSkipPrompt(width, _prologueHold / KewneSkipHoldSeconds);
            if (_prologueBlack > 0f) DrawHudFill(screen, new Color(0f, 0f, 0f, _prologueBlack));
        }

        private float PrologueNameRowHeight()
        {
            _prologueNameInputStyle ??= new GUIStyle(GUI.skin.textField)
            {
                fontSize = MinTextSize, alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(8, 8, 5, 5), fixedHeight = 0f
            };
            _prologueNameConfirmStyle ??= new GUIStyle(GUI.skin.button)
            {
                fontSize = MinTextSize, alignment = TextAnchor.MiddleCenter, wordWrap = false,
                padding = new RectOffset(12, 12, 5, 5), fixedHeight = 0f
            };
            return Mathf.Max(42f, Mathf.Max(_prologueNameInputStyle.lineHeight + _prologueNameInputStyle.padding.vertical + 8f,
                _prologueNameConfirmStyle.lineHeight + _prologueNameConfirmStyle.padding.vertical + 8f));
        }

        private void DrawPrologueSky(Rect screen)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (!_prologueSky)
            {
                const int size = 512;
                _prologueSky = new Texture2D(1, size, TextureFormat.RGBA32, false)
                { name = "Prologue sky gradient", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
                var pixels = new Color32[size];
                for (int y = 0; y < size; y++)
                    pixels[y] = Color.Lerp(new Color(.45f, .83f, .94f), new Color(.11f, .34f, .67f), y / (size - 1f));
                _prologueSky.SetPixels32(pixels);
                _prologueSky.Apply(false, true);
            }
            GUI.DrawTexture(screen, _prologueSky, ScaleMode.StretchToFill, alphaBlend: false);
        }

        private static void DrawPrologueFilm(Rect screen, Texture texture)
        {
            if (!texture || texture.width <= 0 || texture.height <= 0) return;

            // Fit the actual decoded frame once inside the canvas.  This avoids
            // ScaleMode's platform-specific video texture path, which caused a
            // split/duplicated frame with JO001 on Windows Media Foundation.
            float scale = Mathf.Min(screen.width / texture.width, screen.height / texture.height);
            float width = texture.width * scale;
            float height = texture.height * scale;
            var destination = new Rect(screen.center.x - width * 0.5f,
                screen.center.y - height * 0.5f, width, height);
            GUI.DrawTextureWithTexCoords(destination, texture, new Rect(0f, 0f, 1f, 1f), alphaBlend: false);
        }

        private void DrawPrologueClouds(Rect screen)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (!_prologueClouds) _prologueClouds = CreatePrologueCloudTexture();

            float age = Time.unscaledTime - _prologueAngelStarted;
            float aspect = screen.width / screen.height;
            Color previousColor = GUI.color;
            // Tres alturas: a de tras e menor, mais apagada e lenta; a da frente e grande e rapida.
            DrawPrologueCloudLayer(screen, new Color(0.66f, 0.84f, 1f, 0.42f * previousColor.a),
                new Vector2(0.47f, 0.12f), age * 0.015f, new Vector2(aspect * 1.15f, 1.55f));
            DrawPrologueCloudLayer(screen, new Color(0.74f, 0.89f, 1f, 0.55f * previousColor.a),
                new Vector2(0.22f, 0.31f), age * 0.026f, new Vector2(aspect * 0.72f, 1f));
            DrawPrologueCloudLayer(screen, new Color(0.94f, 0.98f, 1f, 0.62f * previousColor.a),
                new Vector2(0.61f, 0.74f), age * 0.043f, new Vector2(aspect * 0.43f, 0.66f));
            GUI.color = previousColor;
        }

        private void DrawPrologueCloudLayer(Rect screen, Color tint, Vector2 origin, float rise, Vector2 size)
        {
            GUI.color = tint;
            GUI.DrawTextureWithTexCoords(screen, _prologueClouds,
                new Rect(origin.x, Mathf.Repeat(origin.y - rise, 1f), size.x, size.y));
        }

        // Nuvens do remake: ruido de gradiente repetivel, distorcido para nao deixar a grade aparecer,
        // com bordas largas e um sombreado azulado na parte de baixo de cada massa.
        private static Texture2D CreatePrologueCloudTexture()
        {
            const int size = 512;
            const int shadeOffset = 18;
            var density = new float[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (x + 0.5f) / size;
                float v = (y + 0.5f) / size;
                float warpedU = u + 0.11f * PrologueCloudNoise(u, v, 3, 4, 11);
                float warpedV = v + 0.08f * PrologueCloudNoise(u, v, 4, 3, 29);
                float noise = 0f, amplitude = 0.62f;
                // Mais frequencia na vertical: as massas ficam esticadas na horizontal.
                for (int octave = 0, periodX = 3, periodY = 5; octave < 5;
                     octave++, periodX *= 2, periodY *= 2, amplitude *= 0.5f)
                    noise += amplitude * PrologueCloudNoise(warpedU, warpedV, periodX, periodY, 47 + octave * 13);
                density[y * size + x] = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.07f, 0.34f, noise));
            }

            var shadow = new Color(0.72f, 0.84f, 0.97f);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float here = density[y * size + x];
                float above = density[(y + shadeOffset) % size * size + x];
                Color color = Color.Lerp(shadow, Color.white, 0.62f + (here - above) * 1.1f);
                color.a = here;
                pixels[y * size + x] = color;
            }

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "Prologue Clouds",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };
            texture.SetPixels32(pixels);
            texture.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            return texture;
        }

        // Ruido de gradiente que repete a cada periodX/periodY celulas (a textura emenda sem costura).
        private static float PrologueCloudNoise(float u, float v, int periodX, int periodY, int seed)
        {
            float x = u * periodX, y = v * periodY;
            int cellX = Mathf.FloorToInt(x), cellY = Mathf.FloorToInt(y);
            float fx = x - cellX, fy = y - cellY;
            int x0 = (cellX % periodX + periodX) % periodX, x1 = (x0 + 1) % periodX;
            int y0 = (cellY % periodY + periodY) % periodY, y1 = (y0 + 1) % periodY;
            float blendX = fx * fx * fx * (fx * (fx * 6f - 15f) + 10f);
            float blendY = fy * fy * fy * (fy * (fy * 6f - 15f) + 10f);
            float bottom = Mathf.Lerp(PrologueCloudGradient(x0, y0, seed, fx, fy),
                PrologueCloudGradient(x1, y0, seed, fx - 1f, fy), blendX);
            float top = Mathf.Lerp(PrologueCloudGradient(x0, y1, seed, fx, fy - 1f),
                PrologueCloudGradient(x1, y1, seed, fx - 1f, fy - 1f), blendX);
            return Mathf.Lerp(bottom, top, blendY);
        }

        // Dezesseis direcoes prontas: sao milhoes de consultas ao montar a textura.
        private static readonly Vector2[] PrologueCloudGradients = BuildPrologueCloudGradients();

        private static Vector2[] BuildPrologueCloudGradients()
        {
            var gradients = new Vector2[16];
            for (int i = 0; i < gradients.Length; i++)
            {
                float angle = i * (Mathf.PI / 8f);
                gradients[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            }
            return gradients;
        }

        private static float PrologueCloudGradient(int x, int y, int seed, float dx, float dy)
        {
            uint hash;
            unchecked
            {
                hash = (uint)x * 374761393u + (uint)y * 668265263u + (uint)seed * 1274126177u;
                hash = (hash ^ (hash >> 13)) * 1103515245u;
                hash ^= hash >> 16;
            }
            Vector2 gradient = PrologueCloudGradients[hash & 15u];
            return gradient.x * dx + gradient.y * dy;
        }

        private void DrawPrologueAngel(Rect screen)
        {
            if (Event.current.type != EventType.Repaint) return;
            bool angelWasMissing = !_prologueAngel;
            if (!_prologueAngel) _prologueAngel = StreamMediaTexture("Title/AngelOpeningFrames", FilterMode.Point, TextureWrapMode.Clamp);
            if (!_prologueAngel) return;
            if (angelWasMissing) _prologueAngelStarted = Time.unscaledTime; // reinicia o timer so quando a textura chega (streaming assincrono)
            var angelTexture = PrologueAngelPresentationTexture();

            const int frameCount = 10;
            const float flapFramesPerSecond = 9f;
            const float hoverPeriod = 2.8f;
            float age = Time.unscaledTime - _prologueAngelStarted;
            int frame = Mathf.FloorToInt(age * flapFramesPerSecond) % frameCount;
            float frameUvWidth = 1f / frameCount;
            float frameAspect = _prologueAngel.width * frameUvWidth / _prologueAngel.height;
            float height = Mathf.Min(screen.height * 0.42f, screen.width * 0.65f / frameAspect);
            float width = height * frameAspect;
            float hover = Mathf.Sin(age * (2f * Mathf.PI / hoverPeriod)) * screen.height * 0.012f;
            var bounds = new Rect(screen.center.x - width * 0.5f,
                screen.height * 0.37f - height * 0.5f + hover, width, height);
            bounds.x += PrologueAngelFrameOffset(frame) * width / (_prologueAngel.width * frameUvWidth);
            Color previousColor = GUI.color;
            GUI.color = Color.white;
            GUI.DrawTextureWithTexCoords(bounds, angelTexture,
                new Rect(frame * frameUvWidth, 0f, frameUvWidth, 1f), alphaBlend: true);
            GUI.color = previousColor;
        }

        private float PrologueAngelFrameOffset(int frame)
        {
            if (!AssetMode.IsReimagined) return 0f;
            if (!_prologueAngelAlignmentLoaded)
            {
                _prologueAngelAlignmentLoaded = true;
                var data = AssetMode.Load<TextAsset>("Title/AngelOpeningAlignment");
                if (data) _prologueAngelAlignment = JsonUtility.FromJson<OpeningAngelAlignment>(data.text);
            }
            var alignment = _prologueAngelAlignment;
            return alignment != null && _prologueAngel && alignment.atlasWidth == _prologueAngel.width &&
                alignment.atlasHeight == _prologueAngel.height && alignment.xOffsets != null &&
                frame >= 0 && frame < alignment.xOffsets.Length ? alignment.xOffsets[frame] : 0f;
        }

        private Texture PrologueAngelPresentationTexture()
        {
            if (!AssetMode.IsReimagined) return _prologueAngel;
            if (_prologueAngelSoftAuraSource == _prologueAngel && _prologueAngelSoftAura && _prologueAngelSoftAura.IsCreated())
                return _prologueAngelSoftAura;
            ReleasePrologueAngelAura();
            var shader = AssetMode.Load<Shader>("Shaders/OpeningAngelAura");
            if (!shader) return _prologueAngel;
            _prologueAngelAuraMaterial = new Material(shader) { name = "Opening angel soft aura" };
            _prologueAngelSoftAura = new RenderTexture(_prologueAngel.width, _prologueAngel.height, 0, RenderTextureFormat.ARGB32)
            { name = "Opening angel feathered frames", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var previousTarget = RenderTexture.active;
            try { Graphics.Blit(_prologueAngel, _prologueAngelSoftAura, _prologueAngelAuraMaterial); }
            finally { RenderTexture.active = previousTarget; }
            _prologueAngelSoftAuraSource = _prologueAngel;
            return _prologueAngelSoftAura;
        }

        private void ReleasePrologueAngelAura()
        {
            if (_prologueAngelSoftAura) { _prologueAngelSoftAura.Release(); Destroy(_prologueAngelSoftAura); }
            if (_prologueAngelAuraMaterial) Destroy(_prologueAngelAuraMaterial);
            _prologueAngelSoftAura = null;
            _prologueAngelSoftAuraSource = null;
            _prologueAngelAuraMaterial = null;
        }

        private void DrawPrologueLine(Rect box, string speaker, string line, Texture2D portrait, float controlsHeight, float portraitScale = 1f,
            string fullLine = null)
        {
            DrawDialoguePortrait(portrait, box, scale: portraitScale);
            if (speaker == "Jorda") DrawJordaBlink(portrait, box, _prologueStarted);
            DrawDialogueFrame(box, dialoguePole: true);
            // Translate role labels, while leaving the player's chosen name intact.
            DrawSpeakerWindow(box, speaker switch
            {
                "Angel" => T("Angel", "Anjo"),
                "Aunt" => T("Aunt", "Tia"),
                "Grandpa" => T("Grandpa", "Vovô"),
                _ => speaker
            });
            DrawDialogueText(new Rect(box.x + 13f, box.y + 8f, box.width - 26f, box.height - 16f - controlsHeight - WindowDesignSystem.Footer), line, fullLine ?? line);
        }
    }
}
