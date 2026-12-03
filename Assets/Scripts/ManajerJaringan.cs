
using UnityEngine;
using UnityEngine.UI;
using Photon.Pun;
using Photon.Realtime;
using TMPro;
using System.Collections.Generic;

public class ManajerJaringan : MonoBehaviourPunCallbacks
{
    [Header("Connection Status")]
    public TMP_Text statusKoneksi;

    [Header("Login UI")]
    public TMP_InputField NamaPlayer;
    public GameObject PanelLogin;

    [Header("Room UI")]
    public GameObject RoomPanel;
    public GameObject BuatRoomPanel;
    public GameObject RoomAcakPanel;
    public GameObject DaftarRoomPanel;
    public GameObject GamePanel;

    [Header("Create Room UI")]
    public TMP_InputField InputNamaRoom;
    public TMP_Dropdown DropdownMaxPlayer;
    public TMP_Dropdown DropdownGameMode;
    public TMP_Dropdown DropdownMap;

    [Header("Room List")]
    public Transform ContentRoomList;
    public GameObject DaftarRoomPrefab;
    public TMP_Text RoomListEmptyText;
    public TMP_Text RoomPageText;
    public int roomsPerPage = 5;

    [Header("Neon Ride Lobby Flow")]
    public bool autoConnectOnStart = true;
    public bool unifiedRoomHubMode = false;

    [Header("Game Panel")]
    public TMP_Text RoomInfoText;
    public GameObject TombolMulaiGame;
    public GameObject TombolGantiMode;
    public TMP_Text ModeButtonText;

    public const string GameModePropKey = "GameMode";
    public const string MapPropKey = "Map";
    public const string PingPropKey = "HostPing";
    public const string SongIdPropKey = "SongId";
    public const string SongTitlePropKey = "SongTitle";
    public const string SongCopyrightPropKey = "IsCopyright";
    public const string CopyrightFilterPropKey = "CopyrightFilter";
    public const string PrefGameModeKey = "Tron_SelectedGameMode";
    public const string PrefMapKey = "Tron_SelectedMap";
    public const string PrefSongIdKey = "Tron_SelectedSongId";
    public const string PrefCopyrightFilterKey = "Tron_CopyrightFilter";
    public const string PrefDancingLinePlayerCountKey = "Tron_DancingLinePlayers";
    private const string PrefPlayerNameKey = "Tron_PlayerNickName";
    private const int DancingLineRequiredPlayers = 2;

    [Header("Player List")]
    public GameObject daftarplayerPrefab;
    public GameObject daftarplayerContent;

    public System.Action<string> OnActivePanelChanged;

    private Dictionary<string, RoomInfo> daftarRoom =
        new Dictionary<string, RoomInfo>();

    private Dictionary<int, GameObject> daftarPlayer =
        new Dictionary<int, GameObject>();

    private Dictionary<string, GameObject> entriRoom =
        new Dictionary<string, GameObject>();

    private bool isStartingGame = false;
    private bool openRoomHubAfterJoinLobby = false;
    private int currentRoomPage = 0;
    private string currentActivePanel = "";

    private void Start()
    {
        PhotonNetwork.AutomaticallySyncScene = true;

        InitNicknameField();

        if (PanelLogin != null)
            ActivatePanel(PanelLogin.name);

        if (statusKoneksi != null)
            statusKoneksi.text = "Status Koneksi: Disconnected";

        if (autoConnectOnStart)
        {
            if (!PhotonNetwork.IsConnected)
            {
                PhotonNetwork.NickName = GetOrInitNickname();
                openRoomHubAfterJoinLobby = false;
                PhotonNetwork.ConnectUsingSettings();
            }
            else if (PhotonNetwork.IsConnectedAndReady && !PhotonNetwork.InLobby && !PhotonNetwork.InRoom)
            {
                openRoomHubAfterJoinLobby = false;
                PhotonNetwork.JoinLobby();
            }
        }
    }

    private void Update()
    {
        if (statusKoneksi != null)
        {
            statusKoneksi.text =
                "Status Koneksi: " +
                PhotonNetwork.NetworkClientState;
        }
    }

    private void InitNicknameField()
    {
        if (NamaPlayer == null) return;
        string saved = PlayerPrefs.GetString(PrefPlayerNameKey, "");
        if (string.IsNullOrWhiteSpace(NamaPlayer.text))
        {
            if (string.IsNullOrWhiteSpace(saved))
            {
                saved = "Driver_" + Random.Range(100, 999);
                PlayerPrefs.SetString(PrefPlayerNameKey, saved);
                PlayerPrefs.Save();
            }
            NamaPlayer.text = saved;
        }
    }

