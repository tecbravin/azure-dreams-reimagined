using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Video;

namespace AzureDreamsReimagined
{
    public sealed partial class TowerGameController
    {
        [SerializeField] private bool _showTitleOnStart;
        [SerializeField] private string[] _openingFiles;
        [SerializeField] private Texture2D _titleBackground;
        private Texture2D _streamedTitleBackground;
        private bool _titleBackgroundLoading;
        private static bool _returnToTitleOnSceneLoad;
        [SerializeField] private Texture2D _titleMenuCrystal;
        private GUIStyle _titleOptionStyle;
        private static int TitleMainOptionCount => TitleExitAvailable ? 4 : 3;

        private enum TitlePage { Closed, Opening, Main, Continue, NewGame, Options, Manual, Gallery, LanguageChoice, StyleChoice, Seed }
        private const int ManualPageCount = 32;
        private TitlePage _titlePage;
        private int _titleSelection;
        private int _titleSubSelection;
        private int _openingIndex;
        private VideoPlayer _openingPlayer;
        private AudioSource _cinematicAudio;
        private float _openingPrepareDeadline;
        private readonly SaveSystem.Checkpoint[] _titleSlots = new SaveSystem.Checkpoint[SaveSystem.SlotCount];
        private bool _titleAutosave;
        private SaveSystem.Checkpoint _titleAutomaticSummary;
        private bool _titleHasSave;
        private int _manualPage = 1;
        private int _galleryTab;
        private Vector2 _titleImageScroll;
        private bool _manualZoom;
        private float _titleMainStarted;
        private const float TitleAscentSeconds = 3.2f;
        private const float TitleMenuArrivalSeconds = TitleAscentSeconds + 105f / 60f;

        private bool HasAutomaticProgress => SaveSystem.HasSave ||
            TownSaveVariables.HasValue("gold") || TownSaveVariables.HasValue("level") ||
            TownSaveVariables.HasValue("item_Healing Draught");

        private void ReturnToTitleScreen()
        {
            CloseSettings();
            if (_titlePage != TitlePage.Closed && !_townCollectionOpen)
            {
                _titlePage = TitlePage.Main;
                _titleMainStarted = Time.unscaledTime;
                return;
            }
            // Reload the gameplay scene to release the current run, interiors,
            // coroutines and transient UI without writing a gameplay checkpoint.
            StopLevelUpMusic(resumeBackground: false);
            ReleaseAreaMusic();
            _returnToTitleOnSceneLoad = true;
            _titlePage = TitlePage.Main;
            _titleMainStarted = Time.unscaledTime;
            UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(gameObject.scene.path,
                UnityEngine.SceneManagement.LoadSceneMode.Single);
        }

        private void ShowTitle(bool skipOpening = false)
        {
            if (!skipOpening && NeedsLanguageChoice) { OpenLanguageChoice(); return; } // first launch (Language.cs)
            // First launch: choose Redesigned or Classic before the Konami logo (StyleChoice.cs).
            if (!skipOpening && NeedsStyleChoice) { OpenStyleChoice(); return; }
            _titleConfirmRow = -1;
            _titleAutosave = HasAutomaticProgress;
            _titleAutomaticSummary = _titleAutosave ? ReadAutomaticSaveSummary() : null;
            _titleHasSave = _titleAutosave;
            // The Continue list builds its HD save icons on first draw (a hitch); do it ahead, one per frame.
            if (_titleHasSave && !_saveIconsPreloading) StartCoroutine(PreloadSaveSlotIcons());
            for (int i = 0; i < _titleSlots.Length; i++)
            {
                _titleSlots[i] = SaveSystem.ReadSlot(i);
                _titleHasSave |= _titleSlots[i] != null;
            }
            _titleSelection = _titleHasSave ? 1 : 0;
            if (skipOpening || _openingFiles == null || _openingFiles.Length == 0)
            {
                EnsureTitleBackground();
                _titlePage = TitlePage.Main;
                _titleMainStarted = Time.unscaledTime;
                return;
            }
            _titlePage = TitlePage.Opening;
            _openingPlayer = gameObject.AddComponent<VideoPlayer>();
            _openingPlayer.playOnAwake = false;
            _openingPlayer.renderMode = VideoRenderMode.APIOnly;
            _openingPlayer.source = VideoSource.Url;
            ConfigureCinematicAudio(_openingPlayer);
            _openingPlayer.prepareCompleted += PlayOpeningClip;
            _openingPlayer.loopPointReached += AdvanceOpening;
            _openingPlayer.errorReceived += OpeningFailed;
            PrepareOpeningClip();
        }

