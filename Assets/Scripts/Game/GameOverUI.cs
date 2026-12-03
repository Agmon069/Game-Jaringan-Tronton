using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace DiepMultiplayer
{
    public class GameOverUI : MonoBehaviour
    {
        [Header("UI References")]
        public GameObject panel;
        public TMP_Text titleText;
        public TMP_Text killerText;
        public TMP_Text statsText;
        public Button respawnButton;
        public Button spectateButton;
        public Button exitButton;
        public Button optionButton;

        [Header("Spectator HUD")]
        public GameObject spectateHudPanel;
        public TMP_Text spectateTargetText;
        public Button spectatePrevButton;
        public Button spectateNextButton;
        public Button spectateMenuButton;

        public bool IsVisible => (panel != null && panel.activeSelf);

        private bool buttonsInitialized = false;
        private string lastEliminatedReason = "Ledakan Bom Waktu!";

        private void Awake()
        {
            InitButtons();
            ApplySpaciousModalLayout();
        }

        private void ApplySpaciousModalLayout()
        {
            if (panel != null && panel.TryGetComponent(out RectTransform prt) && prt.sizeDelta.y < 560f)
            {
                prt.sizeDelta = new Vector2(720f, 580f);
            }

            ConfigureLabelRect(titleText, new Vector2(0f, 218f), new Vector2(640f, 52f), 24f, 38f, false);
            ConfigureLabelRect(killerText, new Vector2(0f, 162f), new Vector2(640f, 34f), 15f, 21f, false);
            ConfigureLabelRect(statsText, new Vector2(0f, 62f), new Vector2(620f, 148f), 14f, 19f, true);

            ConfigureButtonRect(respawnButton, new Vector2(0f, -62f), new Vector2(380f, 52f));
            ConfigureButtonRect(spectateButton, new Vector2(0f, -62f), new Vector2(380f, 52f));
            ConfigureButtonRect(optionButton, new Vector2(0f, -132f), new Vector2(380f, 52f));
            ConfigureButtonRect(exitButton, new Vector2(0f, -202f), new Vector2(380f, 52f));
        }

        private void ConfigureLabelRect(TMP_Text label, Vector2 pos, Vector2 size, float minPt, float maxPt, bool multiline)
        {
            if (label == null) return;
            RectTransform rt = label.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchoredPosition = pos;
                rt.sizeDelta = size;
            }
            label.enableAutoSizing = true;
            label.fontSizeMin = minPt;
            label.fontSizeMax = maxPt;
            label.textWrappingMode = multiline ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            label.alignment = TextAlignmentOptions.Center;
        }

        private void ConfigureButtonRect(Button btn, Vector2 pos, Vector2 size)
        {
            if (btn == null) return;
            RectTransform rt = btn.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchoredPosition = pos;
                rt.sizeDelta = size;
            }
        }

        private void InitButtons()
        {
            ApplySpaciousModalLayout();
            if (buttonsInitialized) return;

            if (respawnButton != null)
            {
                respawnButton.onClick.RemoveAllListeners();
                respawnButton.onClick.AddListener(OnRestartClicked);
                EnsureWhiteLabel(respawnButton, "RESTART");
            }

            if (spectateButton != null)
            {
                spectateButton.onClick.RemoveAllListeners();
                spectateButton.onClick.AddListener(OnSpectateClicked);
                EnsureWhiteLabel(spectateButton, "SPECTATE");
            }

            if (exitButton != null)
            {
                exitButton.onClick.RemoveAllListeners();
                exitButton.onClick.AddListener(OnExitClicked);
                EnsureWhiteLabel(exitButton, "MAIN MENU");
            }

            if (optionButton != null)
            {
                optionButton.onClick.RemoveAllListeners();
                optionButton.onClick.AddListener(OnOptionClicked);
                EnsureWhiteLabel(optionButton, "OPTION");
            }

            if (spectatePrevButton != null)
            {
                spectatePrevButton.onClick.RemoveAllListeners();
                spectatePrevButton.onClick.AddListener(() =>
                {
                    if (GameManager.Instance != null) GameManager.Instance.CycleSpectateTarget(-1);
                });
            }

            if (spectateNextButton != null)
            {
                spectateNextButton.onClick.RemoveAllListeners();
                spectateNextButton.onClick.AddListener(() =>
                {
                    if (GameManager.Instance != null) GameManager.Instance.CycleSpectateTarget(1);
                });
            }

            if (spectateMenuButton != null)
            {
                spectateMenuButton.onClick.RemoveAllListeners();
                spectateMenuButton.onClick.AddListener(() =>
                {
                    ReopenEliminatedModalFromSpectate(0);
                });
            }

            SetSpectateHudVisible(false);
            buttonsInitialized = true;
        }

        private void EnsureWhiteLabel(Button btn, string text)
        {
            if (btn == null) return;
            TMP_Text btnText = btn.GetComponentInChildren<TMP_Text>(true);
            if (btnText != null)
            {
                btnText.text = text;
                btnText.color = Color.white;
            }
        }

        public void Show(string killerName, int kills)
        {
            InitButtons();
            SetSpectateHudVisible(false);

            if (panel != null) panel.SetActive(true);
            else gameObject.SetActive(true);

            if (titleText != null)
            {
                titleText.text = "GAME OVER";
                titleText.color = new Color(1f, 0.25f, 0.2f);
            }

            if (killerText != null)
            {
                killerText.text = "Dikalahkan oleh: <color=#FF4444>" + killerName + "</color>";
            }

            if (statsText != null)
            {
                statsText.text = "Total Kills: <color=#FFD700>" + kills + "</color>";
            }

            if (respawnButton != null)
            {
                respawnButton.gameObject.SetActive(true);
                EnsureWhiteLabel(respawnButton, "RESTART");
            }

            if (spectateButton != null)
            {
                spectateButton.gameObject.SetActive(false);
            }
        }

        public void ShowBombTagEliminated(string reason, int survivorsRemaining)
        {
            InitButtons();
            lastEliminatedReason = reason;
            SetSpectateHudVisible(false);

            if (panel != null) panel.SetActive(true);
            else gameObject.SetActive(true);

            if (titleText != null)
            {
                titleText.text = "TERELIMINASI!";
                titleText.color = new Color(1f, 0.3f, 0.2f);
            }

            if (killerText != null)
            {
                killerText.text = reason;
            }

            if (statsText != null)
            {
                statsText.text = $"Sisa Pemain Bertahan: <color=#00F0FF>{survivorsRemaining}</color>\nTidak bisa respawn — tonton sisa pertandingan!";
            }

            // Pemain yang sudah meledak TIDAK boleh restart/respawn selama ronde Bomb Tag berlangsung
            if (respawnButton != null)
            {
                respawnButton.gameObject.SetActive(false);
            }

            if (spectateButton != null)
            {
                spectateButton.gameObject.SetActive(true);
                EnsureWhiteLabel(spectateButton, "SPECTATE");
            }
        }

        public void ReopenEliminatedModalFromSpectate(int survivorsRemaining)
        {
            if (survivorsRemaining <= 0 && GameManager.Instance != null)
            {
                survivorsRemaining = GameManager.Instance.GetLivingCombatants().Count;
            }
            ShowBombTagEliminated(lastEliminatedReason, Mathf.Max(1, survivorsRemaining));
        }

        public void ShowBombTagWinner(string winnerName, bool isLocalWinner)
        {
            InitButtons();
            SetSpectateHudVisible(false);

            if (panel != null) panel.SetActive(true);
            else gameObject.SetActive(true);

            if (titleText != null)
            {
                titleText.text = isLocalWinner ? "KAMU MENANG!" : "RONDE SELESAI";
                titleText.color = isLocalWinner ? new Color(0.15f, 1f, 0.45f) : new Color(1f, 0.85f, 0.1f);
            }

            if (killerText != null)
            {
                killerText.text = "Pemenang Terakhir: <color=#00F0FF>" + winnerName + "</color>";
            }

            if (statsText != null)
            {
                statsText.text = isLocalWinner
                    ? "<color=#00FF88>Selamat! Kamu bertahan terakhir dari ledakan bom!</color>"
                    : "Mode Bomb Tag selesai.";
            }

            if (spectateButton != null)
            {
                spectateButton.gameObject.SetActive(false);
            }

            if (respawnButton != null)
            {
                bool canRestart = !Photon.Pun.PhotonNetwork.IsConnected || Photon.Pun.PhotonNetwork.IsMasterClient;
                respawnButton.gameObject.SetActive(canRestart);
                EnsureWhiteLabel(respawnButton, "MAIN LAGI");
            }
        }

        public void ShowDancingLineResult(string title, string details, bool isLocalWinner)
        {
            InitButtons();
            SetSpectateHudVisible(false);

            if (panel != null) panel.SetActive(true);
            else gameObject.SetActive(true);

            if (titleText != null)
            {
                titleText.text = title;
                titleText.color = isLocalWinner ? new Color(0.18f, 1f, 0.55f) : new Color(1f, 0.35f, 0.3f);
            }

            if (killerText != null)
            {
                bool solo = DancingLineModeController.Instance != null && DancingLineModeController.Instance.isSingleplayerMode;
                killerText.text = solo ? "DANCING LINE SINGLEPLAYER" : "DANCING LINE 2P SPLIT SCREEN";
            }

            if (statsText != null)
            {
                statsText.text = details;
            }

            if (spectateButton != null)
            {
                spectateButton.gameObject.SetActive(false);
            }

            if (respawnButton != null)
            {
                bool canRestart = !Photon.Pun.PhotonNetwork.IsConnected || Photon.Pun.PhotonNetwork.IsMasterClient;
                respawnButton.gameObject.SetActive(canRestart);
                EnsureWhiteLabel(respawnButton, "MAIN LAGI");
            }
        }

        public void SetSpectateHudVisible(bool visible)
        {
            if (spectateHudPanel != null)
            {
                spectateHudPanel.SetActive(visible);
            }
        }

        public void UpdateSpectateTarget(string targetName, bool hasBomb, int survivorsRemaining)
        {
            if (spectateTargetText != null)
            {
                string bombTag = hasBomb ? "  <color=#FF4444>[BAWA BOM]</color>" : "";
                spectateTargetText.text = $"SPECTATING: <color=#00F0FF>{targetName}</color>{bombTag}   |   HIDUP: {survivorsRemaining}\n<size=14><color=#B8C8DF>[A / D] Ganti Pemain   |   [ESC / MENU] Opsi</color></size>";
            }
        }

        public void Hide()
        {
            if (OptionsPanelUI.Instance != null)
            {
                OptionsPanelUI.Instance.CloseOptions();
            }

            SetSpectateHudVisible(false);

            if (panel != null) panel.SetActive(false);
            else gameObject.SetActive(false);
        }

        private void OnSpectateClicked()
        {
            if (OptionsPanelUI.Instance != null)
            {
                OptionsPanelUI.Instance.CloseOptions();
            }

            if (panel != null) panel.SetActive(false);

            if (GameManager.Instance != null)
            {
                GameManager.Instance.StartSpectating();
            }
            else
            {
                SetSpectateHudVisible(true);
            }
        }

        private void OnRestartClicked()
        {
            // Hard guard: tidak boleh restart di tengah ronde Bomb Tag
            if (GameManager.IsBombTagMode && GameManager.Instance != null && !GameManager.Instance.bombTagMatchEnded)
            {
                return;
            }

            Hide();
            if (GameManager.Instance != null)
            {
                if (GameManager.IsDancingLineMode)
                {
                    GameManager.Instance.RequestRestartDancingLineMatch();
                }
                else if (GameManager.IsBombTagMode)
                {
                    GameManager.Instance.RequestRestartBombTagMatch();
                }
                else
                {
                    GameManager.Instance.RespawnLocalPlayer();
                }
            }
        }

        private void OnOptionClicked()
        {
            if (OptionsPanelUI.Instance != null)
            {
                OptionsPanelUI.Instance.OpenOptions();
            }
        }

        private void OnExitClicked()
        {
            Hide();
            if (GameManager.Instance != null)
            {
                GameManager.Instance.LeaveGameToLobby();
            }
        }
    }
}