    private string GetOrInitNickname()
    {
        string raw = NamaPlayer != null ? NamaPlayer.text.Trim() : "";
        if (string.IsNullOrWhiteSpace(raw))
        {
            raw = PlayerPrefs.GetString(PrefPlayerNameKey, "");
        }
        if (string.IsNullOrWhiteSpace(raw))
        {
            raw = "Driver_" + Random.Range(100, 999);
            if (NamaPlayer != null) NamaPlayer.text = raw;
        }
        PlayerPrefs.SetString(PrefPlayerNameKey, raw);
        PlayerPrefs.Save();
        return raw;
    }

    public int GetOnlinePlayersCount()
    {
        return PhotonNetwork.IsConnected ? PhotonNetwork.CountOfPlayers : 0;
    }

    public bool IsOnlineConnected()
    {
        return PhotonNetwork.IsConnectedAndReady || PhotonNetwork.InLobby || PhotonNetwork.InRoom;
    }

    public string GetActivePanelName()
    {
        return currentActivePanel;
    }

    // LOGIN & MAIN MENU FLOW

    public void OnLoginButtonClicked()
    {
        OnPlayOnlineButtonClicked();
    }

    public void OnPlayOnlineButtonClicked()
    {
        if (DiepMultiplayer.SoundManager.Instance != null)
        {
            DiepMultiplayer.SoundManager.Instance.PlayButtonClick();
        }

        PhotonNetwork.NickName = GetOrInitNickname();

        if (PhotonNetwork.InLobby)
        {
            ActivatePanel(RoomPanel != null ? RoomPanel.name : "");
            UpdateRoomList();
            return;
        }

        openRoomHubAfterJoinLobby = true;

        if (PhotonNetwork.IsConnectedAndReady && !PhotonNetwork.InRoom)
        {
            PhotonNetwork.JoinLobby();
        }
        else if (!PhotonNetwork.IsConnected)
        {
            PhotonNetwork.ConnectUsingSettings();
        }
        else
        {
            TampilkanStatus("Menghubungkan ke server Photon...");
        }
    }

    public void OnBackToMainMenuClicked()
    {
        if (DiepMultiplayer.SoundManager.Instance != null)
        {
            DiepMultiplayer.SoundManager.Instance.PlayButtonClick();
        }

        openRoomHubAfterJoinLobby = false;
        if (PanelLogin != null)
        {
            ActivatePanel(PanelLogin.name);
        }
    }

    public override void OnConnectedToMaster()
    {
        Debug.Log("Berhasil terhubung ke Photon!");
        PhotonNetwork.JoinLobby();
    }

    public override void OnJoinedLobby()
    {
        Debug.Log("Berhasil masuk lobby.");
        UpdateRoomList();

        if (openRoomHubAfterJoinLobby)
        {
            openRoomHubAfterJoinLobby = false;
            if (RoomPanel != null)
            {
                ActivatePanel(RoomPanel.name);
            }
        }
    }

    public override void OnDisconnected(DisconnectCause cause)
    {
        openRoomHubAfterJoinLobby = false;
        Debug.LogWarning("Terputus dari Photon: " + cause);
    }

    // PANEL

    public void ActivatePanel(string panel)
    {
        currentActivePanel = panel;

        bool isRoomHubPanel = RoomPanel != null && panel == RoomPanel.name;
        bool isLegacySubRoomPanel = (BuatRoomPanel != null && panel == BuatRoomPanel.name)
            || (DaftarRoomPanel != null && panel == DaftarRoomPanel.name);

        if (PanelLogin != null)
            PanelLogin.SetActive(panel == PanelLogin.name);

        if (unifiedRoomHubMode)
        {
            bool showHub = isRoomHubPanel || isLegacySubRoomPanel;
            if (RoomPanel != null) RoomPanel.SetActive(showHub);
            if (BuatRoomPanel != null && BuatRoomPanel != RoomPanel) BuatRoomPanel.SetActive(showHub);
            if (DaftarRoomPanel != null && DaftarRoomPanel != RoomPanel) DaftarRoomPanel.SetActive(showHub);
        }
        else
        {
            if (RoomPanel != null)
                RoomPanel.SetActive(isRoomHubPanel);

            if (BuatRoomPanel != null)
                BuatRoomPanel.SetActive(panel == BuatRoomPanel.name);

            if (DaftarRoomPanel != null)
                DaftarRoomPanel.SetActive(panel == DaftarRoomPanel.name);
        }

        if (RoomAcakPanel != null)
            RoomAcakPanel.SetActive(panel == RoomAcakPanel.name);

        if (GamePanel != null)
            GamePanel.SetActive(panel == GamePanel.name);

        OnActivePanelChanged?.Invoke(panel);
    }

    public void CancelButton()
    {
        if (RoomPanel != null && currentActivePanel == RoomPanel.name && PanelLogin != null)
        {
            ActivatePanel(PanelLogin.name);
            return;
        }

        if (RoomPanel != null)
        {
            ActivatePanel(RoomPanel.name);
        }
    }

    public void OnCancelButtonClicked()
    {
        CancelButton();
    }

    // CREATE ROOM