        private void PrepareOpeningClip()
        {
            if (_openingIndex >= _openingFiles.Length)
            {
                EndOpening();
                return;
            }
            _openingPlayer.url = Application.streamingAssetsPath + "/Title/" + _openingFiles[_openingIndex];
            _openingPrepareDeadline = Time.realtimeSinceStartup + 12f;
            _openingPlayer.Prepare();
        }

        private void PlayOpeningClip(VideoPlayer source)
        {
            if (_titlePage != TitlePage.Opening || source != _openingPlayer) return;
            if (_openingIndex < _openingFiles.Length &&
                string.Equals(_openingFiles[_openingIndex], "LOP1_WS.mp4", System.StringComparison.OrdinalIgnoreCase))
                EnsureTitleBackground();
            PlayCinematic(source);
        }

        private void EnsureTitleBackground()
        {
            // OnDisable also ends the opening: nothing to load on the way out.
            if (isActiveAndEnabled && !_streamedTitleBackground && !_titleBackgroundLoading)
                StartCoroutine(LoadTitleBackground());
        }

        private System.Collections.IEnumerator LoadTitleBackground()
        {
            _titleBackgroundLoading = true;
            string root = Application.streamingAssetsPath.TrimEnd('/');
            string path = root + "/Title/title_screen.jpg";
            if (!root.Contains("://")) path = new System.Uri(path).AbsoluteUri;
            using var request = UnityEngine.Networking.UnityWebRequestTexture.GetTexture(path, nonReadable: true);
            request.timeout = 30;
            yield return request.SendWebRequest();
            _titleBackgroundLoading = false;
            if (request.result != UnityEngine.Networking.UnityWebRequest.Result.Success)
            {
                Debug.LogWarning($"Could not load the title background: {request.error}", this);
                yield break;
            }
            _streamedTitleBackground = UnityEngine.Networking.DownloadHandlerTexture.GetContent(request);
            _streamedTitleBackground.filterMode = FilterMode.Bilinear;
            _streamedTitleBackground.wrapMode = TextureWrapMode.Clamp;
            // The download arrived after the title closed: nothing draws it any more.
            if (_titlePage == TitlePage.Closed) ReleaseTitleBackground();
            // The scene's serialized copy is only a fallback until the streamed art arrives.
            else ReleaseSerializedTitleBackground();
        }

        private void ConfigureCinematicAudio(VideoPlayer video)
        {
            // Direct output on every platform. The AudioSource route feeds an AudioSampleProvider whose buffer
            // overflowed on the prologue films ("AudioSampleProvider buffer overflow. 13312 sample frames
            // discarded": ~0.28 s of the 48 kHz track) when the decoder ran ahead of the source, during prepare or
            // after a dropped frame. Direct output has no intermediate buffer; volume goes through SetDirectAudioVolume.
            video.audioOutputMode = VideoAudioOutputMode.Direct;
#if !(UNITY_WEBGL && !UNITY_EDITOR)
            if (video.canSetTimeUpdateMode) video.timeUpdateMode = VideoTimeUpdateMode.DSPTime;
            if (video.canSetSkipOnDrop) video.skipOnDrop = true;
#endif
            video.controlledAudioTrackCount = 1;
            video.EnableAudioTrack(0, true);
            if (video.audioOutputMode == VideoAudioOutputMode.AudioSource)
                video.SetTargetAudioSource(0, _cinematicAudio);
        }

        private void PlayCinematic(VideoPlayer video)
        {
            if (video.audioOutputMode == VideoAudioOutputMode.AudioSource)
                _cinematicAudio.volume = _bgmVolume;
            else if (video.audioTrackCount > 0)
                video.SetDirectAudioVolume(0, _bgmVolume);
            video.Play();
        }

        private void AdvanceOpening(VideoPlayer source)
        {
            if (_titlePage != TitlePage.Opening || source != _openingPlayer) return;
            source.Stop();
            _openingIndex++;
            PrepareOpeningClip();
        }

        private void OpeningFailed(VideoPlayer source, string error)
        {
            if (_titlePage == TitlePage.Opening && source == _openingPlayer) EndOpening();
        }

