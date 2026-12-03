using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

namespace DiepMultiplayer
{
    public class OptionsPanelUI : MonoBehaviour
    {
        private static OptionsPanelUI _instance;
        public static OptionsPanelUI Instance
        {
            get
            {
                if (_instance == null)
                {
                    CreateOrFindInstance();
                }
                return _instance;
            }
        }

        [Header("Overlay References")]
        public Button lobbyOptionButton;
        public GameObject optionsBackdrop;
        public GameObject optionsPanel;
        public Button closeButton;
        public Button saveCloseButton;

        [Header("Audio Controls")]
        public Slider bgmSlider;
        public TMP_Text bgmValueText;
        public Slider sfxSlider;
        public TMP_Text sfxValueText;
        public Button muteButton;
        public TMP_Text muteButtonText;

        [Header("Display Controls")]
        public Button fullscreenButton;
        public TMP_Text fullscreenButtonText;

        private const string PrefFullscreenKey = "Tron_Fullscreen";
        private const string PrefWindowWidthKey = "Tron_WindowWidth";
        private const string PrefWindowHeightKey = "Tron_WindowHeight";

        private bool listenersBound = false;
        private bool isFullscreenTarget = true;
        private int lastTrackedWindowW = 0;
        private int lastTrackedWindowH = 0;
        private float pendingWindowSaveTimer = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RestoreDisplaySettingsOnBoot()
        {
            if (Application.isEditor) return;
            if (!PlayerPrefs.HasKey(PrefFullscreenKey)) return;

            bool wantFullscreen = PlayerPrefs.GetInt(PrefFullscreenKey, 1) == 1;
            if (wantFullscreen)
            {
                int nativeW = Display.main.systemWidth > 0 ? Display.main.systemWidth : Screen.currentResolution.width;
                int nativeH = Display.main.systemHeight > 0 ? Display.main.systemHeight : Screen.currentResolution.height;
                Screen.SetResolution(nativeW, nativeH, FullScreenMode.FullScreenWindow);
            }
            else
            {
                GetSavedOrDefaultWindowSize(out int winW, out int winH);
                Screen.SetResolution(winW, winH, FullScreenMode.Windowed);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoInitialize()
        {
            CreateOrFindInstance();
        }

        private static void CreateOrFindInstance()
        {
            if (_instance != null) return;

            OptionsPanelUI existing = FindFirstObjectByType<OptionsPanelUI>(FindObjectsInactive.Include);
            if (existing != null)
            {
                _instance = existing;
                return;
            }

            // Fallback only if scene has no OptionsPanelUI in Hierarchy
            GameObject prefab = Resources.Load<GameObject>("OptionsOverlayPrefab");
            if (prefab != null)
            {
                GameObject go = Instantiate(prefab);
                go.name = "OptionsOverlayCanvas";
                _instance = go.GetComponent<OptionsPanelUI>();
            }
        }

        private void Awake()
        {
            _instance = this;
            BindListeners();
        }

        private void Start()
        {
            if (PlayerPrefs.HasKey(PrefFullscreenKey))
            {
                isFullscreenTarget = (PlayerPrefs.GetInt(PrefFullscreenKey, 1) == 1);
            }
            else
            {
                isFullscreenTarget = Screen.fullScreen || Screen.fullScreenMode != FullScreenMode.Windowed;
            }

            lastTrackedWindowW = Screen.width;
            lastTrackedWindowH = Screen.height;

            RefreshSceneMode(SceneManager.GetActiveScene().name);
            SyncUIFromSettings();
            CloseOptions();
        }

        private void Update()
        {
            if (Application.isEditor || isFullscreenTarget || Screen.fullScreenMode != FullScreenMode.Windowed)
                return;

            if (Screen.width != lastTrackedWindowW || Screen.height != lastTrackedWindowH)
            {
                lastTrackedWindowW = Screen.width;
                lastTrackedWindowH = Screen.height;
                pendingWindowSaveTimer = 0.35f;
            }

            if (pendingWindowSaveTimer > 0f)
            {
                pendingWindowSaveTimer -= Time.unscaledDeltaTime;
                if (pendingWindowSaveTimer <= 0f)
                {
                    pendingWindowSaveTimer = -1f;
                    if (lastTrackedWindowW >= 400 && lastTrackedWindowH >= 300)
                    {
                        PlayerPrefs.SetInt(PrefWindowWidthKey, lastTrackedWindowW);
                        PlayerPrefs.SetInt(PrefWindowHeightKey, lastTrackedWindowH);
                        PlayerPrefs.Save();
                    }
                }
            }
        }

        private void OnDestroy()
        {
            if (_instance == this)
            {
                _instance = null;
            }
        }

        private void RefreshSceneMode(string sceneName)
        {
            bool isGameScene = !string.IsNullOrEmpty(sceneName) && sceneName.Contains("Game");
            if (lobbyOptionButton != null)
            {
                // Di GameScene, tombol Option tidak muncul saat bermain (hanya dibuka dari panel Game Over saat mati)
                lobbyOptionButton.gameObject.SetActive(!isGameScene);
            }
        }

        private void BindListeners()
        {
            if (listenersBound) return;

            if (lobbyOptionButton != null)
            {
                lobbyOptionButton.onClick.RemoveAllListeners();
                lobbyOptionButton.onClick.AddListener(ToggleOptions);
            }

            if (closeButton != null)
            {
                closeButton.onClick.RemoveAllListeners();
                closeButton.onClick.AddListener(OnCloseButtonClicked);
            }

            if (saveCloseButton != null)
            {
                saveCloseButton.onClick.RemoveAllListeners();
                saveCloseButton.onClick.AddListener(OnCloseButtonClicked);
            }

            if (bgmSlider != null)
            {
                bgmSlider.onValueChanged.RemoveAllListeners();
                bgmSlider.onValueChanged.AddListener(OnBgmChanged);
            }

            if (sfxSlider != null)
            {
                sfxSlider.onValueChanged.RemoveAllListeners();
                sfxSlider.onValueChanged.AddListener(OnSfxChanged);
            }

            if (muteButton != null)
            {
                muteButton.onClick.RemoveAllListeners();
                muteButton.onClick.AddListener(OnMuteToggled);
            }

            if (fullscreenButton != null)
            {
                fullscreenButton.onClick.RemoveAllListeners();
                fullscreenButton.onClick.AddListener(OnFullscreenToggled);
            }

            listenersBound = true;
        }

        public void OpenOptions()
        {
            BindListeners();
            SyncUIFromSettings();

            if (optionsBackdrop != null) optionsBackdrop.SetActive(true);
            if (optionsPanel != null) optionsPanel.SetActive(true);

            if (SoundManager.Instance != null)
            {
                SoundManager.Instance.PlayButtonClick();
            }
        }

        public void CloseOptions()
        {
            if (optionsPanel != null) optionsPanel.SetActive(false);
            if (optionsBackdrop != null) optionsBackdrop.SetActive(false);
        }

        private void OnCloseButtonClicked()
        {
            if (SoundManager.Instance != null)
            {
                SoundManager.Instance.PlayButtonClick();
            }
            CloseOptions();
        }

        public void ToggleOptions()
        {
            bool currentlyOpen = (optionsBackdrop != null && optionsBackdrop.activeSelf)
                              || (optionsPanel != null && optionsPanel.activeSelf);
            if (currentlyOpen)
            {
                CloseOptions();
            }
            else
            {
                OpenOptions();
            }
        }

        private void SyncUIFromSettings()
        {
            float bgm = SoundManager.Instance != null ? SoundManager.Instance.bgmVolume : PlayerPrefs.GetFloat("Tron_BGM_Volume", 0.45f);
            float sfx = SoundManager.Instance != null ? SoundManager.Instance.sfxVolume : PlayerPrefs.GetFloat("Tron_SFX_Volume", 0.8f);
            bool muted = SoundManager.Instance != null ? SoundManager.Instance.isMuted : (PlayerPrefs.GetInt("Tron_Audio_Muted", 0) == 1);

            if (bgmSlider != null) bgmSlider.SetValueWithoutNotify(bgm);
            if (sfxSlider != null) sfxSlider.SetValueWithoutNotify(sfx);

            UpdateValueLabels(bgm, sfx, muted);
        }

        private void OnBgmChanged(float value)
        {
            if (SoundManager.Instance != null)
            {
                SoundManager.Instance.SetBgmVolume(value);
            }
            float sfx = sfxSlider != null ? sfxSlider.value : 0.8f;
            bool muted = SoundManager.Instance != null && SoundManager.Instance.isMuted;
            UpdateValueLabels(value, sfx, muted);
        }

        private void OnSfxChanged(float value)
        {
            if (SoundManager.Instance != null)
            {
                SoundManager.Instance.SetSfxVolume(value);
            }
            float bgm = bgmSlider != null ? bgmSlider.value : 0.45f;
            bool muted = SoundManager.Instance != null && SoundManager.Instance.isMuted;
            UpdateValueLabels(bgm, value, muted);
        }

        private void OnMuteToggled()
        {
            bool nextMuted = SoundManager.Instance != null ? !SoundManager.Instance.isMuted : !(PlayerPrefs.GetInt("Tron_Audio_Muted", 0) == 1);
            if (SoundManager.Instance != null)
            {
                SoundManager.Instance.SetMuted(nextMuted);
                if (!nextMuted) SoundManager.Instance.PlayButtonClick();
            }
            float bgm = bgmSlider != null ? bgmSlider.value : 0.45f;
            float sfx = sfxSlider != null ? sfxSlider.value : 0.8f;
            UpdateValueLabels(bgm, sfx, nextMuted);
        }

        private void OnFullscreenToggled()
        {
            isFullscreenTarget = !isFullscreenTarget;

            if (isFullscreenTarget)
            {
                if (!Application.isEditor && Screen.fullScreenMode == FullScreenMode.Windowed && Screen.width >= 400 && Screen.height >= 300)
                {
                    PlayerPrefs.SetInt(PrefWindowWidthKey, Screen.width);
                    PlayerPrefs.SetInt(PrefWindowHeightKey, Screen.height);
                }

                int nativeW = Display.main.systemWidth > 0 ? Display.main.systemWidth : Screen.currentResolution.width;
                int nativeH = Display.main.systemHeight > 0 ? Display.main.systemHeight : Screen.currentResolution.height;
                Screen.SetResolution(nativeW, nativeH, FullScreenMode.FullScreenWindow);
                Screen.fullScreen = true;
                PlayerPrefs.SetInt(PrefFullscreenKey, 1);
            }
            else
            {
                GetSavedOrDefaultWindowSize(out int winW, out int winH);
                Screen.fullScreen = false;
                Screen.SetResolution(winW, winH, FullScreenMode.Windowed);
                lastTrackedWindowW = winW;
                lastTrackedWindowH = winH;
                PlayerPrefs.SetInt(PrefFullscreenKey, 0);
            }

            PlayerPrefs.Save();

            if (SoundManager.Instance != null)
            {
                SoundManager.Instance.PlayButtonClick();
            }

            float bgm = bgmSlider != null ? bgmSlider.value : 0.45f;
            float sfx = sfxSlider != null ? sfxSlider.value : 0.8f;
            bool muted = SoundManager.Instance != null && SoundManager.Instance.isMuted;
            UpdateValueLabels(bgm, sfx, muted);
        }

        private static void GetSavedOrDefaultWindowSize(out int width, out int height)
        {
            int sysW = Display.main.systemWidth > 0 ? Display.main.systemWidth : 1920;
            int sysH = Display.main.systemHeight > 0 ? Display.main.systemHeight : 1080;

            int defaultW = Mathf.Clamp(Mathf.RoundToInt(sysW * 0.78f), 800, 1600);
            int defaultH = Mathf.Clamp(Mathf.RoundToInt(defaultW * 9f / 16f), 450, Mathf.Max(540, sysH - 120));

            int savedW = PlayerPrefs.GetInt(PrefWindowWidthKey, 0);
            int savedH = PlayerPrefs.GetInt(PrefWindowHeightKey, 0);

            if (savedW >= 640 && savedH >= 420 && savedW < sysW - 40 && savedH < sysH - 40)
            {
                width = savedW;
                height = savedH;
            }
            else
            {
                width = defaultW;
                height = defaultH;
            }
        }

        private void UpdateValueLabels(float bgm, float sfx, bool muted)
        {
            if (bgmValueText != null)
            {
                bgmValueText.text = Mathf.RoundToInt(bgm * 100f) + "%";
            }

            if (sfxValueText != null)
            {
                sfxValueText.text = Mathf.RoundToInt(sfx * 100f) + "%";
            }

            if (muteButtonText != null)
            {
                muteButtonText.text = muted ? "AUDIO: MUTE" : "AUDIO: AKTIF";
                muteButtonText.color = muted ? new Color(1f, 0.45f, 0.45f) : Color.white;
            }

            if (fullscreenButtonText != null)
            {
                fullscreenButtonText.text = isFullscreenTarget ? "LAYAR: FULLSCREEN" : "LAYAR: WINDOWED";
                fullscreenButtonText.color = Color.white;
            }
        }
    }
}