    public void CreateRoom()
    {
        string namaRoom = InputNamaRoom != null
            ? InputNamaRoom.text.Trim()
            : "";

        if (string.IsNullOrWhiteSpace(namaRoom))
        {
            namaRoom = "Room " + Random.Range(1000, 10000);
        }

        if (DropdownMaxPlayer == null)
        {
            TampilkanStatus("Dropdown jumlah pemain belum diatur!");
            return;
        }

        int maxPlayer = DropdownMaxPlayer.value + 2;
        int selectedMode = DropdownGameMode != null ? DropdownGameMode.value : 0;
        bool isDancingLine = selectedMode == (int)DiepMultiplayer.GameModeType.DancingLine;
        string selectedMap = GetSelectedMapName();
        string selectedSongId = PlayerPrefs.GetString(PrefSongIdKey, "mr_brightside");
        int copyrightFilter = PlayerPrefs.GetInt(PrefCopyrightFilterKey, (int)DiepMultiplayer.SongCopyrightFilter.All);
        string songTitle = "";
        bool isSongCopyright = true;

        if (isDancingLine)
        {
            maxPlayer = Mathf.Clamp(PlayerPrefs.GetInt(PrefDancingLinePlayerCountKey, 1), 1, DancingLineRequiredPlayers);
            if (string.IsNullOrEmpty(selectedSongId))
            {
                TampilkanStatus("Tidak ada lagu tersedia untuk filter copyright yang dipilih!");
                return;
            }

            GetSongMetadata(selectedSongId, out songTitle, out isSongCopyright);
            selectedMap = songTitle + (isSongCopyright ? " [©]" : " [Free]");
        }

        PlayerPrefs.SetInt(PrefGameModeKey, selectedMode);
        PlayerPrefs.SetString(PrefMapKey, selectedMap);
        if (!string.IsNullOrEmpty(selectedSongId))
            PlayerPrefs.SetString(PrefSongIdKey, selectedSongId);
        if (isDancingLine)
            PlayerPrefs.SetInt(PrefDancingLinePlayerCountKey, maxPlayer);
        PlayerPrefs.Save();

        if (isDancingLine && maxPlayer == 1 && (!PhotonNetwork.IsConnected || !PhotonNetwork.IsConnectedAndReady))
        {
            UnityEngine.SceneManagement.SceneManager.LoadScene("GameScene");
            return;
        }

        PhotonNetwork.NickName = GetOrInitNickname();

        RoomOptions options = new RoomOptions
        {
            MaxPlayers = (byte)maxPlayer,
            IsVisible = true,
            IsOpen = true,
            CustomRoomProperties = new ExitGames.Client.Photon.Hashtable
            {
                { GameModePropKey, selectedMode },
                { MapPropKey, selectedMap },
                { PingPropKey, PhotonNetwork.GetPing() },
                { SongIdPropKey, selectedSongId },
                { SongTitlePropKey, songTitle },
                { SongCopyrightPropKey, isSongCopyright },
                { CopyrightFilterPropKey, copyrightFilter }
            },
            CustomRoomPropertiesForLobby = new string[]
            {
                GameModePropKey, MapPropKey, PingPropKey,
                SongIdPropKey, SongTitlePropKey, SongCopyrightPropKey
            }
        };

        PhotonNetwork.CreateRoom(namaRoom, options);
    }

    private string GetSelectedMapName()
    {
        if (DropdownMap != null && DropdownMap.options != null && DropdownMap.options.Count > 0)
        {
            string opt = DropdownMap.options[Mathf.Clamp(DropdownMap.value, 0, DropdownMap.options.Count - 1)].text;
            if (opt == "Random")
                return (Random.value > 0.5f) ? "Neon City" : "Grid Arena";
            return opt;
        }
        return PlayerPrefs.GetString(PrefMapKey, "Grid Arena");
    }

    public void OnRoomCreateButtonClicked()
    {
        if (DiepMultiplayer.SoundManager.Instance != null)
        {
            DiepMultiplayer.SoundManager.Instance.PlayButtonClick();
        }
        CreateRoom();
    }

    public override void OnCreatedRoom()
    {
        Debug.Log("Room berhasil dibuat: " +
                  PhotonNetwork.CurrentRoom.Name);
    }

    public override void OnCreateRoomFailed(
        short returnCode, string message)
    {
        Debug.LogWarning("Gagal membuat room: " + message);
        TampilkanStatus("Gagal membuat room: " + message);
    }

    // JOIN ROOM

    public override void OnJoinedRoom()
    {
        Debug.Log("Bergabung ke room: " +
                  PhotonNetwork.CurrentRoom.Name);

        if (DiepMultiplayer.SoundManager.Instance != null)
        {
            DiepMultiplayer.SoundManager.Instance.PlayJoinRoom();
        }

        ActivatePanel(GamePanel.name);
        isStartingGame = false;

        UpdateModeToggleUI();
        SyncRoomGameModeToLocalPref();

        BersihkanDaftarPemain();
        UpdateRoomInfo();
        RefreshStartGameButtonState();

        foreach (Player player in PhotonNetwork.PlayerList)
        {
            TambahkanPemain(player);
        }
    }