        private void EndOpening()
        {
            EnsureTitleBackground();
            _titlePage = TitlePage.Main;
            _titleMainStarted = Time.unscaledTime;
            ReleaseOpeningPlayer();
        }

        private void ReleaseOpeningPlayer()
        {
            if (!_openingPlayer) return;
            _openingPlayer.prepareCompleted -= PlayOpeningClip;
            _openingPlayer.loopPointReached -= AdvanceOpening;
            _openingPlayer.errorReceived -= OpeningFailed;
            _openingPlayer.Stop();
            Destroy(_openingPlayer);
            _openingPlayer = null;
        }

        private bool HandleTitleInput()
        {
            if (_titlePage == TitlePage.Closed) return false;
            if (_returnToTitleOnSceneLoad) return true;
            if (_titleConfirmRow >= 0) { TickTitleConfirmation(); return true; }
            if (_titlePage == TitlePage.Continue && _transfer != TransferPage.Closed)
            {
                HandleTransferInput();
                return true;
            }
            bool confirm = ConfirmPressed;
            bool back = (_cancel?.WasPressedThisFrame() == true);
            if (_titlePage == TitlePage.LanguageChoice) { HandleLanguageListInput(confirm); return true; }
            if (_titlePage == TitlePage.StyleChoice) return HandleStyleChoiceInput(confirm);
            if (_titlePage == TitlePage.Opening)
            {
                if (confirm || back || (!_openingPlayer.isPrepared && Time.realtimeSinceStartup > _openingPrepareDeadline))
                    EndOpening();
                return true;
            }
            if (_settingsOpen) { HandleSettingsInput(); return true; }
            if (_titlePage == TitlePage.Seed) { HandleSeedInput(); return true; }
            if (back) { BackFromTitlePage(); return true; }
            int step = (MenuDirectionPressed(2) ? 1 : 0) - (MenuDirectionPressed(1) ? 1 : 0);
            if (_titlePage == TitlePage.Main)
            {
                if (Time.unscaledTime - _titleMainStarted < TitleMenuArrivalSeconds && (confirm || step != 0))
                {
                    _titleMainStarted = Time.unscaledTime - TitleMenuArrivalSeconds - 1f;
                    return true;
                }
                int previous = _titleSelection;
                if (step != 0)
                {
                    do { _titleSelection = (_titleSelection + step + TitleMainOptionCount) % TitleMainOptionCount; }
                    while (_titleSelection == 1 && !_titleHasSave);
                }
                if (_titleSelection != previous) PlayRetailSound(RetailSfx.Cursor);
                if (confirm) SelectTitleOption(_titleSelection);
            }
            else if (_titlePage == TitlePage.Options)
            {
                if (step != 0) _titleSubSelection = 1 - _titleSubSelection;
                if (step != 0) PlayRetailSound(RetailSfx.Cursor);
                if (confirm) SelectTitleSettings(_titleSubSelection);
            }
            else if (_titlePage == TitlePage.Continue)
            {
                int previous = _titleSubSelection;
                if (step != 0)
                {
                    int count = _titleSlots.Length + 1;
                    do { _titleSubSelection = (_titleSubSelection + step + count) % count; }
                    while (!CanLoadTitleEntry(_titleSubSelection));
                }
                if (_titleSubSelection != previous) PlayRetailSound(RetailSfx.Cursor);
                if (_skipAction?.WasPressedThisFrame() == true) { PlayRetailSound(RetailSfx.Confirm); OpenTransfer(); }
                else if (confirm) LoadTitleEntry(_titleSubSelection);
            }
            else if (_titlePage == TitlePage.NewGame && confirm)
            {
                PlayRetailSound(RetailSfx.Confirm);
                AskNewGameSeed();
            }
            else if (_titlePage == TitlePage.Manual)
                ChangeManualPage((MenuDirectionPressed(4) ? 1 : 0) - (MenuDirectionPressed(3) ? 1 : 0));
            else if (_titlePage == TitlePage.Gallery) HandleGalleryInput(step, confirm);
            return true;
        }

        private void SelectTitleOption(int row)
        {
            if (row < 0 || row >= TitleMainOptionCount || _titleConfirmRow >= 0 || row == 1 && !_titleHasSave) return;
            _titleSelection = row;
            if (row == 0) StartProloguePreload();
            if (row is 0 or 1)
            {
                _titleConfirmRow = row;
                _titleConfirmStarted = Time.unscaledTime;
                PlayRetailSound(RetailSfx.TitleStart);
                return;
            }
            PlayRetailSound(RetailSfx.TitleOptions);
            CompleteTitleOption(row);
        }

