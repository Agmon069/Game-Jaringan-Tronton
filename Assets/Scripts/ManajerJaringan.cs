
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
    public const string PrefGameModeKey = "Tron_SelectedGameMode";
    public const string PrefMapKey = "Tron_SelectedMap";
    private const string PrefPlayerNameKey = "Tron_PlayerNickName";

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
        string selectedMap = GetSelectedMapName();

        PlayerPrefs.SetInt(PrefGameModeKey, selectedMode);
        PlayerPrefs.SetString(PrefMapKey, selectedMap);
        PlayerPrefs.Save();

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
                { PingPropKey, PhotonNetwork.GetPing() }
            },
            CustomRoomPropertiesForLobby = new string[] { GameModePropKey, MapPropKey, PingPropKey }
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

        if (TombolMulaiGame != null)
        {
            TombolMulaiGame.SetActive(
                PhotonNetwork.IsMasterClient);
            Button btn = TombolMulaiGame.GetComponent<Button>();
            if (btn != null) btn.interactable = true;
        }

        UpdateModeToggleUI();
        SyncRoomGameModeToLocalPref();

        BersihkanDaftarPemain();
        UpdateRoomInfo();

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
        string selectedMap = GetSelectedMapName();
        RoomOptions options = new RoomOptions
        {
            MaxPlayers = 6,
            IsVisible = true,
            IsOpen = true,
            CustomRoomProperties = new ExitGames.Client.Photon.Hashtable
            {
                { GameModePropKey, defaultMode },
                { MapPropKey, selectedMap },
                { PingPropKey, PhotonNetwork.GetPing() }
            },
            CustomRoomPropertiesForLobby = new string[] { GameModePropKey, MapPropKey, PingPropKey }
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

    private void UpdateRoomInfo()
    {
        if (RoomInfoText == null ||
            PhotonNetwork.CurrentRoom == null)
            return;

        int modeInt = GetCurrentRoomGameMode();
        string modeLabel = (modeInt == (int)DiepMultiplayer.GameModeType.BombTag) ? "BOMB TAG" : "TRON";
        string mapLabel = "Grid Arena";
        if (PhotonNetwork.CurrentRoom.CustomProperties != null &&
            PhotonNetwork.CurrentRoom.CustomProperties.TryGetValue(MapPropKey, out object mObj) && mObj != null)
        {
            mapLabel = mObj.ToString();
        }

        RoomInfoText.text =
            "Room: <color=#FFFFFF>" + PhotonNetwork.CurrentRoom.Name + "</color>" +
            "  |  Map: <color=#A6B8FF>" + mapLabel + "</color>" +
            "  |  Mode: <color=#00F0FF>" + modeLabel + "</color>" +
            "\nPlayers: " +
            PhotonNetwork.CurrentRoom.PlayerCount + "/" +
            PhotonNetwork.CurrentRoom.MaxPlayers;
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
        PlayerPrefs.Save();
    }

    private void UpdateModeToggleUI()
    {
        int modeInt = GetCurrentRoomGameMode();
        string modeLabel = (modeInt == (int)DiepMultiplayer.GameModeType.BombTag) ? "MODE: BOMB TAG" : "MODE: TRON";

        if (TombolGantiMode != null)
        {
            TombolGantiMode.SetActive(PhotonNetwork.IsMasterClient);
        }

        if (ModeButtonText != null)
        {
            ModeButtonText.text = modeLabel;
        }
    }

    public void OnToggleGameModeClicked()
    {
        if (!PhotonNetwork.IsMasterClient || !PhotonNetwork.InRoom || PhotonNetwork.CurrentRoom == null)
            return;

        int currentMode = GetCurrentRoomGameMode();
        int nextMode = (currentMode == (int)DiepMultiplayer.GameModeType.Tron)
            ? (int)DiepMultiplayer.GameModeType.BombTag
            : (int)DiepMultiplayer.GameModeType.Tron;

        ExitGames.Client.Photon.Hashtable props = new ExitGames.Client.Photon.Hashtable
        {
            { GameModePropKey, nextMode }
        };
        PhotonNetwork.CurrentRoom.SetCustomProperties(props);

        if (DiepMultiplayer.SoundManager.Instance != null)
        {
            DiepMultiplayer.SoundManager.Instance.PlayButtonClick();
        }
    }

    public override void OnRoomPropertiesUpdate(ExitGames.Client.Photon.Hashtable propertiesThatChanged)
    {
        if (propertiesThatChanged != null && propertiesThatChanged.ContainsKey(GameModePropKey))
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

        if (TombolMulaiGame != null)
        {
            TombolMulaiGame.SetActive(
                PhotonNetwork.IsMasterClient);
            Button btn = TombolMulaiGame.GetComponent<Button>();
            if (btn != null) btn.interactable = true;
        }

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

        Debug.Log(otherPlayer.NickName + " keluar dari room.");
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
                modeTag = ((int)mVal == (int)DiepMultiplayer.GameModeType.BombTag) ? "Bomb Tag" : "Tron";
            }

            string mapLabel = "Grid Arena";
            if (room.CustomProperties != null && room.CustomProperties.TryGetValue(MapPropKey, out object mapVal) && mapVal != null)
            {
                mapLabel = mapVal.ToString();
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