    public void JoinRandomRoom()
    {
        if (DiepMultiplayer.SoundManager.Instance != null)
        {
            DiepMultiplayer.SoundManager.Instance.PlayButtonClick();
        }
        PhotonNetwork.NickName = GetOrInitNickname();
        if (RoomAcakPanel != null) ActivatePanel(RoomAcakPanel.name);
        PhotonNetwork.JoinRandomRoom();
    }

    public void OnJoinRandomRoomButtonClicked()
    {
        JoinRandomRoom();
    }

    public override void OnJoinRandomFailed(
        short returnCode, string message)
    {
        Debug.Log("Tidak ada room yang tersedia: " + message);

        int defaultMode = DropdownGameMode != null ? DropdownGameMode.value : PlayerPrefs.GetInt(PrefGameModeKey, 0);
        bool isDancingLine = defaultMode == (int)DiepMultiplayer.GameModeType.DancingLine;
        string selectedSongId = PlayerPrefs.GetString(PrefSongIdKey, "mr_brightside");
        if (isDancingLine && string.IsNullOrEmpty(selectedSongId))
        {
            selectedSongId = "mr_brightside";
        }
        GetSongMetadata(selectedSongId, out string songTitle, out bool isSongCopyright);
        string selectedMap = isDancingLine
            ? (songTitle + (isSongCopyright ? " [©]" : " [Free]"))
            : GetSelectedMapName();
        byte maxPlayers = isDancingLine ? (byte)DancingLineRequiredPlayers : (byte)6;

        RoomOptions options = new RoomOptions
        {
            MaxPlayers = maxPlayers,
            IsVisible = true,
            IsOpen = true,
            CustomRoomProperties = new ExitGames.Client.Photon.Hashtable
            {
                { GameModePropKey, defaultMode },
                { MapPropKey, selectedMap },
                { PingPropKey, PhotonNetwork.GetPing() },
                { SongIdPropKey, selectedSongId },
                { SongTitlePropKey, songTitle },
                { SongCopyrightPropKey, isSongCopyright },
                { CopyrightFilterPropKey, PlayerPrefs.GetInt(PrefCopyrightFilterKey, 0) }
            },
            CustomRoomPropertiesForLobby = new string[]
            {
                GameModePropKey, MapPropKey, PingPropKey,
                SongIdPropKey, SongTitlePropKey, SongCopyrightPropKey
            }
        };

        string namaRoom = "Room " + Random.Range(1000, 10000);

        PhotonNetwork.CreateRoom(namaRoom, options);
    }

    public override void OnJoinRoomFailed(
        short returnCode, string message)
    {
        Debug.LogWarning("Gagal bergabung ke room: " + message);
        TampilkanStatus("Gagal bergabung ke room: " + message);
        if (RoomPanel != null)
        {
            ActivatePanel(RoomPanel.name);
        }
    }

    // ROOM INFORMATION

    private string GetModeDisplayName(int modeInt, bool upper = false)
    {
        if (modeInt == (int)DiepMultiplayer.GameModeType.DancingLine)
            return upper ? "DANCING LINE" : "Dancing Line";
        if (modeInt == (int)DiepMultiplayer.GameModeType.BombTag)
            return upper ? "BOMB TAG" : "Bomb Tag";
        return upper ? "TRON" : "Tron";
    }

    private string GetCurrentRoomSongId()
    {
        if (PhotonNetwork.CurrentRoom != null &&
            PhotonNetwork.CurrentRoom.CustomProperties != null &&
            PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue(SongIdPropKey, out object sVal) &&
            sVal != null)
        {
            return sVal.ToString();
        }
        return PlayerPrefs.GetString(PrefSongIdKey, "mr_brightside");
    }

    private void GetSongMetadata(string songId, out string title, out bool isCopyright)
    {
        title = "Mr. Brightside";
        isCopyright = true;

        var catalog = Resources.Load<DiepMultiplayer.DancingLineSongCatalog>("DancingLineCatalog");
        if (catalog != null)
        {
            var entry = catalog.FindById(songId);
            if (entry != null)
            {
                title = entry.title;
                isCopyright = entry.isCopyright;
            }
        }
    }