        private void CompleteTitleOption(int row)
        {
            switch (row)
            {
                case 0:
                    if (_titleAutosave) _titlePage = TitlePage.NewGame;
                    else AskNewGameSeed();
                    break;
                case 1:
                    if (!_titleHasSave) break;
                    _titlePage = TitlePage.Continue;
                    _titleSubSelection = System.Array.FindIndex(_titleSlots, slot => slot != null) + 1;
                    ResetSaveListScroll();
                    break;
                case 2:
                    _titlePage = TitlePage.Options;
                    _titleSubSelection = 0;
                    break;
                case 3:
                    ExitFromTitle();
                    break;
            }
        }

        private bool CanLoadTitleEntry(int row) => row == 0 ? _titleAutosave : _titleSlots[row - 1] != null;

        private void LoadTitleEntry(int row)
        {
            if (!CanLoadTitleEntry(row)) return;
            PlayRetailSound(RetailSfx.Pickup);
            BeginTitleGame(row == 0 ? null : _titleSlots[row - 1]);
        }

        private void SelectTitleSettings(int row)
        {
            _titleSubSelection = row;
            PlayRetailSound(RetailSfx.Confirm);
            switch (row)
            {
                case 0: OpenSettings(); break;
                case 1: _titlePage = TitlePage.Manual; break;
            }
        }

        private void BeginNewGame()
        {
            StartProloguePreload();
            WithWebPack(WebDeferredResources.Shared, BeginNewGameReady);
        }

        private void BeginNewGameReady()
        {
            _unsavedPlaySeconds = 0f;
            SaveSystem.Clear();
            TownSaveVariables.Clear();
            // Only after the Clear: the code belongs to the new progress (and goes into its checkpoints).
            if (_newGameSeed != null) TownSaveVariables.SetString(SeedRules.CodeKey, _newGameSeed);
            TownSaveVariables.SetString(MonsterBookKey, "0");
            _newGameSeed = null;
            _titlePage = TitlePage.Closed;
            ReleaseTitleBackground();
            StartPrologue();
        }

        private void BeginTitleGame(SaveSystem.Checkpoint checkpoint)
        {
            WithWebPack(WebDeferredResources.Shared, () => BeginTitleGameReady(checkpoint));
        }

        private void BeginTitleGameReady(SaveSystem.Checkpoint checkpoint)
        {
            _titlePage = TitlePage.Closed;
            ReleaseTitleBackground();
            if (checkpoint == null)
            {
                StartPlayableGame();
                StartFirstFloorPreload();
            }
            else StartCoroutine(LoadCheckpoint(checkpoint));
        }

        private bool _townCollectionOpen;
        private void OpenTownCollection(TitlePage page)
        {
            _townCollectionOpen = true;
            _titleImageScroll = Vector2.zero;
            if (page == TitlePage.Gallery) _galleryTab = 0;
            if (page == TitlePage.Manual) { _manualPage = 1; _manualZoom = false; }
            _titlePage = page;
            EnsureTitleBackground(); // released when the game started; streamed back on demand
        }

        private void OpenJordaManual() => OpenTownCollection(TitlePage.Manual);

        private void BackFromTitlePage()
        {
            if (_titlePage == TitlePage.Main) return;
            PlayRetailSound(RetailSfx.Cancel);
            _titleImageScroll = Vector2.zero;
            if (_townCollectionOpen)
            {
                _townCollectionOpen = false;
                _titlePage = TitlePage.Closed;
                ReleaseTitleBackground();
                return;
            }
            _titlePage = _titlePage == TitlePage.Manual ? TitlePage.Options : TitlePage.Main;
        }

        private void ChangeManualPage(int step)
        {
            int next = Mathf.Clamp(_manualPage + step, 1, ManualPageCount);
            if (next == _manualPage) return;
            if (AssetMode.IsReimagined) PlayMapPaperSound(opening: step >= 0);
            else PlayRetailSound(RetailSfx.Cursor);
            _manualPage = next;
            _titleImageScroll = Vector2.zero;
        }

