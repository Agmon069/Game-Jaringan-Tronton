using System;
using System.Collections.Generic;
using Photon.Pun;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace DiepMultiplayer
{
    /// <summary>
    /// Controls interactive navigation, live online status, Create Room steppers,
    /// preview carousel / 3D turntable, and modal panels in Lobby Scene.
    /// All visual references are serialized in Hierarchy so the scene can be freely edited.
    /// </summary>
    public class LobbyUIController : MonoBehaviour
    {
        [Serializable]
        public class MainMenuEntry
        {
            public string id;
            public Button button;
            public Image innerFillImage;
            public Image frameImage;
            public GameObject activeIndicatorBar;
            public TMP_Text labelText;
            [TextArea] public string footerHint;
            public int previewSlideIndex;
        }

        [Serializable]
        public class RoomTabEntry
        {
            public Button button;
            public Image fillImage;
            public TMP_Text labelText;
            public CanvasGroup targetCardGroup;
        }

        [Header("Core References")]
        public ManajerJaringan manajerJaringan;
        public TMP_Text footerHintText;

        [Header("Header & Logo Variants")]
        public GameObject menuHeroLogoObject;
        public GameObject subHeaderBarObject;
        public GameObject onlineStatusRoot;
        public Image onlineDotImage;
        public TMP_Text onlineStatusLabel;
        public TMP_Text onlinePlayersCountText;

        [Header("Main Menu Entries (Order: Top to Bottom)")]
        public List<MainMenuEntry> mainMenuEntries = new List<MainMenuEntry>();
        public Color selectedFillColor = new Color(0.91f, 0.94f, 0.98f, 1f);
        public Color selectedTextColor = new Color(0.09f, 0.12f, 0.18f, 1f);
        public Color normalFillColor = new Color(0.11f, 0.15f, 0.25f, 0.92f);
        public Color normalTextColor = Color.white;

        [Header("Preview Carousel & 3D Showcase")]
        public Transform showcaseTurntable;
        public float turntableSpinSpeed = 22f;
        public List<GameObject> showcaseSlides = new List<GameObject>();
        public List<string> slideCaptions = new List<string>
        {
            "Race with your friends!",
            "Tron Mode: Jebak lawan dengan Light Trail!",
            "Bomb Tag: Hindari ledakan bom!",
            "Power-Up: Shield, Speed Up & Length Up!"
        };
        public TMP_Text previewCaptionText;
        public List<Button> previewDotButtons = new List<Button>();
        public List<Image> previewDotImages = new List<Image>();
        public float autoCycleInterval = 4.5f;

        [Header("Room Hub Tabs")]
        public List<RoomTabEntry> roomTabs = new List<RoomTabEntry>();

        [Header("Create Room Steppers (Synced with ManajerJaringan)")]
        public Button maxPlayerPrevBtn;
        public Button maxPlayerNextBtn;
        public TMP_Text maxPlayerValueText;

        public Button mapPrevBtn;
        public Button mapNextBtn;
        public TMP_Text mapValueText;
        public List<string> mapOptions = new List<string> { "Random", "Grid Arena", "Neon City" };

        public Button modePrevBtn;
        public Button modeNextBtn;
        public TMP_Text modeValueText;
        public List<string> modeOptions = new List<string> { "Tron", "Bomb Tag", "Dancing Line" };

        [Header("Dancing Line Steppers")]
        public GameObject maxPlayersRow;
        public GameObject mapRow;
        public GameObject songFilterRow;
        public GameObject songSelectRow;
        public TMP_Text dancingLineInfoText;

        public Button songFilterPrevBtn;
        public Button songFilterNextBtn;
        public TMP_Text songFilterValueText;
        public List<string> songFilterOptions = new List<string> { "Semua Lagu", "Non-Copyright", "Copyright" };

        public Button songPrevBtn;
        public Button songNextBtn;
        public TMP_Text songValueText;

        [Header("Modals")]
        public GameObject tutorialBackdrop;
        public Button tutorialCloseButton;
        public Button tutorialOkButton;

        public GameObject copyrightWarningBackdrop;
        public Button copyrightConfirmButton;
        public Button copyrightCancelButton;
        public Button copyrightCloseButton;
        public TMP_Text copyrightWarningBodyText;

        [Header("Room Sub-Header & Pagination Buttons")]
        public Button roomBackButton;
        public Button roomRefreshButton;
        public Button roomPrevPageButton;
        public Button roomNextPageButton;
        public Button joinRandomJoinButton;
        public Button createRoomSubmitButton;

        private int selectedMenuIndex = 0;
        private int activeSlideIndex = 0;
        private int activeRoomTabIndex = 0;
        private float slideTimer = 0f;
        private float statusRefreshTimer = 0f;

        private int currentMaxPlayersIdx = 0; // maps to dropdown 0..4 => 2..6 players
        private int dancingLineMaxPlayers = 1; // 1 = Singleplayer, 2 = 2P Split Screen
        private int currentMapIdx = 0;
        private int currentModeIdx = 0;
        private int currentSongFilterIdx = 0; // 0 = All, 1 = NonCopyright, 2 = Copyright
        private int currentSongIdx = 0;
        private int pendingDancingLineModeIdx = -1;
        private bool hasConfirmedDancingLineCopyright = false;
        private DancingLineSongCatalog songCatalog;
        private List<DancingLineSongEntry> filteredSongs = new List<DancingLineSongEntry>();

        public static LobbyUIController Instance { get; private set; }

        private void Awake()
        {
            Instance = this;
            if (manajerJaringan == null)
                manajerJaringan = FindFirstObjectByType<ManajerJaringan>();

            BindEvents();
            SyncInitialSteppers();
            RefreshMainMenuVisuals();
            SelectRoomTab(0);
            SetPreviewSlide(0);
            RefreshOnlineStatus();
        }

        private Action pendingCustomConfirmAction;

        /// <summary>
        /// Displays the copyright warning modal before confirming Dancing Line selection.
        /// Returns true if confirmation modal was opened; returns false if already confirmed or modal missing.
        /// </summary>
        public bool RequestDancingLineCopyrightWarning(Action onConfirm)
        {
            if (hasConfirmedDancingLineCopyright || copyrightWarningBackdrop == null)
                return false;

            pendingCustomConfirmAction = onConfirm;
            if (copyrightWarningBodyText != null)
            {
                copyrightWarningBodyText.text =
                    "PERHATIAN COPYRIGHT!\n\n" +
                    "Beberapa lagu pada mode Dancing Line berlisensi/copyright.\n" +
                    "Jika Anda merekam atau melakukan live-streaming (YouTube / Twitch / TikTok), aktifkan filter Non-Copyright (seperti lagu bebas hak cipta) atau matikan musik game.\n\n" +
                    "Mode ini mendukung Singleplayer (1P) dan Split Screen (maks. 2 Pemain). Lanjutkan memilih Dancing Line?";
            }
            copyrightWarningBackdrop.SetActive(true);
            return true;
        }

        private void OnDestroy()
        {
            if (manajerJaringan != null)
            {
                manajerJaringan.OnActivePanelChanged -= HandleActivePanelChanged;
            }
        }

        private void BindEvents()
        {
            if (manajerJaringan != null)
            {
                manajerJaringan.OnActivePanelChanged -= HandleActivePanelChanged;
                manajerJaringan.OnActivePanelChanged += HandleActivePanelChanged;
            }

            // Main Menu pointer hover & selection
            for (int i = 0; i < mainMenuEntries.Count; i++)
            {
                int idx = i;
                MainMenuEntry entry = mainMenuEntries[i];
                if (entry == null || entry.button == null) continue;

                AddHoverListener(entry.button.gameObject, () => SelectMainMenuIndex(idx, false));
            }

            // Preview carousel dots
            for (int i = 0; i < previewDotButtons.Count; i++)
            {
                int idx = i;
                if (previewDotButtons[i] != null)
                {
                    previewDotButtons[i].onClick.AddListener(() =>
                    {
                        PlayClick();
                        SetPreviewSlide(idx);
                        slideTimer = 0f;
                    });
                }
            }

            // Room Hub Tabs
            for (int i = 0; i < roomTabs.Count; i++)
            {
                int idx = i;
                if (roomTabs[i] != null && roomTabs[i].button != null)
                {
                    roomTabs[i].button.onClick.AddListener(() =>
                    {
                        PlayClick();
                        SelectRoomTab(idx);
                    });
                }
            }

            // Steppers
            if (maxPlayerPrevBtn != null) maxPlayerPrevBtn.onClick.AddListener(() => StepMaxPlayers(-1));
            if (maxPlayerNextBtn != null) maxPlayerNextBtn.onClick.AddListener(() => StepMaxPlayers(1));
            if (mapPrevBtn != null) mapPrevBtn.onClick.AddListener(() => StepMap(-1));
            if (mapNextBtn != null) mapNextBtn.onClick.AddListener(() => StepMap(1));
            if (modePrevBtn != null) modePrevBtn.onClick.AddListener(() => StepMode(-1));
            if (modeNextBtn != null) modeNextBtn.onClick.AddListener(() => StepMode(1));
            if (songFilterPrevBtn != null) songFilterPrevBtn.onClick.AddListener(() => StepSongFilter(-1));
            if (songFilterNextBtn != null) songFilterNextBtn.onClick.AddListener(() => StepSongFilter(1));
            if (songPrevBtn != null) songPrevBtn.onClick.AddListener(() => StepSong(-1));
            if (songNextBtn != null) songNextBtn.onClick.AddListener(() => StepSong(1));

            // Tutorial & Copyright Warning Modals
            if (tutorialCloseButton != null && tutorialCloseButton.onClick.GetPersistentEventCount() == 0)
                tutorialCloseButton.onClick.AddListener(CloseTutorial);
            if (tutorialOkButton != null && tutorialOkButton.onClick.GetPersistentEventCount() == 0)
                tutorialOkButton.onClick.AddListener(CloseTutorial);
            if (tutorialBackdrop != null) tutorialBackdrop.SetActive(false);

            if (copyrightConfirmButton != null)
                copyrightConfirmButton.onClick.AddListener(ConfirmDancingLineCopyright);
            if (copyrightCancelButton != null)
                copyrightCancelButton.onClick.AddListener(CancelDancingLineCopyright);
            if (copyrightCloseButton != null)
                copyrightCloseButton.onClick.AddListener(CancelDancingLineCopyright);
            if (copyrightWarningBackdrop != null) copyrightWarningBackdrop.SetActive(false);

            // Pagination & Refresh fallback helpers (avoid double firing when Inspector already has persistent events)
            if (roomBackButton != null && manajerJaringan != null && roomBackButton.onClick.GetPersistentEventCount() == 0)
            {
                roomBackButton.onClick.AddListener(() => manajerJaringan.OnBackToMainMenuClicked());
            }
            if (roomRefreshButton != null && manajerJaringan != null && roomRefreshButton.onClick.GetPersistentEventCount() == 0)
            {
                roomRefreshButton.onClick.AddListener(() => manajerJaringan.RefreshRoomList());
            }
            if (roomPrevPageButton != null && manajerJaringan != null && roomPrevPageButton.onClick.GetPersistentEventCount() == 0)
            {
                roomPrevPageButton.onClick.AddListener(() => manajerJaringan.PrevRoomPage());
            }
            if (roomNextPageButton != null && manajerJaringan != null && roomNextPageButton.onClick.GetPersistentEventCount() == 0)
            {
                roomNextPageButton.onClick.AddListener(() => manajerJaringan.NextRoomPage());
            }
        }

        private void SyncInitialSteppers()
        {
            if (modeOptions.Count < 3)
            {
                modeOptions = new List<string> { "Tron", "Bomb Tag", "Dancing Line" };
            }

            if (manajerJaringan != null && manajerJaringan.DropdownGameMode != null &&
                manajerJaringan.DropdownGameMode.options.Count < 3)
            {
                manajerJaringan.DropdownGameMode.ClearOptions();
                manajerJaringan.DropdownGameMode.AddOptions(new List<string>(modeOptions));
            }

            if (manajerJaringan != null && manajerJaringan.DropdownMaxPlayer != null)
            {
                currentMaxPlayersIdx = Mathf.Clamp(manajerJaringan.DropdownMaxPlayer.value, 0, Mathf.Max(0, manajerJaringan.DropdownMaxPlayer.options.Count - 1));
            }

            if (manajerJaringan != null && manajerJaringan.DropdownMap != null)
            {
                currentMapIdx = Mathf.Clamp(manajerJaringan.DropdownMap.value, 0, Mathf.Max(0, mapOptions.Count - 1));
            }
            else
            {
                string savedMap = PlayerPrefs.GetString(ManajerJaringan.PrefMapKey, "Random");
                int found = mapOptions.IndexOf(savedMap);
                currentMapIdx = found >= 0 ? found : 0;
            }

            if (manajerJaringan != null && manajerJaringan.DropdownGameMode != null)
            {
                currentModeIdx = Mathf.Clamp(manajerJaringan.DropdownGameMode.value, 0, Mathf.Max(0, modeOptions.Count - 1));
            }
            else
            {
                currentModeIdx = Mathf.Clamp(PlayerPrefs.GetInt(ManajerJaringan.PrefGameModeKey, 0), 0, Mathf.Max(0, modeOptions.Count - 1));
            }

            // Always show Copyright warning before choosing Dancing Line in Lobby
            if (currentModeIdx == (int)GameModeType.DancingLine)
            {
                currentModeIdx = 0;
            }

            songCatalog = Resources.Load<DancingLineSongCatalog>("DancingLineCatalog");
            dancingLineMaxPlayers = Mathf.Clamp(PlayerPrefs.GetInt(ManajerJaringan.PrefDancingLinePlayerCountKey, 1), 1, 2);
            currentSongFilterIdx = Mathf.Clamp(PlayerPrefs.GetInt(ManajerJaringan.PrefCopyrightFilterKey, 0), 0, 2);
            RefreshFilteredSongs(PlayerPrefs.GetString(ManajerJaringan.PrefSongIdKey, "mr_brightside"));

            ApplyStepperTextsAndDropdowns();
        }

        private void StepMaxPlayers(int delta)
        {
            PlayClick();
            if (currentModeIdx == (int)GameModeType.DancingLine)
            {
                dancingLineMaxPlayers = (dancingLineMaxPlayers == 1) ? 2 : 1;
                ApplyStepperTextsAndDropdowns();
                return;
            }
            int count = (manajerJaringan != null && manajerJaringan.DropdownMaxPlayer != null && manajerJaringan.DropdownMaxPlayer.options.Count > 0)
                ? manajerJaringan.DropdownMaxPlayer.options.Count
                : 5;
            currentMaxPlayersIdx = (currentMaxPlayersIdx + delta + count) % count;
            ApplyStepperTextsAndDropdowns();
        }

        private void StepMap(int delta)
        {
            PlayClick();
            if (mapOptions.Count == 0) return;
            currentMapIdx = (currentMapIdx + delta + mapOptions.Count) % mapOptions.Count;
            ApplyStepperTextsAndDropdowns();
        }

        private void StepMode(int delta)
        {
            PlayClick();
            if (modeOptions.Count == 0) return;
            int candidateIdx = (currentModeIdx + delta + modeOptions.Count) % modeOptions.Count;

            if (candidateIdx == (int)GameModeType.DancingLine && !hasConfirmedDancingLineCopyright)
            {
                pendingDancingLineModeIdx = candidateIdx;
                if (RequestDancingLineCopyrightWarning(null))
                {
                    return;
                }
            }

            if (candidateIdx != (int)GameModeType.DancingLine)
            {
                hasConfirmedDancingLineCopyright = false;
            }

            currentModeIdx = candidateIdx;
            if (currentModeIdx == (int)GameModeType.DancingLine)
            {
                currentMaxPlayersIdx = 0; // Lock to 2 players
            }
            ApplyStepperTextsAndDropdowns();
        }

        private void ConfirmDancingLineCopyright()
        {
            PlayClick();
            hasConfirmedDancingLineCopyright = true;
            if (copyrightWarningBackdrop != null)
                copyrightWarningBackdrop.SetActive(false);

            Action custom = pendingCustomConfirmAction;
            pendingCustomConfirmAction = null;
            if (custom != null)
            {
                pendingDancingLineModeIdx = -1;
                custom.Invoke();
                return;
            }

            currentModeIdx = pendingDancingLineModeIdx >= 0
                ? pendingDancingLineModeIdx
                : (int)GameModeType.DancingLine;
            pendingDancingLineModeIdx = -1;
            currentMaxPlayersIdx = 0; // Lock strictly to 2 players
            ApplyStepperTextsAndDropdowns();
        }

        private void CancelDancingLineCopyright()
        {
            PlayClick();
            pendingDancingLineModeIdx = -1;
            pendingCustomConfirmAction = null;
            hasConfirmedDancingLineCopyright = false;
            if (copyrightWarningBackdrop != null)
                copyrightWarningBackdrop.SetActive(false);
            ApplyStepperTextsAndDropdowns();
        }

        private void StepSongFilter(int delta)
        {
            PlayClick();
            int count = Mathf.Max(1, songFilterOptions.Count);
            currentSongFilterIdx = (currentSongFilterIdx + delta + count) % count;
            RefreshFilteredSongs(null);
            ApplyStepperTextsAndDropdowns();
        }

        private void StepSong(int delta)
        {
            PlayClick();
            if (filteredSongs.Count <= 1) return;
            currentSongIdx = (currentSongIdx + delta + filteredSongs.Count) % filteredSongs.Count;
            ApplyStepperTextsAndDropdowns();
        }

        private void RefreshFilteredSongs(string preferredSongId)
        {
            if (songCatalog == null)
                songCatalog = Resources.Load<DancingLineSongCatalog>("DancingLineCatalog");

            filteredSongs.Clear();
            if (songCatalog != null)
            {
                filteredSongs = songCatalog.GetFilteredSongs((SongCopyrightFilter)currentSongFilterIdx);
            }

            currentSongIdx = 0;
            if (!string.IsNullOrEmpty(preferredSongId) && filteredSongs.Count > 0)
            {
                int found = filteredSongs.FindIndex(s => s != null && s.songId == preferredSongId);
                if (found >= 0) currentSongIdx = found;
            }
        }

        private void ApplyStepperTextsAndDropdowns()
        {
            bool isDancingLine = currentModeIdx == (int)GameModeType.DancingLine;
            if (isDancingLine)
            {
                currentMaxPlayersIdx = 0;
                dancingLineMaxPlayers = Mathf.Clamp(dancingLineMaxPlayers, 1, 2);
                PlayerPrefs.SetInt(ManajerJaringan.PrefDancingLinePlayerCountKey, dancingLineMaxPlayers);
            }

            int playerNum = currentMaxPlayersIdx + 2;
            if (maxPlayerValueText != null)
            {
                maxPlayerValueText.text = isDancingLine
                    ? (dancingLineMaxPlayers == 1 ? "1 (Singleplayer)" : "2 (Split Screen)")
                    : playerNum.ToString();
            }
            if (maxPlayerPrevBtn != null) maxPlayerPrevBtn.interactable = true;
            if (maxPlayerNextBtn != null) maxPlayerNextBtn.interactable = true;

            if (manajerJaringan != null && manajerJaringan.DropdownMaxPlayer != null)
            {
                manajerJaringan.DropdownMaxPlayer.value = currentMaxPlayersIdx;
                manajerJaringan.DropdownMaxPlayer.RefreshShownValue();
            }

            if (mapRow != null) mapRow.SetActive(!isDancingLine);
            if (songFilterRow != null) songFilterRow.SetActive(isDancingLine);
            if (songSelectRow != null) songSelectRow.SetActive(isDancingLine);
            if (dancingLineInfoText != null) dancingLineInfoText.gameObject.SetActive(isDancingLine);

            if (mapOptions.Count > 0)
            {
                string mName = mapOptions[currentMapIdx];
                if (mapValueText != null) mapValueText.text = mName;
                if (manajerJaringan != null && manajerJaringan.DropdownMap != null && manajerJaringan.DropdownMap.options.Count > currentMapIdx)
                {
                    manajerJaringan.DropdownMap.value = currentMapIdx;
                    manajerJaringan.DropdownMap.RefreshShownValue();
                }
            }

            if (modeOptions.Count > 0)
            {
                string modeName = modeOptions[currentModeIdx];
                if (modeValueText != null) modeValueText.text = modeName;
                if (manajerJaringan != null && manajerJaringan.DropdownGameMode != null && manajerJaringan.DropdownGameMode.options.Count > currentModeIdx)
                {
                    manajerJaringan.DropdownGameMode.value = currentModeIdx;
                    manajerJaringan.DropdownGameMode.RefreshShownValue();
                }
                PlayerPrefs.SetInt(ManajerJaringan.PrefGameModeKey, currentModeIdx);
            }

            if (songFilterValueText != null && songFilterOptions.Count > 0)
            {
                songFilterValueText.text = songFilterOptions[Mathf.Clamp(currentSongFilterIdx, 0, songFilterOptions.Count - 1)];
            }
            PlayerPrefs.SetInt(ManajerJaringan.PrefCopyrightFilterKey, currentSongFilterIdx);

            bool hasSong = filteredSongs.Count > 0;
            if (hasSong)
            {
                currentSongIdx = Mathf.Clamp(currentSongIdx, 0, filteredSongs.Count - 1);
                DancingLineSongEntry entry = filteredSongs[currentSongIdx];
                if (songValueText != null)
                {
                    songValueText.text = entry.title + (entry.isCopyright ? " [©]" : " [Free]");
                }
                if (dancingLineInfoText != null)
                {
                    string copyTag = entry.isCopyright ? "<color=#FFAA44>Lagu Copyright</color>" : "<color=#55FF99>Non-Copyright</color>";
                    string modeScope = dancingLineMaxPlayers == 1 ? "Singleplayer 1P" : "Split Screen 2P";
                    dancingLineInfoText.text = $"{modeScope}  •  {copyTag}  •  {(int)entry.bpm} BPM";
                }
                PlayerPrefs.SetString(ManajerJaringan.PrefSongIdKey, entry.songId);
            }
            else
            {
                if (songValueText != null) songValueText.text = "Tidak ada lagu";
                if (dancingLineInfoText != null)
                {
                    dancingLineInfoText.text = "<color=#FF6688>Filter Non-Copyright kosong! Pilih 'Semua' atau 'Copyright'.</color>";
                }
                PlayerPrefs.SetString(ManajerJaringan.PrefSongIdKey, "");
            }

            if (songPrevBtn != null) songPrevBtn.interactable = filteredSongs.Count > 1;
            if (songNextBtn != null) songNextBtn.interactable = filteredSongs.Count > 1;

            if (createRoomSubmitButton != null)
            {
                createRoomSubmitButton.interactable = !isDancingLine || hasSong;
            }
            PlayerPrefs.Save();
        }

        private void Update()
        {
            if (showcaseTurntable != null)
            {
                showcaseTurntable.Rotate(Vector3.up, turntableSpinSpeed * Time.deltaTime, Space.World);
            }

            if (showcaseSlides.Count > 1 && IsMainMenuVisible())
            {
                slideTimer += Time.deltaTime;
                if (slideTimer >= autoCycleInterval)
                {
                    slideTimer = 0f;
                    SetPreviewSlide((activeSlideIndex + 1) % showcaseSlides.Count);
                }
            }

            statusRefreshTimer += Time.deltaTime;
            if (statusRefreshTimer >= 0.4f)
            {
                statusRefreshTimer = 0f;
                RefreshOnlineStatus();
            }

            HandleKeyboardNavigation();
        }

        private void HandleKeyboardNavigation()
        {
#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            if (IsAnyInputFieldFocused())
            {
                if (kb.escapeKey.wasPressedThisFrame && EventSystem.current != null)
                {
                    EventSystem.current.SetSelectedGameObject(null);
                }
                return;
            }

            // Close modals with Escape
            if (kb.escapeKey.wasPressedThisFrame)
            {
                if (copyrightWarningBackdrop != null && copyrightWarningBackdrop.activeSelf)
                {
                    CancelDancingLineCopyright();
                    return;
                }
                if (tutorialBackdrop != null && tutorialBackdrop.activeSelf)
                {
                    CloseTutorial();
                    return;
                }
                if (OptionsPanelUI.Instance != null && OptionsPanelUI.Instance.optionsBackdrop != null && OptionsPanelUI.Instance.optionsBackdrop.activeSelf)
                {
                    OptionsPanelUI.Instance.CloseOptions();
                    return;
                }
                if (manajerJaringan != null && manajerJaringan.RoomPanel != null && manajerJaringan.RoomPanel.activeInHierarchy)
                {
                    manajerJaringan.OnBackToMainMenuClicked();
                    return;
                }
            }

            if ((copyrightWarningBackdrop != null && copyrightWarningBackdrop.activeSelf) ||
                (tutorialBackdrop != null && tutorialBackdrop.activeSelf) ||
                (OptionsPanelUI.Instance != null && OptionsPanelUI.Instance.optionsBackdrop != null && OptionsPanelUI.Instance.optionsBackdrop.activeSelf))
            {
                return;
            }

            if (IsMainMenuVisible() && mainMenuEntries.Count > 0)
            {
                if (kb.wKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame)
                {
                    PlayClick();
                    SelectMainMenuIndex((selectedMenuIndex - 1 + mainMenuEntries.Count) % mainMenuEntries.Count, true);
                }
                else if (kb.sKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame)
                {
                    PlayClick();
                    SelectMainMenuIndex((selectedMenuIndex + 1) % mainMenuEntries.Count, true);
                }
                else if (kb.aKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame)
                {
                    if (showcaseSlides.Count > 0)
                    {
                        PlayClick();
                        SetPreviewSlide((activeSlideIndex - 1 + showcaseSlides.Count) % showcaseSlides.Count);
                        slideTimer = 0f;
                    }
                }
                else if (kb.dKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame)
                {
                    if (showcaseSlides.Count > 0)
                    {
                        PlayClick();
                        SetPreviewSlide((activeSlideIndex + 1) % showcaseSlides.Count);
                        slideTimer = 0f;
                    }
                }
                else if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
                {
                    TriggerSelectedMainMenu();
                }
            }
            else if (manajerJaringan != null && manajerJaringan.RoomPanel != null && manajerJaringan.RoomPanel.activeInHierarchy && roomTabs.Count > 0)
            {
                if (kb.wKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame)
                {
                    PlayClick();
                    SelectRoomTab((activeRoomTabIndex - 1 + roomTabs.Count) % roomTabs.Count);
                }
                else if (kb.sKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame)
                {
                    PlayClick();
                    SelectRoomTab((activeRoomTabIndex + 1) % roomTabs.Count);
                }
                else if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
                {
                    if (activeRoomTabIndex == 0 && createRoomSubmitButton != null)
                        createRoomSubmitButton.onClick.Invoke();
                    else if (activeRoomTabIndex == 1 && joinRandomJoinButton != null)
                        joinRandomJoinButton.onClick.Invoke();
                    else if (activeRoomTabIndex == 2 && roomRefreshButton != null)
                        roomRefreshButton.onClick.Invoke();
                }
            }
#endif
        }

        private bool IsAnyInputFieldFocused()
        {
            if (EventSystem.current == null || EventSystem.current.currentSelectedGameObject == null)
                return false;

            TMP_InputField input = EventSystem.current.currentSelectedGameObject.GetComponent<TMP_InputField>();
            return input != null && input.isFocused;
        }

        private bool IsMainMenuVisible()
        {
            return manajerJaringan != null
                && manajerJaringan.PanelLogin != null
                && manajerJaringan.PanelLogin.activeInHierarchy;
        }

        private void HandleActivePanelChanged(string panelName)
        {
            bool isMainMenu = manajerJaringan != null && manajerJaringan.PanelLogin != null && panelName == manajerJaringan.PanelLogin.name;
            bool isRoomOrSub = !isMainMenu;

            if (menuHeroLogoObject != null) menuHeroLogoObject.SetActive(isMainMenu);
            if (subHeaderBarObject != null) subHeaderBarObject.SetActive(isRoomOrSub);

            if (isMainMenu)
            {
                RefreshMainMenuVisuals();
            }
            else if (manajerJaringan != null && manajerJaringan.RoomPanel != null && panelName == manajerJaringan.RoomPanel.name)
            {
                if (footerHintText != null)
                    footerHintText.text = "Buat room baru, pilih daftar room, atau Join Random untuk langsung bermain.";
                SelectRoomTab(activeRoomTabIndex);
            }
            else if (manajerJaringan != null && manajerJaringan.GamePanel != null && panelName == manajerJaringan.GamePanel.name)
            {
                if (footerHintText != null)
                    footerHintText.text = "Menunggu pemain lain. Host dapat memilih mode Game dan memulai pertandingan.";
            }
        }

        public void SelectMainMenuIndex(int index, bool syncSlide)
        {
            if (mainMenuEntries.Count == 0) return;
            selectedMenuIndex = Mathf.Clamp(index, 0, mainMenuEntries.Count - 1);
            RefreshMainMenuVisuals();

            if (syncSlide && mainMenuEntries[selectedMenuIndex].previewSlideIndex >= 0 && showcaseSlides.Count > 0)
            {
                SetPreviewSlide(mainMenuEntries[selectedMenuIndex].previewSlideIndex % showcaseSlides.Count);
                slideTimer = 0f;
            }
        }

        private void RefreshMainMenuVisuals()
        {
            for (int i = 0; i < mainMenuEntries.Count; i++)
            {
                MainMenuEntry entry = mainMenuEntries[i];
                if (entry == null) continue;

                bool selected = (i == selectedMenuIndex);
                if (entry.activeIndicatorBar != null)
                    entry.activeIndicatorBar.SetActive(selected);

                if (entry.innerFillImage != null)
                    entry.innerFillImage.color = selected ? selectedFillColor : normalFillColor;

                if (entry.labelText != null)
                    entry.labelText.color = selected ? selectedTextColor : normalTextColor;

                if (selected && footerHintText != null && !string.IsNullOrEmpty(entry.footerHint))
                    footerHintText.text = entry.footerHint;
            }
        }

        private void TriggerSelectedMainMenu()
        {
            if (selectedMenuIndex < 0 || selectedMenuIndex >= mainMenuEntries.Count) return;
            MainMenuEntry entry = mainMenuEntries[selectedMenuIndex];
            if (entry != null && entry.button != null && entry.button.interactable)
            {
                entry.button.onClick.Invoke();
            }
        }

        public void SetPreviewSlide(int index)
        {
            if (showcaseSlides.Count > 0)
            {
                activeSlideIndex = Mathf.Clamp(index, 0, showcaseSlides.Count - 1);
                for (int i = 0; i < showcaseSlides.Count; i++)
                {
                    if (showcaseSlides[i] != null)
                        showcaseSlides[i].SetActive(i == activeSlideIndex);
                }
            }
            else
            {
                activeSlideIndex = index;
            }

            if (previewCaptionText != null && activeSlideIndex >= 0 && activeSlideIndex < slideCaptions.Count)
            {
                previewCaptionText.text = slideCaptions[activeSlideIndex];
            }

            for (int i = 0; i < previewDotImages.Count; i++)
            {
                if (previewDotImages[i] != null)
                {
                    previewDotImages[i].color = (i == activeSlideIndex)
                        ? new Color(0.95f, 0.98f, 1f, 1f)
                        : new Color(0.45f, 0.52f, 0.65f, 0.55f);
                }
            }
        }

        public void SelectRoomTab(int index)
        {
            if (roomTabs.Count == 0) return;
            activeRoomTabIndex = Mathf.Clamp(index, 0, roomTabs.Count - 1);

            for (int i = 0; i < roomTabs.Count; i++)
            {
                RoomTabEntry tab = roomTabs[i];
                if (tab == null) continue;
                bool active = (i == activeRoomTabIndex);

                if (tab.fillImage != null)
                    tab.fillImage.color = active ? selectedFillColor : normalFillColor;

                if (tab.labelText != null)
                    tab.labelText.color = active ? selectedTextColor : normalTextColor;

                if (tab.targetCardGroup != null)
                    tab.targetCardGroup.alpha = active ? 1f : 0.88f;
            }

            if (footerHintText != null && manajerJaringan != null && manajerJaringan.RoomPanel != null && manajerJaringan.RoomPanel.activeInHierarchy)
            {
                if (activeRoomTabIndex == 0)
                    footerHintText.text = "Buat room baru dan atur jumlah pemain, map/lagu, serta mode (Tron / Bomb Tag / Dancing Line).";
                else if (activeRoomTabIndex == 1)
                    footerHintText.text = "Masuk ke room acak yang tersedia atau buat room otomatis.";
                else
                    footerHintText.text = "Pilih room dari Daftar Room atau tekan Refresh untuk memperbarui.";
            }
        }

        public void OpenOptions()
        {
            PlayClick();
            if (OptionsPanelUI.Instance != null)
            {
                OptionsPanelUI.Instance.OpenOptions();
            }
        }

        public void OpenTutorial()
        {
            PlayClick();
            if (tutorialBackdrop != null)
            {
                tutorialBackdrop.SetActive(true);
            }
        }

        public void CloseTutorial()
        {
            PlayClick();
            if (tutorialBackdrop != null)
            {
                tutorialBackdrop.SetActive(false);
            }
        }

        private void RefreshOnlineStatus()
        {
            bool connected = manajerJaringan != null && manajerJaringan.IsOnlineConnected();
            bool connecting = PhotonNetwork.IsConnected && !connected;
            int playerCount = manajerJaringan != null ? manajerJaringan.GetOnlinePlayersCount() : 0;

            if (onlineDotImage != null)
            {
                if (connected) onlineDotImage.color = new Color(0.28f, 0.96f, 0.65f, 1f);
                else if (connecting) onlineDotImage.color = new Color(1f, 0.78f, 0.2f, 1f);
                else onlineDotImage.color = new Color(0.65f, 0.70f, 0.78f, 1f);
            }

            if (onlineStatusLabel != null)
            {
                if (connected) onlineStatusLabel.text = "Online";
                else if (connecting) onlineStatusLabel.text = "Connecting";
                else onlineStatusLabel.text = "Offline";
            }

            if (onlinePlayersCountText != null)
            {
                onlinePlayersCountText.text = playerCount + " Player(s) Online";
            }
        }

        private void AddHoverListener(GameObject target, Action onEnter)
        {
            if (target == null || onEnter == null) return;
            EventTrigger trigger = target.GetComponent<EventTrigger>();
            if (trigger == null) trigger = target.AddComponent<EventTrigger>();

            EventTrigger.Entry entry = new EventTrigger.Entry
            {
                eventID = EventTriggerType.PointerEnter
            };
            entry.callback.AddListener(_ => onEnter());
            trigger.triggers.Add(entry);
        }

        private void PlayClick()
        {
            if (SoundManager.Instance != null)
            {
                SoundManager.Instance.PlayButtonClick();
            }
        }
    }
}