    private void UpdateRoomInfo()
    {
        if (RoomInfoText == null ||
            PhotonNetwork.CurrentRoom == null)
            return;

        int modeInt = GetCurrentRoomGameMode();
        string modeLabel = GetModeDisplayName(modeInt, true);
        bool isDancingLine = modeInt == (int)DiepMultiplayer.GameModeType.DancingLine;

        string mapOrSongLabel;
        if (isDancingLine)
        {
            string songId = GetCurrentRoomSongId();
            GetSongMetadata(songId, out string songTitle, out bool isCopy);
            mapOrSongLabel = isCopy ? $"{songTitle} <color=#FFAA44>[COPYRIGHT]</color>" : $"{songTitle} <color=#55FF99>[FREE]</color>";
        }
        else
        {
            mapOrSongLabel = "Grid Arena";
            if (PhotonNetwork.CurrentRoom.CustomProperties != null &&
                PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue(MapPropKey, out object mObj) && mObj != null)
            {
                mapOrSongLabel = mObj.ToString();
            }
        }

        string countLine = $"Players: {PhotonNetwork.CurrentRoom.PlayerCount}/{PhotonNetwork.CurrentRoom.MaxPlayers}";
        if (isDancingLine)
        {
            if (PhotonNetwork.CurrentRoom.MaxPlayers == 1)
                countLine += "  <color=#55FF99>(Siap Singleplayer Full Screen!)</color>";
            else if (PhotonNetwork.CurrentRoom.PlayerCount == DancingLineRequiredPlayers)
                countLine += "  <color=#55FF99>(Siap Split Screen 2P!)</color>";
            else
                countLine += "  <color=#FF6688>(2P Room - Menunggu pemain ke-2)</color>";
        }

        RoomInfoText.text =
            "Room: <color=#FFFFFF>" + PhotonNetwork.CurrentRoom.Name + "</color>" +
            (isDancingLine ? "  |  Lagu: <color=#A6B8FF>" : "  |  Map: <color=#A6B8FF>") + mapOrSongLabel + "</color>" +
            "  |  Mode: <color=#00F0FF>" + modeLabel + "</color>\n" + countLine;
    }

    public int GetCurrentRoomGameMode()
    {
        if (PhotonNetwork.CurrentRoom != null &&
            PhotonNetwork.CurrentRoom.CustomProperties != null &&
            PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue(GameModePropKey, out object val))
        {
            return (int)val;
        }
        return PlayerPrefs.GetInt(PrefGameModeKey, 0);
    }

    private void SyncRoomGameModeToLocalPref()
    {
        PlayerPrefs.SetInt(PrefGameModeKey, GetCurrentRoomGameMode());
        if (PhotonNetwork.CurrentRoom != null)
        {
            PlayerPrefs.SetInt(PrefDancingLinePlayerCountKey, Mathf.Clamp(PhotonNetwork.CurrentRoom.MaxPlayers, 1, DancingLineRequiredPlayers));
        }
        if (PhotonNetwork.CurrentRoom != null &&
            PhotonNetwork.CurrentRoom.CustomProperties != null &&
            PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue(SongIdPropKey, out object sVal) &&
            sVal != null && !string.IsNullOrEmpty(sVal.ToString()))
        {
            PlayerPrefs.SetString(PrefSongIdKey, sVal.ToString());
        }
        PlayerPrefs.Save();
    }

    private bool CanStartCurrentRoomGame()
    {
        if (PhotonNetwork.CurrentRoom == null) return false;
        int modeInt = GetCurrentRoomGameMode();
        if (modeInt != (int)DiepMultiplayer.GameModeType.DancingLine) return true;

        if (PhotonNetwork.CurrentRoom.MaxPlayers <= 1)
            return PhotonNetwork.CurrentRoom.PlayerCount == 1;

        return PhotonNetwork.CurrentRoom.PlayerCount == DancingLineRequiredPlayers;
    }

    private void RefreshStartGameButtonState()
    {
        if (TombolMulaiGame == null)
            return;

        TombolMulaiGame.SetActive(PhotonNetwork.IsMasterClient);
        Button btn = TombolMulaiGame.GetComponent<Button>();
        TMP_Text btnText = TombolMulaiGame.GetComponentInChildren<TMP_Text>(true);

        int modeInt = GetCurrentRoomGameMode();
        bool isDancingLine = modeInt == (int)DiepMultiplayer.GameModeType.DancingLine;
        bool hasEnoughPlayers = CanStartCurrentRoomGame();

        if (btn != null)
            btn.interactable = !isStartingGame && hasEnoughPlayers;

        if (btnText != null)
        {
            if (isDancingLine && !hasEnoughPlayers)
                btnText.text = "Menunggu 2/2...";
            else if (isDancingLine && PhotonNetwork.CurrentRoom != null && PhotonNetwork.CurrentRoom.MaxPlayers <= 1)
                btnText.text = "Mulai Solo (1P)";
            else
                btnText.text = "Mulai Game";
        }
    }

    private void UpdateModeToggleUI()
    {
        int modeInt = GetCurrentRoomGameMode();
        string modeLabel = "MODE: " + GetModeDisplayName(modeInt, true);

        if (TombolGantiMode != null)
        {
            TombolGantiMode.SetActive(PhotonNetwork.IsMasterClient);
        }

        if (ModeButtonText != null)
        {
            ModeButtonText.text = modeLabel;
        }

        RefreshStartGameButtonState();
    }