        private void DrawTitle(float width, float height)
        {
            var screen = new Rect(0, 0, width, height);
            GUI.DrawTexture(screen, Texture2D.blackTexture);
            if (_titlePage == TitlePage.LanguageChoice) { DrawLanguageList(width, height); return; }
            if (_titlePage == TitlePage.StyleChoice) { DrawStyleChoice(width, height); return; }
            if (_titlePage == TitlePage.Opening)
            {
                if (_openingPlayer && _openingPlayer.texture)
                {
                    var texture = _openingPlayer.texture;
                    // The 4K opening was encoded with 120 pixels of side padding on each edge.
                    bool hasSidePadding = _openingPlayer.width == 3840 && _openingPlayer.height == 2160 &&
                        _openingFiles[_openingIndex] == "LOP1_WS.mp4";
                    const float sidePadding = 120f / 3840f;
                    var videoUv = hasSidePadding ? new Rect(sidePadding, 0f, 1f - 2f * sidePadding, 1f) :
                        new Rect(0f, 0f, 1f, 1f);
                    GUI.DrawTextureWithTexCoords(screen, texture, videoUv, alphaBlend: false);
                }
                return;
            }
            bool main = _titlePage == TitlePage.Main;
            var titleBackground = _streamedTitleBackground ? _streamedTitleBackground : _titleBackground;
            if (titleBackground)
            {
                // The original 320x480 title art contains the town beneath the
                // tower. Travel upward through it before settling on the logo.
                float artAspect = (float)titleBackground.width / titleBackground.height;
                float visibleHeight = Mathf.Clamp(height / width * artAspect, 0.49f, 1f);
                float ascent = main ? Mathf.Clamp01((Time.unscaledTime - _titleMainStarted) / TitleAscentSeconds) : 1f;
                ascent = 1f - Mathf.Pow(1f - ascent, 3f);
                GUI.DrawTextureWithTexCoords(screen, titleBackground,
                    new Rect(0f, (1f - visibleHeight) * ascent, 1f, visibleHeight));
                if (main) DrawTitleFlare(screen, ascent);
                if (!main || _settingsOpen)
                    DrawHudFill(screen, new Color(0.025f, 0.035f, 0.06f, 0.76f));
            }
            if (_titlePage == TitlePage.Continue && _transfer != TransferPage.Closed)
            {
                DrawTransfer(width, height);
                return;
            }
            if (_settingsOpen) { DrawSettingsPanel(width, height); return; }
            if (main) { DrawTitleMenu(screen); return; }
            if (_titlePage == TitlePage.Seed) { DrawSeedMenu(width, height); return; }

            if (_titlePage == TitlePage.Manual || _titlePage == TitlePage.Gallery)
            {
                DrawTitleCollection(width, height);
                return;
            }

            if (_titlePage == TitlePage.Continue)
            {
                DrawSaveSlotList(width, height, T("Continue", "Continuar"), _titleSlots, _titleSubSelection - 1,
                    loading: true, index => LoadTitleEntry(index + 1), BackFromTitlePage, _titleAutomaticSummary,
                    openTransfer: () => { PlayRetailSound(RetailSfx.Confirm); OpenTransfer(); });
                return;
            }

            float panelWidth = Mathf.Min(width - 24f, 480f);
            float panelHeight = _titlePage == TitlePage.NewGame ? 0f : 250f; // New Game measures its own texts
            float panelX = (width - panelWidth) / 2f;
            float panelY = (height - panelHeight) / 2f;
            var panel = new Rect(panelX, panelY, panelWidth, panelHeight);
            if (_titlePage != TitlePage.NewGame) DrawHudPanel(panel);
            else
            {
                const float inset = 16f;
                float contentWidth = panel.width - inset * 2f;
                string heading = T("Start a new game?", "Iniciar um novo jogo?");
                string warning = T("This replaces automatic progress. Numbered saves are kept.",
                    "O progresso automático será substituído. Os saves numerados serão mantidos.");
                var warningStyle = InventoryFitStyle(_messageStyle, Mathf.Max(MinTextSize, _messageStyle.fontSize), true);
                var headingStyle = InventoryFitStyle(_bodyStyle, Mathf.Max(MinTextSize, _bodyStyle.fontSize), true);
                heading = GameLanguage.Localize(heading);
                warning = GameLanguage.Localize(warning);
                float headingHeight = Mathf.Max(30f, CachedTextHeight(headingStyle, heading, contentWidth) + 8f);
                float warningHeight = CachedTextHeight(warningStyle, warning, contentWidth) + 8f;
                const float gap = 8f;
                const float buttonHeight = 42f;
                panel.height = 32f + headingHeight + warningHeight + buttonHeight * 2f + gap * 3f;
                panel.y = (height - panel.height) * .5f;
                DrawHudPanel(panel);
                float y = panel.y + 16f;
                DrawInventoryText(new Rect(panel.x + inset, y, contentWidth, headingHeight), heading, headingStyle);
                y += headingHeight + gap;
                DrawInventoryText(new Rect(panel.x + inset, y, contentWidth, warningHeight), warning, warningStyle);
                y += warningHeight + gap;
                if (DrawInventoryButton(new Rect(panel.x + inset, y, contentWidth, buttonHeight),
                    T("Start new game", "Iniciar novo jogo"))) AskNewGameSeed();
                y += buttonHeight + gap;
                if (DrawInventoryButton(new Rect(panel.x + inset, y, contentWidth, buttonHeight),
                    WithCancelHint("Back", "Voltar"))) BackFromTitlePage();
                return;
            }
            // HUD controls in place of a GUILayout area (its clip kept the text stretched/blurry).
            var content = WindowDesignSystem.Content(panel, footer: true);
            var row = new Rect(content.x, content.y, content.width, 27f);
            if (_titlePage == TitlePage.Options)
            {
                DrawInventoryText(row, T("Options", "Options"), _bodyStyle);
                row.y += row.height + 6f;
                row.height = 29f;
                if (DrawTitleSubButton(row, 0, T("Settings", "Configurações"))) SelectTitleSettings(0);
                row.y += row.height + 6f;
                if (DrawTitleSubButton(row, 1, T("Manual", "Manual"))) SelectTitleSettings(1);
                row.y += row.height + 6f;
            }
            row.height = 29f;
            // Back is the shops' animated door, like the Settings close row.
            bool back = HudFormButton(row, string.Empty, confirmSound: false);
            DrawDoorIcon(row);
            if (back) BackFromTitlePage();
        }

        private void DrawTitleMenu(Rect screen)
        {
            float elapsed = Time.unscaledTime - _titleMainStarted;
            if (elapsed < TitleMenuArrivalSeconds) return;
            _titleOptionStyle ??= new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Overflow,
                wordWrap = false,
                normal = { textColor = Color.white }
            };

            float rowHeight = Mathf.Min(42f, Mathf.Min(screen.height * 0.073f, screen.width / 8f));
            float rowWidth = rowHeight * 8f;
            // Leave ~22% headroom below rowHeight: setting fontSize equal to the
            // row's pixel height left zero margin for the font's actual ascent+descent,
            // which OpenDyslexic's taller metrics overflowed (title text clipped at top).
            _titleOptionStyle.fontSize = Mathf.Max(1, Mathf.RoundToInt(rowHeight * 0.78f));
            float left = (screen.width - rowWidth) * 0.5f;
            float arrival = Mathf.Clamp01((elapsed - TitleMenuArrivalSeconds) / 0.65f);
            float lowestTop = screen.height - TitleMainOptionCount * rowHeight - 21f;
            float top = Mathf.Lerp(lowestTop, Mathf.Min(lowestTop, screen.height * 0.59f), arrival);

            if (!_streamedTitleBackground && !_titleBackground)
                CrispLabel(new Rect(0f, screen.height * 0.30f, screen.width, rowHeight * 2f),
                    "Azure Dreams", _titleOptionStyle);

            DrawDialogueFrame(new Rect(left - 10f, top - 7f, rowWidth + 20f, TitleMainOptionCount * rowHeight + 14f), pageCorner: false);
            DrawTitleOption(new Rect(left, top, rowWidth, rowHeight), 0, T("New Game", "Novo jogo"), arrival: arrival);
            DrawTitleOption(new Rect(left, top + rowHeight, rowWidth, rowHeight), 1, T("Continue", "Continuar"), _titleHasSave, arrival);
            DrawTitleOption(new Rect(left, top + 2f * rowHeight, rowWidth, rowHeight), 2, T("Options", "Options"), arrival: arrival);
            if (TitleExitAvailable)
                DrawTitleOption(new Rect(left, top + 3f * rowHeight, rowWidth, rowHeight), 3, T("Exit", "Sair"), arrival: arrival);
        }