    public void OnToggleGameModeClicked()
    {
        if (!PhotonNetwork.IsMasterClient || !PhotonNetwork.InRoom || PhotonNetwork.CurrentRoom == null)
            return;

        int currentMode = GetCurrentRoomGameMode();
        int nextMode = (currentMode + 1) % 3;

        // Dancing Line strictly supports at most 2 players in a room.
        if (nextMode == (int)DiepMultiplayer.GameModeType.DancingLine &&
            PhotonNetwork.CurrentRoom.PlayerCount > DancingLineRequiredPlayers)
        {
            TampilkanStatus("Dancing Line hanya mendukung maksimal 2 pemain di room!");
            nextMode = (int)DiepMultiplayer.GameModeType.Tron;
        }

        if (nextMode == (int)DiepMultiplayer.GameModeType.DancingLine &&
            DiepMultiplayer.LobbyUIController.Instance != null &&
            DiepMultiplayer.LobbyUIController.Instance.RequestDancingLineCopyrightWarning(() => ApplyWaitingRoomGameMode(nextMode)))
        {
            return;
        }

        ApplyWaitingRoomGameMode(nextMode);
    }

    private void ApplyWaitingRoomGameMode(int nextMode)
    {
        if (!PhotonNetwork.IsMasterClient || !PhotonNetwork.InRoom || PhotonNetwork.CurrentRoom == null)
            return;

        ExitGames.Client.Photon.Hashtable props = new ExitGames.Client.Photon.Hashtable
        {
            { GameModePropKey, nextMode }
        };

        if (nextMode == (int)DiepMultiplayer.GameModeType.DancingLine)
        {
            PhotonNetwork.CurrentRoom.MaxPlayers = PhotonNetwork.CurrentRoom.PlayerCount == 1
                ? Mathf.Clamp(PlayerPrefs.GetInt(PrefDancingLinePlayerCountKey, 1), 1, DancingLineRequiredPlayers)
                : DancingLineRequiredPlayers;
            string songId = PlayerPrefs.GetString(PrefSongIdKey, "mr_brightside");
            if (string.IsNullOrEmpty(songId)) songId = "mr_brightside";
            GetSongMetadata(songId, out string songTitle, out bool isCopy);
            props[SongIdPropKey] = songId;
            props[SongTitlePropKey] = songTitle;
            props[SongCopyrightPropKey] = isCopy;
            props[MapPropKey] = songTitle + (isCopy ? " [©]" : " [Free]");
        }

        PhotonNetwork.CurrentRoom.SetCustomProperties(props);

        if (DiepMultiplayer.SoundManager.Instance != null)
        {
            DiepMultiplayer.SoundManager.Instance.PlayButtonClick();
        }
    }

    public override void OnRoomPropertiesUpdate(ExitGames.Client.Photon.Hashtable propertiesThatChanged)
    {
        if (propertiesThatChanged != null &&
            (propertiesThatChanged.ContainsKey(GameModePropKey) || propertiesThatChanged.ContainsKey(SongIdPropKey)))
        {
            SyncRoomGameModeToLocalPref();
            UpdateModeToggleUI();
            UpdateRoomInfo();
        }
    }

    // PLAYER LIST

    private void TambahkanPemain(Player player)
    {
        if (daftarplayerPrefab == null ||
            daftarplayerContent == null)
        {
            Debug.LogWarning("Prefab atau Content pemain belum diatur.");
            return;
        }

        if (daftarPlayer.ContainsKey(player.ActorNumber))
            return;

        GameObject obj = Instantiate(
            daftarplayerPrefab,
            daftarplayerContent.transform);

        obj.transform.localScale = Vector3.one;

        Transform namaTransform =
            obj.transform.Find("namaPlayerText");

        TMP_Text namaText = namaTransform != null
            ? namaTransform.GetComponent<TMP_Text>()
            : obj.GetComponentInChildren<TMP_Text>();

        if (namaText != null)
        {
            namaText.text = player.NickName;
        }
        else
        {
            Debug.LogWarning(
                "TMP_Text nama pemain tidak ditemukan pada prefab.");
        }

        Transform indikator =
            obj.transform.Find("IndikatorPlayer");

        if (indikator != null)
        {
            indikator.gameObject.SetActive(
                player.ActorNumber == PhotonNetwork.LocalPlayer.ActorNumber);
        }

        daftarPlayer.Add(player.ActorNumber, obj);
    }

    private void BersihkanDaftarPemain()
    {
        foreach (GameObject obj in daftarPlayer.Values)
        {
            if (obj != null)
                Destroy(obj);
        }

        daftarPlayer.Clear();
    }

    public override void OnPlayerEnteredRoom(Player newPlayer)
    {
        if (DiepMultiplayer.SoundManager.Instance != null)
        {
            DiepMultiplayer.SoundManager.Instance.PlayJoinRoom();
        }

        TambahkanPemain(newPlayer);
        UpdateRoomInfo();
        UpdateModeToggleUI();

        Debug.Log(newPlayer.NickName + " masuk ke room.");
    }