        private void DrawTitleFlare(Rect screen, float ascent) => DrawRetailTitleLens(screen);

        private void DrawTitleOption(Rect row, int option, string label, bool enabled = true, float arrival = 1f)
        {
            if (enabled && CrispButton(row, GUIContent.none, GUIStyle.none))
                SelectTitleOption(option);
            if (Event.current.type != EventType.Repaint) return;

            bool selected = enabled && _titleSelection == option;
            bool hovered = enabled && !selected && row.Contains(Event.current.mousePosition);
            if (selected)
            {
                float bandWidth = row.height * 5.8f;
                var band = new Rect(row.center.x - bandWidth * 0.5f, row.y + 2f, bandWidth, row.height - 4f);
                DrawHudFill(band, new Color(0.08f, 0.17f, 0.31f, 0.58f));

                DrawRetailTitleCrystals(row, band);
            }
            else if (hovered)
            {
                float bandWidth = row.height * 5.4f;
                var band = new Rect(row.center.x - bandWidth * 0.5f, row.y + 3f, bandWidth, row.height - 6f);
                DrawHudFill(band, new Color(0.12f, 0.22f, 0.42f, 0.38f));
                DrawHudBorder(band, new Color(0.76f, 0.61f, 0.32f, 0.45f), 1f);
            }

            float pulse = selected ? 0.92f + 0.08f * Mathf.Sin(Time.unscaledTime * 4f) : 1f;
            float flightTicks = _titleConfirmRow >= 0 ? (Time.unscaledTime - _titleConfirmStarted) * 60f : 0f;
            float departing = _titleConfirmRow < 0 ? 1f : selected ? (((int)flightTicks >> 3 & 1) == 0 ? 1f : .15f) : Mathf.Clamp01(1f-flightTicks/18f);
            float opacity = (selected ? 1f : hovered ? 0.92f : enabled ? 0.70f : 0.38f) * arrival * pulse * departing;
            if (opacity <= 0.002f) return;
            Color previousColor = GUI.contentColor;
            GUI.contentColor = new Color(0f, 0f, 0f, opacity);
            // Outline from the four diagonal copies (was all eight neighbours: 9 label draws per
            // row, 36 for the menu). The diagonals already cover the sides of every stroke.
            const float outline = 1.15f;
            // Give descenders and the outline more paint space without moving the row or its hitbox.
            float textOverhang = row.height * 0.12f + outline;
            var textRect = new Rect(row.x, row.y - textOverhang, row.width, row.height + 2f * textOverhang);
            for (int i = 0; i < 4; i++)
                CrispLabel(new Rect(textRect.x + ((i & 1) == 0 ? -outline : outline), textRect.y + (i < 2 ? -outline : outline),
                    textRect.width, textRect.height), label, _titleOptionStyle);
            GUI.contentColor = new Color(1f, 1f, 1f, opacity);
            CrispLabel(textRect, label, _titleOptionStyle);
            GUI.contentColor = previousColor;
        }

        private bool DrawTitleSubButton(Rect rect, int row, string label) =>
            DrawTitleSubButtonCore(rect, label, _titleSubSelection == row);

        // The focus marker sits in the margin: a "› " prefix widened the label and made it jump.
        private bool DrawTitleSubButtonCore(Rect rect, string label, bool focused)
        {
            bool clicked = DrawInventoryButton(rect, label, focused);
            if (focused) DrawHudFocusMarker(rect);
            return clicked;
        }

        private void DrawTitleCollection(float width, float height)
        {
            bool manual = _titlePage == TitlePage.Manual;
            var panel = new Rect(12f, 10f, width - 24f, height - 20f);
            DrawHudPanel(panel);
            var content = WindowDesignSystem.Content(panel, footer: true);
            // Header and manual controls are HUD controls outside the GUILayout area, so they are
            // crisp; the Back button is as wide as its label (a fixed 104 px clipped "Voltar [key]").
            const float backWidth = 64f; // the animated door, no text
            var header = new Rect(content.x, content.y, content.width, SettingsRowHeight);
            HudFormLabel(new Rect(header.x, header.y, header.width - backWidth - 8f, header.height),
                manual ? T("Game Manual (English)", "Manual do jogo (em inglês)") : T("Portrait Gallery", "Galeria de retratos"));
            var backRect = new Rect(header.xMax - backWidth, header.y, backWidth, header.height);
            bool back = HudFormButton(backRect, string.Empty, confirmSound: false);
            DrawDoorIcon(backRect);
            if (back)
            {
                BackFromTitlePage();
                return;
            }
            if (Event.current.type == EventType.Repaint)
                DrawHudFill(new Rect(content.x, header.yMax + 2f, content.width, 1f), new Color(HudGold.r, HudGold.g, HudGold.b, 0.55f));
            float top = header.yMax + 8f;
            if (manual)
            {
                var controls = new Rect(content.x, top, content.width, SettingsRowHeight);
                bool previousEnabled = GUI.enabled;
                GUI.enabled = previousEnabled && _manualPage > 1;
                if (HudFormButton(new Rect(controls.x, controls.y, 40f, controls.height), "‹", confirmSound: false)) ChangeManualPage(-1);
                GUI.enabled = previousEnabled;
                var counterBox = new Rect(controls.x + 46f, controls.y + 2f, 84f, controls.height - 4f);
                if (Event.current.type == EventType.Repaint)
                {
                    DrawHudFill(counterBox, HudFillDark);
                    DrawHudBorder(counterBox, new Color(HudGold.r, HudGold.g, HudGold.b, 0.48f), 1f);
                }
                _galleryCounterStyle ??= new GUIStyle(_bodyStyle) { alignment = TextAnchor.MiddleCenter, wordWrap = false, padding = new RectOffset() };
                DrawInventoryText(counterBox, $"{_manualPage} / {ManualPageCount}", _galleryCounterStyle);
                GUI.enabled = previousEnabled && _manualPage < ManualPageCount;
                if (HudFormButton(new Rect(controls.x + 136f, controls.y, 40f, controls.height), "›", confirmSound: false)) ChangeManualPage(1);
                GUI.enabled = previousEnabled;
                bool zoom = HudFormToggle(new Rect(controls.x + 190f, controls.y, 180f, controls.height), T("Zoom", "Ampliar"), _manualZoom);
                if (zoom != _manualZoom) { _manualZoom = zoom; _titleImageScroll = Vector2.zero; }
                top = controls.yMax + 6f;
            }
            // Plain rectangles (no GUILayout area): the gallery labels and buttons stay crisp.
            var area = new Rect(content.x, top, content.width, Mathf.Max(1f, content.yMax - top));
            if (manual) DrawManualPage(area, StreamImage($"Manual/Page-{_manualPage:00}.jpg"));
            else DrawGalleryCollection(area);
        }

        private static Rect FitManualPage(Rect viewport, Vector2 imageSize)
        {
            float scale = Mathf.Min(viewport.width / Mathf.Max(1f,imageSize.x), viewport.height / Mathf.Max(1f,imageSize.y));
            Vector2 size=imageSize*Mathf.Max(0f,scale);
            return new Rect(viewport.center-size*.5f,size);
        }

        private void DrawManualPage(Rect viewport, Texture2D image)
        {
            // Uses the space left by the actual header/control rows.
            viewport=new Rect(viewport.x+8f,viewport.y+8f,Mathf.Max(1f,viewport.width-16f),Mathf.Max(1f,viewport.height-16f));
            if(!image) return;
            var fitted=FitManualPage(viewport,new Vector2(image.width,image.height));
            if(!_manualZoom)
            {
                GUI.DrawTexture(fitted,image,ScaleMode.ScaleToFit);
                if (Event.current.type == EventType.Repaint)
                    DrawHudBorder(new Rect(fitted.x - 1f, fitted.y - 1f, fitted.width + 2f, fitted.height + 2f),
                        new Color(0.76f, 0.61f, 0.32f, 0.70f), 1f);
                return;
            }
            Vector2 enlarged=fitted.size*1.8f;
            // Leave room for both scrollbars; every edge remains reachable in zoom.
            var content=new Rect(0f,0f,Mathf.Max(viewport.width-20f,enlarged.x),Mathf.Max(viewport.height-20f,enlarged.y));
            _titleImageScroll.y = ScrollMenuWithStick(viewport, _titleImageScroll.y,
                content.height - viewport.height + (content.width > viewport.width ? 20f : 0f), 0f);
            _titleImageScroll=GUI.BeginScrollView(viewport,_titleImageScroll,content);
            GUI.DrawTexture(new Rect(content.center-enlarged*.5f,enlarged),image,ScaleMode.ScaleToFit);
            GUI.EndScrollView();
        }
    }
}