    public override void OnPlayerLeftRoom(Player otherPlayer)
    {
        if (daftarPlayer.TryGetValue(
            otherPlayer.ActorNumber, out GameObject obj))
        {
            if (obj != null)
                Destroy(obj);

            daftarPlayer.Remove(otherPlayer.ActorNumber);
        }

        UpdateRoomInfo();
        RefreshStartGameButtonState();

        Debug.Log(otherPlayer.NickName + " keluar dari room.");
    }

    public override void OnMasterClientSwitched(Player newMasterClient)
    {
        UpdateModeToggleUI();
        UpdateRoomInfo();
    }

    // START GAME

    public void OnStartGameButtonClicked()
    {
        if (isStartingGame)
        {
            Debug.Log("[ManajerJaringan] Game sedang memuat, klik ganda diabaikan.");
            return;
        }

        Debug.Log($"[ManajerJaringan] Tombol Mulai diklik! IsMasterClient={PhotonNetwork.IsMasterClient}, InRoom={PhotonNetwork.InRoom}");

        if (PhotonNetwork.IsMasterClient && PhotonNetwork.InRoom)
        {
            int modeInt = GetCurrentRoomGameMode();
            if (modeInt == (int)DiepMultiplayer.GameModeType.DancingLine && !CanStartCurrentRoomGame())
            {
                TampilkanStatus("Room Dancing Line 2P membutuhkan tepat 2 pemain (atau buat room Max Players 1 untuk Singleplayer)!");
                UpdateRoomInfo();
                RefreshStartGameButtonState();
                return;
            }

            SyncRoomGameModeToLocalPref();
            isStartingGame = true;
            if (TombolMulaiGame != null)
            {
                Button btn = TombolMulaiGame.GetComponent<Button>();
                if (btn != null) btn.interactable = false;
            }
            Debug.Log("[ManajerJaringan] Memuat level GameScene...");
            PhotonNetwork.LoadLevel("GameScene");
        }
        else
        {
            Debug.LogWarning("[ManajerJaringan] Hanya Master Client yang dapat memulai game!");
        }
    }

    // ROOM LIST

    public void OnShowRoomListButtonClicked()
    {
        if (unifiedRoomHubMode && RoomPanel != null)
        {
            ActivatePanel(RoomPanel.name);
        }
        else if (DaftarRoomPanel != null)
        {
            ActivatePanel(DaftarRoomPanel.name);
        }

        RefreshRoomList();
    }

    public void RefreshRoomList()
    {
        if (DiepMultiplayer.SoundManager.Instance != null)
        {
            DiepMultiplayer.SoundManager.Instance.PlayButtonClick();
        }

        if (!PhotonNetwork.InLobby && PhotonNetwork.IsConnectedAndReady && !PhotonNetwork.InRoom)
        {
            PhotonNetwork.JoinLobby();
        }
        else
        {
            UpdateRoomList();
        }
    }

    public void NextRoomPage()
    {
        if (DiepMultiplayer.SoundManager.Instance != null)
        {
            DiepMultiplayer.SoundManager.Instance.PlayButtonClick();
        }
        currentRoomPage++;
        UpdateRoomList();
    }

    public void PrevRoomPage()
    {
        if (DiepMultiplayer.SoundManager.Instance != null)
        {
            DiepMultiplayer.SoundManager.Instance.PlayButtonClick();
        }
        currentRoomPage = Mathf.Max(0, currentRoomPage - 1);
        UpdateRoomList();
    }

    public override void OnRoomListUpdate(List<RoomInfo> roomList)
    {
        foreach (RoomInfo room in roomList)
        {
            if (room.RemovedFromList ||
                !room.IsVisible ||
                !room.IsOpen)
            {
                daftarRoom.Remove(room.Name);
            }
            else
            {
                daftarRoom[room.Name] = room;
            }
        }

        UpdateRoomList();
    }

    private void UpdateRoomList()
    {
        if (ContentRoomList == null || DaftarRoomPrefab == null)
            return;

        foreach (Transform child in ContentRoomList)
        {
            Destroy(child.gameObject);
        }

        entriRoom.Clear();

        List<RoomInfo> eligibleRooms = new List<RoomInfo>();
        foreach (RoomInfo room in daftarRoom.Values)
        {
            if (room.IsVisible && room.IsOpen && room.PlayerCount < room.MaxPlayers)
            {
                eligibleRooms.Add(room);
            }
        }

        int perPage = Mathf.Max(1, roomsPerPage);
        int totalPages = Mathf.Max(1, Mathf.CeilToInt((float)eligibleRooms.Count / perPage));
        currentRoomPage = Mathf.Clamp(currentRoomPage, 0, totalPages - 1);

        if (RoomPageText != null)
        {
            RoomPageText.text = (currentRoomPage + 1) + " / " + totalPages;
        }

        if (RoomListEmptyText != null)
        {
            RoomListEmptyText.gameObject.SetActive(eligibleRooms.Count == 0);
        }

        int startIdx = currentRoomPage * perPage;
        int endIdx = Mathf.Min(eligibleRooms.Count, startIdx + perPage);

        for (int i = startIdx; i < endIdx; i++)
        {
            RoomInfo room = eligibleRooms[i];
            GameObject obj = Instantiate(DaftarRoomPrefab, ContentRoomList);
            obj.transform.localScale = Vector3.one;

            TMP_Text[] texts = obj.GetComponentsInChildren<TMP_Text>(true);

            TMP_Text namaText = CariText(obj, "NamaRoomText");
            TMP_Text jumlahText = CariText(obj, "MaksPlayerText");
            TMP_Text mapText = CariText(obj, "MapText");
            TMP_Text modeText = CariText(obj, "ModeText");
            TMP_Text pingText = CariText(obj, "PingText");

            // Fallback untuk prefab lama 2 text
            bool hasFullColumns = (mapText != null || modeText != null);
            if (namaText == null && texts.Length > 0) namaText = texts[0];
            if (jumlahText == null && texts.Length > 1) jumlahText = texts[1];

            string modeTag = "Tron";
            if (room.CustomProperties != null && room.CustomProperties.TryGetValue(GameModePropKey, out object mVal))
            {
                modeTag = GetModeDisplayName((int)mVal, false);
            }

            string mapLabel = "Grid Arena";
            if (room.CustomProperties != null && room.CustomProperties.TryGetValue(MapPropKey, out object mapVal) && mapVal != null)
            {
                mapLabel = mapVal.ToString();
            }
            else if (room.CustomProperties != null && room.CustomProperties.TryGetValue(SongTitlePropKey, out object sVal) && sVal != null)
            {
                bool isCopy = room.CustomProperties.TryGetValue(SongCopyrightPropKey, out object cVal) && cVal is bool b && b;
                mapLabel = sVal.ToString() + (isCopy ? " [©]" : " [Free]");
            }

            int pingVal = PhotonNetwork.IsConnected ? PhotonNetwork.GetPing() : 0;
            if (room.CustomProperties != null && room.CustomProperties.TryGetValue(PingPropKey, out object pVal))
            {
                pingVal = (int)pVal;
            }

            if (namaText != null)
                namaText.text = hasFullColumns ? room.Name : $"{room.Name} [{modeTag.ToUpper()}]";

            if (jumlahText != null)
                jumlahText.text = hasFullColumns
                    ? $"{room.PlayerCount} / {room.MaxPlayers}"
                    : $"{room.PlayerCount}/{room.MaxPlayers}";

            if (mapText != null) mapText.text = mapLabel;
            if (modeText != null) modeText.text = modeTag;
            if (pingText != null) pingText.text = pingVal.ToString();

            Button tombol = obj.GetComponentInChildren<Button>(true);
            if (tombol != null)
            {
                string namaRoom = room.Name;
                tombol.onClick.AddListener(() =>
                {
                    if (DiepMultiplayer.SoundManager.Instance != null)
                    {
                        DiepMultiplayer.SoundManager.Instance.PlayButtonClick();
                    }
                    PhotonNetwork.NickName = GetOrInitNickname();
                    PhotonNetwork.JoinRoom(namaRoom);
                });
            }

            entriRoom[room.Name] = obj;
        }
    }

    private TMP_Text CariText(GameObject obj, string namaChild)
    {
        Transform child = obj.transform.Find(namaChild);

        if (child == null)
            return null;

        return child.GetComponent<TMP_Text>();
    }

    public override void OnLeftLobby()
    {
        daftarRoom.Clear();
        UpdateRoomList();
    }

    // LEAVE ROOM

    public void LeaveRoom()
    {
        if (PhotonNetwork.InRoom)
            PhotonNetwork.LeaveRoom();
    }

    public void OnLeaveGameButtonClicked()
    {
        LeaveRoom();
    }

    public override void OnLeftRoom()
    {
        BersihkanDaftarPemain();
        UpdateRoomInfo();

        if (PhotonNetwork.InLobby && RoomPanel != null)
        {
            ActivatePanel(RoomPanel.name);
        }
        else if (PanelLogin != null)
        {
            ActivatePanel(PanelLogin.name);
        }

        if (TombolMulaiGame != null)
        {
            Button btn = TombolMulaiGame.GetComponent<Button>();
            if (btn != null)
            {
                btn.onClick.RemoveListener(OnStartGameButtonClicked);
                btn.onClick.AddListener(OnStartGameButtonClicked);
            }
        }
    }

    // QUIT GAME

    public void QuitGame()
    {
        Application.Quit();
    }

    private void TampilkanStatus(string pesan)
    {
        if (statusKoneksi != null)
            statusKoneksi.text = pesan;

        Debug.Log(pesan);
    }
}
