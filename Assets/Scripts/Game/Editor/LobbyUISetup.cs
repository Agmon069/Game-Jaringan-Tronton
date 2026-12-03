using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace DiepMultiplayer.Editor
{
    public static class LobbyUISetup
    {
        private const string LobbyScenePath = "Assets/Scenes/Lobby Scene.unity";
        private const string DaftarRoomPrefabPath = "Assets/Prefabs/DaftarRoomPrefab.prefab";
        private const string DaftarPlayerPrefabPath = "Assets/Prefabs/DaftarPlayerPrefab.prefab";
        private const string ShowcaseRTPath = "Assets/Materials/LobbyShowcaseRT.renderTexture";

        // Existing project assets
        private const string BgSpritePath = "Assets/UI/bg.png";
        private const string LogoSpritePath = "Assets/UI/logoNeon RIde.png";
        private const string PanelFramePath = "Assets/UI/UI-cyber- gede(ga make glowing.png";
        private const string PillFramePath = "Assets/UI/UI-cyber-panjang.png";
        private const string BoxFramePath = "Assets/UI/UI-cyber-kotak.png";
        private const string IconPlayPath = "Assets/UI/UI-cyber-play.png";
        private const string IconSettingPath = "Assets/UI/UI-cyber-setting.png";
        private const string IconExitPath = "Assets/UI/UI-cyber-exit.png";
        private const string IconRestartPath = "Assets/UI/UI-cyber-restart.png";

        private const string AntonFontPath = "Assets/TextMesh Pro/Examples & Extras/Resources/Fonts & Materials/Anton SDF.asset";
        private const string RobotoFontPath = "Assets/TextMesh Pro/Examples & Extras/Resources/Fonts & Materials/Roboto-Bold SDF.asset";
        private const string HighwayFontPath = "Assets/TextMesh Pro/Examples & Extras/Resources/Fonts & Materials/Electronic Highway Sign SDF.asset";

        private static Sprite _bgSprite;
        private static Sprite _logoSprite;
        private static Sprite _panelFrameSprite;
        private static Sprite _pillFrameSprite;
        private static Sprite _boxFrameSprite;
        private static Sprite _iconPlaySprite;
        private static Sprite _iconSettingSprite;
        private static Sprite _iconExitSprite;
        private static Sprite _iconRestartSprite;

        private static TMP_FontAsset _displayFont;
        private static TMP_FontAsset _bodyFont;
        private static TMP_FontAsset _monoFont;

        [MenuItem("Tron Game/3. Build Neon Ride Lobby UI (Mockup + Assets)", false, 3)]
        public static void BuildNeonRideLobbyMenu()
        {
            BuildNeonRideLobbyUI(true);
        }

        public static void BuildNeonRideLobbyUI(bool showDialog = false)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            if (!File.Exists(LobbyScenePath))
            {
                Debug.LogWarning($"[Neon Ride UI] Scene tidak ditemukan di '{LobbyScenePath}'.");
                return;
            }

            // 1. Crop & 9-slice existing Assets/UI sprites first so every panel & pill renders sharply
            CyberSpriteSlicer.OptimizeAll();
            LoadAssets();

            // 2. Rebuild list item prefabs in Neon Ride style
            RebuildLobbyListPrefabs();

            // 3. Open Lobby Scene if needed
            string previousScenePath = SceneManager.GetActiveScene().path;
            bool openedTemporarily = (previousScenePath != LobbyScenePath);
            Scene lobbyScene = openedTemporarily
                ? EditorSceneManager.OpenScene(LobbyScenePath, OpenSceneMode.Single)
                : SceneManager.GetActiveScene();

            RenderTexture showcaseRT = EnsureShowcaseRenderTexture();
            ManajerJaringan manajer = EnsureManajerJaringan(lobbyScene);
            GameObject showcaseTurntable;
            List<GameObject> showcaseSlides = BuildShowcaseRig(lobbyScene, showcaseRT, out showcaseTurntable);

            Canvas mainCanvas = RebuildLobbyCanvas(lobbyScene, manajer, showcaseRT, showcaseTurntable, showcaseSlides);
            EnsureUnpackedOptionsOverlayInLobbyHierarchy(lobbyScene);

            if (mainCanvas != null)
            {
                EditorUtility.SetDirty(mainCanvas.gameObject);
            }
            EditorUtility.SetDirty(manajer);

            EditorSceneManager.MarkSceneDirty(lobbyScene);
            EditorSceneManager.SaveScene(lobbyScene);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (openedTemporarily && !string.IsNullOrEmpty(previousScenePath) && File.Exists(previousScenePath))
            {
                EditorSceneManager.OpenScene(previousScenePath, OpenSceneMode.Single);
            }

            if (showDialog && !Application.isBatchMode)
            {
                EditorUtility.DisplayDialog(
                    "Neon Ride Lobby UI Selesai!",
                    "UI Lobby (Main Menu, 3D Showcase, Room Hub, Tutorial, Waiting Room, & Options) berhasil dibuat menggunakan asset proyek dan tersusun rapi di Hierarchy.",
                    "OK"
                );
            }
        }

        private static void LoadAssets()
        {
            _bgSprite = AssetDatabase.LoadAssetAtPath<Sprite>(BgSpritePath);
            _logoSprite = AssetDatabase.LoadAssetAtPath<Sprite>(LogoSpritePath);
            _panelFrameSprite = AssetDatabase.LoadAssetAtPath<Sprite>(PanelFramePath);
            _pillFrameSprite = AssetDatabase.LoadAssetAtPath<Sprite>(PillFramePath);
            _boxFrameSprite = AssetDatabase.LoadAssetAtPath<Sprite>(BoxFramePath);
            _iconPlaySprite = AssetDatabase.LoadAssetAtPath<Sprite>(IconPlayPath);
            _iconSettingSprite = AssetDatabase.LoadAssetAtPath<Sprite>(IconSettingPath);
            _iconExitSprite = AssetDatabase.LoadAssetAtPath<Sprite>(IconExitPath);
            _iconRestartSprite = AssetDatabase.LoadAssetAtPath<Sprite>(IconRestartPath);

            TMP_FontAsset fallback = TMP_Settings.defaultFontAsset;
            _displayFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AntonFontPath) ?? fallback;
            _bodyFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(RobotoFontPath) ?? fallback;
            _monoFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(HighwayFontPath) ?? _bodyFont ?? fallback;
        }

        private static RenderTexture EnsureShowcaseRenderTexture()
        {
            if (!Directory.Exists("Assets/Materials"))
            {
                Directory.CreateDirectory("Assets/Materials");
            }

            RenderTexture rt = AssetDatabase.LoadAssetAtPath<RenderTexture>(ShowcaseRTPath);
            if (rt == null)
            {
                rt = new RenderTexture(1024, 576, 24, RenderTextureFormat.ARGB32);
                rt.antiAliasing = 4;
                AssetDatabase.CreateAsset(rt, ShowcaseRTPath);
                AssetDatabase.SaveAssets();
            }
            return rt;
        }

        private static ManajerJaringan EnsureManajerJaringan(Scene lobbyScene)
        {
            ManajerJaringan manajer = null;
            foreach (GameObject root in lobbyScene.GetRootGameObjects())
            {
                manajer = root.GetComponentInChildren<ManajerJaringan>(true);
                if (manajer != null) break;
            }

            if (manajer == null)
            {
                GameObject obj = new GameObject("Manajer");
                SceneManager.MoveGameObjectToScene(obj, lobbyScene);
                manajer = obj.AddComponent<ManajerJaringan>();
            }

            manajer.autoConnectOnStart = true;
            manajer.unifiedRoomHubMode = true;
            manajer.roomsPerPage = 5;
            manajer.DaftarRoomPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DaftarRoomPrefabPath);
            manajer.daftarplayerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(DaftarPlayerPrefabPath);
            return manajer;
        }

        // =========================================================================
        // 3D LIVE SHOWCASE RIG (Uses Car Blue, Car Red, Bomb, PowerUps, Skybox)
        // =========================================================================

        private static List<GameObject> BuildShowcaseRig(Scene lobbyScene, RenderTexture targetRT, out GameObject turntableObj)
        {
            foreach (GameObject root in lobbyScene.GetRootGameObjects())
            {
                if (root.name == "LobbyShowcaseRig")
                {
                    Object.DestroyImmediate(root);
                }
            }

            GameObject rig = new GameObject("LobbyShowcaseRig");
            SceneManager.MoveGameObjectToScene(rig, lobbyScene);
            rig.transform.position = new Vector3(0f, -250f, 0f);

            // Showcase Camera
            GameObject camObj = new GameObject("ShowcaseCamera");
            camObj.transform.SetParent(rig.transform, false);
            camObj.transform.localPosition = new Vector3(0f, 2.35f, -5.6f);
            camObj.transform.localRotation = Quaternion.Euler(17f, 0f, 0f);

            Camera cam = camObj.AddComponent<Camera>();
            cam.targetTexture = targetRT;
            cam.fieldOfView = 36f;
            Material showcaseSkyMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/3D/TronGridSkybox.mat");
            if (showcaseSkyMat != null)
            {
                cam.clearFlags = CameraClearFlags.Skybox;
                Skybox camSky = camObj.AddComponent<Skybox>();
                camSky.material = showcaseSkyMat;
            }
            else
            {
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.06f, 0.09f, 0.17f, 1f);
            }
            cam.depth = -10f;

            // Showcase Lights
            GameObject keyLightObj = new GameObject("ShowcaseKeyLight");
            keyLightObj.transform.SetParent(rig.transform, false);
            keyLightObj.transform.localPosition = new Vector3(-3f, 5f, -4f);
            keyLightObj.transform.localRotation = Quaternion.Euler(40f, 32f, 0f);
            Light keyLight = keyLightObj.AddComponent<Light>();
            keyLight.type = LightType.Directional;
            keyLight.color = new Color(0.75f, 0.94f, 1f);
            keyLight.intensity = 1.45f;

            GameObject rimLightObj = new GameObject("ShowcaseRimLight");
            rimLightObj.transform.SetParent(rig.transform, false);
            rimLightObj.transform.localPosition = new Vector3(2.8f, 2.5f, 3.5f);
            Light rimLight = rimLightObj.AddComponent<Light>();
            rimLight.type = LightType.Point;
            rimLight.range = 14f;
            rimLight.color = new Color(0.72f, 0.36f, 1f);
            rimLight.intensity = 3.5f;

            // Curved Grid Track Pedestal using existing Tron materials
            Material floorMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/VFX_TronFloor.mat")
                             ?? AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/ArenaGround.mat");
            GameObject pedestal = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pedestal.name = "TrackPedestal";
            pedestal.transform.SetParent(rig.transform, false);
            pedestal.transform.localPosition = new Vector3(0f, -0.15f, 0f);
            pedestal.transform.localScale = new Vector3(9.5f, 0.15f, 9.5f);
            Object.DestroyImmediate(pedestal.GetComponent<Collider>());
            if (floorMat != null)
            {
                pedestal.GetComponent<MeshRenderer>().sharedMaterial = floorMat;
            }

            // Outer glowing neon rim around the pedestal
            GameObject laneRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            laneRing.name = "TrackLaneAccent";
            laneRing.transform.SetParent(rig.transform, false);
            laneRing.transform.localPosition = new Vector3(0f, -0.17f, 0f);
            laneRing.transform.localScale = new Vector3(10.0f, 0.14f, 10.0f);
            Object.DestroyImmediate(laneRing.GetComponent<Collider>());
            Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            Material ringMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/VFX_TronRing.mat")
                            ?? AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/ArenaWall.mat");
            if (ringMat == null && litShader != null) ringMat = new Material(litShader) { color = new Color(0f, 0.85f, 1f) };
            if (ringMat != null) laneRing.GetComponent<MeshRenderer>().sharedMaterial = ringMat;

            // Turntable Root
            turntableObj = new GameObject("ShowcaseTurntable");
            turntableObj.transform.SetParent(rig.transform, false);
            turntableObj.transform.localPosition = Vector3.zero;

            GameObject carBlueAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/3D/Car Blue.fbx");
            GameObject carRedAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/3D/Car Red.fbx");
            GameObject bombAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/3D/Bomb.fbx");
            GameObject shieldAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/3D/Shield (1).fbx")
                                  ?? AssetDatabase.LoadAssetAtPath<GameObject>("Assets/3D/Shield.fbx");
            GameObject speedAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/3D/SpeedUp.fbx");
            GameObject lengthAsset = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/3D/LenghtUp.fbx");

            List<GameObject> slides = new List<GameObject>();

            // Slide 0: Race with your friends (Car Blue & Car Red racing formation)
            GameObject slide0 = new GameObject("Slide_0_Race");
            slide0.transform.SetParent(turntableObj.transform, false);
            SpawnNormalizedShowcaseModel(carBlueAsset, slide0.transform, "HeroCarBlue", new Vector3(-0.75f, 0.45f, -0.2f), Quaternion.Euler(0f, 25f, 0f), 2.15f);
            SpawnNormalizedShowcaseModel(carRedAsset, slide0.transform, "RivalCarRed", new Vector3(1.1f, 0.45f, 0.65f), Quaternion.Euler(0f, 32f, 0f), 1.95f);
            slides.Add(slide0);

            // Slide 1: Tron Trail Showcase
            GameObject slide1 = new GameObject("Slide_1_TronTrail");
            slide1.transform.SetParent(turntableObj.transform, false);
            SpawnNormalizedShowcaseModel(carBlueAsset, slide1.transform, "TronCar", new Vector3(0.55f, 0.45f, -0.35f), Quaternion.Euler(0f, 48f, 0f), 2.25f);
            GameObject trailBar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            trailBar.name = "PreviewTrailRibbon";
            trailBar.transform.SetParent(slide1.transform, false);
            trailBar.transform.localPosition = new Vector3(-1.05f, 0.42f, 0.65f);
            trailBar.transform.localRotation = Quaternion.Euler(0f, 48f, 0f);
            trailBar.transform.localScale = new Vector3(0.18f, 0.65f, 2.7f);
            Object.DestroyImmediate(trailBar.GetComponent<Collider>());
            if (ringMat != null) trailBar.GetComponent<MeshRenderer>().sharedMaterial = ringMat;
            slides.Add(slide1);

            // Slide 2: Bomb Tag Showcase
            GameObject slide2 = new GameObject("Slide_2_BombTag");
            slide2.transform.SetParent(turntableObj.transform, false);
            SpawnNormalizedShowcaseModel(carRedAsset, slide2.transform, "BombCarrierCar", new Vector3(0f, 0.45f, 0f), Quaternion.Euler(0f, 32f, 0f), 2.25f);
            SpawnNormalizedShowcaseModel(bombAsset, slide2.transform, "OverheadBombPreview", new Vector3(0f, 1.55f, 0f), Quaternion.Euler(0f, 25f, 0f), 1.15f);
            slides.Add(slide2);

            // Slide 3: Power-Ups Showcase
            GameObject slide3 = new GameObject("Slide_3_PowerUps");
            slide3.transform.SetParent(turntableObj.transform, false);
            SpawnNormalizedShowcaseModel(shieldAsset, slide3.transform, "PreviewShield", new Vector3(-1.45f, 0.85f, 0f), Quaternion.identity, 1.15f);
            SpawnNormalizedShowcaseModel(speedAsset, slide3.transform, "PreviewSpeedUp", new Vector3(0f, 0.85f, -0.3f), Quaternion.identity, 1.15f);
            SpawnNormalizedShowcaseModel(lengthAsset, slide3.transform, "PreviewLengthUp", new Vector3(1.45f, 0.85f, 0f), Quaternion.identity, 1.15f);
            slides.Add(slide3);

            for (int i = 0; i < slides.Count; i++)
            {
                slides[i].SetActive(i == 0);
            }

            return slides;
        }

        private static void SpawnNormalizedShowcaseModel(GameObject asset, Transform parent, string name, Vector3 localPos, Quaternion localRot, float targetMaxDimension)
        {
            if (asset == null) return;
            GameObject wrapper = new GameObject(name);
            wrapper.transform.SetParent(parent, false);
            wrapper.transform.localPosition = localPos;
            wrapper.transform.localRotation = localRot;

            GameObject instance = Object.Instantiate(asset, wrapper.transform);
            instance.name = "Model";
            foreach (Collider col in instance.GetComponentsInChildren<Collider>(true))
            {
                Object.DestroyImmediate(col);
            }

            Renderer[] rends = instance.GetComponentsInChildren<Renderer>(true);
            if (rends.Length > 0)
            {
                Bounds bounds = rends[0].bounds;
                for (int i = 1; i < rends.Length; i++) bounds.Encapsulate(rends[i].bounds);
                float maxDim = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
                if (maxDim > 0.001f)
                {
                    float s = targetMaxDimension / maxDim;
                    instance.transform.localScale = Vector3.one * s;
                    instance.transform.localPosition = new Vector3(-bounds.center.x * s, -bounds.min.y * s, -bounds.center.z * s);
                }
            }
        }

        // =========================================================================
        // MAIN CANVAS & COMPLETE EDITABLE HIERARCHY (Matches Both Mockups!)
        // =========================================================================

        private static Canvas RebuildLobbyCanvas(Scene lobbyScene, ManajerJaringan manajer, RenderTexture showcaseRT, GameObject showcaseTurntable, List<GameObject> showcaseSlides)
        {
            foreach (GameObject root in lobbyScene.GetRootGameObjects())
            {
                if (root.name == "Canvas")
                {
                    Object.DestroyImmediate(root);
                }
            }

            GameObject canvasObj = new GameObject("Canvas", typeof(RectTransform));
            SceneManager.MoveGameObjectToScene(canvasObj, lobbyScene);

            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasObj.AddComponent<GraphicRaycaster>();

            LobbyUIController controller = canvasObj.AddComponent<LobbyUIController>();
            controller.manajerJaringan = manajer;
            controller.showcaseTurntable = showcaseTurntable != null ? showcaseTurntable.transform : null;
            controller.showcaseSlides = showcaseSlides;

            // 1. Background Image using Assets/UI/bg.png
            GameObject bgObj = CreateUIObject("BackgroundImage", canvasObj.transform);
            StretchFull(bgObj);
            Image bgImg = bgObj.AddComponent<Image>();
            bgImg.sprite = _bgSprite;
            bgImg.type = Image.Type.Simple;
            bgImg.preserveAspect = false;
            bgImg.color = Color.white;

            // Subtle dark overlay for crisp text readability
            GameObject bgTint = CreateUIObject("BackgroundOverlay", bgObj.transform);
            StretchFull(bgTint);
            Image tintImg = bgTint.AddComponent<Image>();
            tintImg.color = new Color(0.05f, 0.07f, 0.14f, 0.35f);
            tintImg.raycastTarget = false;

            // 2. Shared Top Header Bar (Online status + Sub-header compact logo)
            BuildSharedHeader(canvasObj.transform, controller, manajer);

            // 3. Main Menu Panel (PanelLogin -> Screen 1 Mockup)
            BuildMainMenuPanel(canvasObj.transform, manajer, controller, showcaseRT);

            // 4. Unified Room Hub (RoomPanel -> Screen 2 Mockup)
            BuildRoomHubPanel(canvasObj.transform, manajer, controller);

            // 5. Waiting Room (GamePanel -> inside room before Start Game)
            BuildWaitingRoomPanel(canvasObj.transform, manajer);

            // 6. Quick Matchmaking Overlay (RoomAcakPanel)
            BuildJoinRandomOverlay(canvasObj.transform, manajer);

            // 7. Tutorial & Copyright Warning Modals
            BuildTutorialModal(canvasObj.transform, controller);
            BuildCopyrightWarningModal(canvasObj.transform, controller);

            // 8. Shared Footer Info & Keyboard Hint Bar
            BuildSharedFooter(canvasObj.transform, controller, manajer);

            // Initial Edit Mode Visibility: Show Main Menu clean so user immediately sees Mockup 1!
            if (manajer.PanelLogin != null) manajer.PanelLogin.SetActive(true);
            if (manajer.RoomPanel != null) manajer.RoomPanel.SetActive(false);
            if (manajer.GamePanel != null) manajer.GamePanel.SetActive(false);
            if (manajer.RoomAcakPanel != null) manajer.RoomAcakPanel.SetActive(false);

            manajer.BuatRoomPanel = manajer.RoomPanel;
            manajer.DaftarRoomPanel = manajer.RoomPanel;

            return canvas;
        }

        private static void BuildSharedHeader(Transform parent, LobbyUIController controller, ManajerJaringan manajer)
        {
            GameObject headerBar = CreateUIObject("HeaderBar", parent);
            RectTransform hrt = headerBar.GetComponent<RectTransform>();
            hrt.anchorMin = new Vector2(0f, 1f);
            hrt.anchorMax = new Vector2(1f, 1f);
            hrt.pivot = new Vector2(0.5f, 1f);
            hrt.anchoredPosition = Vector2.zero;
            hrt.sizeDelta = new Vector2(0f, 108f);

            // SubHeader compact logo + separator line (shown when inside RoomHub / GamePanel)
            GameObject subHeader = CreateUIObject("SubHeaderBar", headerBar.transform);
            StretchFull(subHeader);
            controller.subHeaderBarObject = subHeader;

            BuildNeonRideLogo(subHeader.transform, "CompactLogo", new Vector2(56f, -6f), new Vector2(215f, 94f));

            GameObject dividerLine = CreateUIObject("HeaderLine", subHeader.transform);
            RectTransform dlrt = dividerLine.GetComponent<RectTransform>();
            dlrt.anchorMin = new Vector2(0f, 0f);
            dlrt.anchorMax = new Vector2(1f, 0f);
            dlrt.pivot = new Vector2(0.5f, 0f);
            dlrt.anchoredPosition = new Vector2(0f, 2f);
            dlrt.sizeDelta = new Vector2(-120f, 2f);
            Image dlImg = dividerLine.AddComponent<Image>();
            dlImg.color = new Color(0.36f, 0.94f, 0.88f, 0.42f);
            dlImg.raycastTarget = false;

            // Hidden by default in Edit Mode because PanelLogin (MainMenu) is visible first
            subHeader.SetActive(false);

            // Status Koneksi subtle label bottom-above footer or in header
            GameObject statusDiag = CreateUIObject("StatusKoneksi", headerBar.transform);
            RectTransform sdrt = statusDiag.GetComponent<RectTransform>();
            sdrt.anchorMin = new Vector2(0.5f, 1f);
            sdrt.anchorMax = new Vector2(0.5f, 1f);
            sdrt.pivot = new Vector2(0.5f, 1f);
            sdrt.anchoredPosition = new Vector2(0f, -18f);
            sdrt.sizeDelta = new Vector2(520f, 30f);
            TMP_Text diagTMP = CreateTMP(statusDiag, "Status Koneksi: Disconnected", 15f, TextAlignmentOptions.Center, new Color(0.55f, 0.68f, 0.82f, 0.7f), _bodyFont);
            manajer.statusKoneksi = diagTMP;

            // Online Status Pill (Top-Right, matches both mockups!)
            GameObject onlinePill = CreateUIObject("OnlineStatusPill", headerBar.transform);
            RectTransform oprt = onlinePill.GetComponent<RectTransform>();
            oprt.anchorMin = new Vector2(1f, 1f);
            oprt.anchorMax = new Vector2(1f, 1f);
            oprt.pivot = new Vector2(1f, 1f);
            oprt.anchoredPosition = new Vector2(-64f, -24f);
            oprt.sizeDelta = new Vector2(390f, 54f);
            ApplySlicedSprite(onlinePill, _pillFrameSprite, new Color(0.88f, 0.94f, 1f, 0.98f), 6.2f);
            controller.onlineStatusRoot = onlinePill;

            // Online green/cyan dot
            GameObject dotObj = CreateUIObject("OnlineDot", onlinePill.transform);
            RectTransform drt = dotObj.GetComponent<RectTransform>();
            drt.anchorMin = new Vector2(0f, 0.5f);
            drt.anchorMax = new Vector2(0f, 0.5f);
            drt.anchoredPosition = new Vector2(36f, 0f);
            drt.sizeDelta = new Vector2(14f, 14f);
            Image dotImg = dotObj.AddComponent<Image>();
            dotImg.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            dotImg.color = new Color(0.28f, 0.96f, 0.65f, 1f);
            controller.onlineDotImage = dotImg;

            GameObject onlLblObj = CreateUIObject("OnlineLabel", onlinePill.transform);
            RectTransform olrt = onlLblObj.GetComponent<RectTransform>();
            olrt.anchorMin = new Vector2(0f, 0.5f);
            olrt.anchorMax = new Vector2(0f, 0.5f);
            olrt.anchoredPosition = new Vector2(96f, 0f);
            olrt.sizeDelta = new Vector2(96f, 34f);
            controller.onlineStatusLabel = CreateTMP(onlLblObj, "Online", 19f, TextAlignmentOptions.Left, Color.white, _bodyFont);

            // Vertical divider
            GameObject sepObj = CreateUIObject("Divider", onlinePill.transform);
            RectTransform seprt = sepObj.GetComponent<RectTransform>();
            seprt.anchorMin = new Vector2(0f, 0.5f);
            seprt.anchorMax = new Vector2(0f, 0.5f);
            seprt.anchoredPosition = new Vector2(158f, 0f);
            seprt.sizeDelta = new Vector2(2f, 24f);
            Image sepImg = sepObj.AddComponent<Image>();
            sepImg.color = new Color(1f, 1f, 1f, 0.3f);

            // Geometric two-person icon (no emoji dependency)
            BuildPeopleSilhouetteIcon(onlinePill.transform, new Vector2(186f, 0f));

            GameObject cntObj = CreateUIObject("PlayersOnlineText", onlinePill.transform);
            RectTransform crt = cntObj.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0f, 0.5f);
            crt.anchorMax = new Vector2(0f, 0.5f);
            crt.anchoredPosition = new Vector2(290f, 0f);
            crt.sizeDelta = new Vector2(180f, 34f);
            controller.onlinePlayersCountText = CreateTMP(cntObj, "0 Player(s) Online", 18f, TextAlignmentOptions.Left, new Color(0.86f, 0.94f, 1f), _bodyFont);
        }

        private static void BuildMainMenuPanel(Transform parent, ManajerJaringan manajer, LobbyUIController controller, RenderTexture showcaseRT)
        {
            GameObject menuPanel = CreateUIObject("PanelLogin", parent);
            StretchFull(menuPanel);
            manajer.PanelLogin = menuPanel;

            // Hero "NEON RIDER" Logo (Top-Left using Assets/UI/logoNeon RIde.png)
            GameObject heroLogo = BuildNeonRideLogo(menuPanel.transform, "MainMenuHeroLogo", new Vector2(128f, -58f), new Vector2(480f, 224f));
            controller.menuHeroLogoObject = heroLogo;

            // Compact Pilot Callsign Input Row right above buttons
            GameObject pilotRow = CreateUIObject("PilotCallsignRow", menuPanel.transform);
            RectTransform prt = pilotRow.GetComponent<RectTransform>();
            prt.anchorMin = new Vector2(0f, 0.5f);
            prt.anchorMax = new Vector2(0f, 0.5f);
            prt.pivot = new Vector2(0f, 0.5f);
            prt.anchoredPosition = new Vector2(128f, 128f);
            prt.sizeDelta = new Vector2(490f, 52f);
            ApplySlicedSprite(pilotRow, _pillFrameSprite, Color.white, 6f);

            GameObject pilotLblObj = CreateUIObject("PilotLabel", pilotRow.transform);
            RectTransform plrt = pilotLblObj.GetComponent<RectTransform>();
            plrt.anchorMin = new Vector2(0f, 0.5f);
            plrt.anchorMax = new Vector2(0f, 0.5f);
            plrt.anchoredPosition = new Vector2(74f, 0f);
            plrt.sizeDelta = new Vector2(90f, 34f);
            CreateTMP(pilotLblObj, "PILOT", 16f, TextAlignmentOptions.Left, new Color(0.36f, 0.94f, 0.88f), _bodyFont);

            TMP_InputField nameInput = CreateStyledInputField(pilotRow.transform, "InputNamaPlayer", new Vector2(46f, 0f), new Vector2(325f, 36f), "Masukkan nickname...");
            manajer.NamaPlayer = nameInput;

            // Left Vertical Menu Stack (Matching Mockup 1 exact spacing & proportions)
            GameObject menuColumn = CreateUIObject("MainMenuButtons", menuPanel.transform);
            RectTransform mcrt = menuColumn.GetComponent<RectTransform>();
            mcrt.anchorMin = new Vector2(0f, 0.5f);
            mcrt.anchorMax = new Vector2(0f, 0.5f);
            mcrt.pivot = new Vector2(0f, 0.5f);
            mcrt.anchoredPosition = new Vector2(128f, -110f);
            mcrt.sizeDelta = new Vector2(540f, 370f);

            controller.mainMenuEntries.Clear();

            var e0 = CreateMockupMenuButton(
                menuColumn.transform, "PlayOnlineButton", new Vector2(0f, 130f), new Vector2(510f, 78f),
                _iconPlaySprite, "Play Online", "Join or create a multiplayer room.", 0, true, manajer.OnPlayOnlineButtonClicked
            );
            var e1 = CreateMockupMenuButton(
                menuColumn.transform, "SettingsButton", new Vector2(0f, 40f), new Vector2(510f, 68f),
                _iconSettingSprite, "Settings", "Atur volume musik, efek suara, mute, dan mode layar.", 1, false, controller.OpenOptions
            );
            var e2 = CreateMockupMenuButton(
                menuColumn.transform, "TutorialButton", new Vector2(0f, -44f), new Vector2(510f, 68f),
                _iconRestartSprite, "Tutorial", "Pelajari kontrol mobil, mode Tron & Bomb Tag, serta Power-Up.", 2, false, controller.OpenTutorial
            );
            var e3 = CreateMockupMenuButton(
                menuColumn.transform, "QuitGameButton", new Vector2(0f, -128f), new Vector2(510f, 68f),
                _iconExitSprite, "Quit Game", "Keluar dari aplikasi game.", 3, false, manajer.QuitGame
            );

            controller.mainMenuEntries.Add(e0);
            controller.mainMenuEntries.Add(e1);
            controller.mainMenuEntries.Add(e2);
            controller.mainMenuEntries.Add(e3);

            // Right Showcase Card (Matching Mockup 1 Right Preview Card!)
            GameObject previewCard = CreateUIObject("PreviewCard", menuPanel.transform);
            RectTransform pcrt = previewCard.GetComponent<RectTransform>();
            pcrt.anchorMin = new Vector2(1f, 0.5f);
            pcrt.anchorMax = new Vector2(1f, 0.5f);
            pcrt.pivot = new Vector2(1f, 0.5f);
            pcrt.anchoredPosition = new Vector2(-100f, -40f);
            pcrt.sizeDelta = new Vector2(940f, 520f);
            ApplySlicedSprite(previewCard, _panelFrameSprite, Color.white, 4.2f);

            // Masked Viewport inside card
            GameObject viewport = CreateUIObject("PreviewViewport", previewCard.transform);
            RectTransform vrt = viewport.GetComponent<RectTransform>();
            vrt.anchorMin = Vector2.zero;
            vrt.anchorMax = Vector2.one;
            vrt.offsetMin = new Vector2(22f, 22f);
            vrt.offsetMax = new Vector2(-22f, -22f);
            Image vpImg = viewport.AddComponent<Image>();
            vpImg.color = new Color(0.06f, 0.09f, 0.16f, 1f);
            Mask vpMask = viewport.AddComponent<Mask>();
            vpMask.showMaskGraphic = true;

            GameObject rawObj = CreateUIObject("Showcase3DRender", viewport.transform);
            StretchFull(rawObj);
            RawImage raw = rawObj.AddComponent<RawImage>();
            raw.texture = showcaseRT;
            raw.color = Color.white;

            // Subtle bottom gradient caption bar inside viewport
            GameObject capBar = CreateUIObject("CaptionBar", viewport.transform);
            RectTransform cbrt = capBar.GetComponent<RectTransform>();
            cbrt.anchorMin = new Vector2(0f, 0f);
            cbrt.anchorMax = new Vector2(1f, 0f);
            cbrt.pivot = new Vector2(0.5f, 0f);
            cbrt.anchoredPosition = Vector2.zero;
            cbrt.sizeDelta = new Vector2(0f, 68f);
            Image capBg = capBar.AddComponent<Image>();
            capBg.color = new Color(0.06f, 0.09f, 0.16f, 0.85f);

            GameObject capTxtObj = CreateUIObject("PreviewCaptionText", capBar.transform);
            RectTransform ctxtRt = capTxtObj.GetComponent<RectTransform>();
            ctxtRt.anchorMin = Vector2.zero;
            ctxtRt.anchorMax = Vector2.one;
            ctxtRt.offsetMin = new Vector2(26f, 0f);
            ctxtRt.offsetMax = new Vector2(-26f, 0f);
            controller.previewCaptionText = CreateTMP(capTxtObj, "Race with your friends!", 26f, TextAlignmentOptions.Left, Color.white, _bodyFont);

            // Top-Right Carousel Dots (● ○ ○ ○)
            GameObject dotsRow = CreateUIObject("CarouselDots", viewport.transform);
            RectTransform drt = dotsRow.GetComponent<RectTransform>();
            drt.anchorMin = new Vector2(1f, 1f);
            drt.anchorMax = new Vector2(1f, 1f);
            drt.pivot = new Vector2(1f, 1f);
            drt.anchoredPosition = new Vector2(-24f, -22f);
            drt.sizeDelta = new Vector2(130f, 24f);

            controller.previewDotButtons.Clear();
            controller.previewDotImages.Clear();
            Sprite knobSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            for (int i = 0; i < 4; i++)
            {
                GameObject dObj = CreateUIObject("Dot_" + i, dotsRow.transform);
                RectTransform dRect = dObj.GetComponent<RectTransform>();
                dRect.anchorMin = new Vector2(0f, 0.5f);
                dRect.anchorMax = new Vector2(0f, 0.5f);
                dRect.anchoredPosition = new Vector2(18f + i * 30f, 0f);
                dRect.sizeDelta = new Vector2(18f, 18f);
                Image dImg = dObj.AddComponent<Image>();
                dImg.sprite = knobSprite;
                dImg.color = i == 0 ? Color.white : new Color(0.45f, 0.52f, 0.65f, 0.55f);
                Button dBtn = dObj.AddComponent<Button>();
                controller.previewDotButtons.Add(dBtn);
                controller.previewDotImages.Add(dImg);
            }
        }

        private static void BuildRoomHubPanel(Transform parent, ManajerJaringan manajer, LobbyUIController controller)
        {
            GameObject roomPanel = CreateUIObject("RoomPanel", parent);
            StretchFull(roomPanel);
            manajer.RoomPanel = roomPanel;

            // --- Sub-navigation row (Back + Room Title + 3 Tabs) ---
            GameObject backBtnObj = CreateUIObject("BackButton", roomPanel.transform);
            RectTransform bbrt = backBtnObj.GetComponent<RectTransform>();
            bbrt.anchorMin = new Vector2(0f, 1f);
            bbrt.anchorMax = new Vector2(0f, 1f);
            bbrt.pivot = new Vector2(0f, 1f);
            bbrt.anchoredPosition = new Vector2(64f, -124f);
            bbrt.sizeDelta = new Vector2(168f, 54f);
            ApplySlicedSprite(backBtnObj, _pillFrameSprite, Color.white, 6f);
            Button backBtn = backBtnObj.AddComponent<Button>();
            UnityEventTools.AddPersistentListener(backBtn.onClick, manajer.OnBackToMainMenuClicked);
            controller.roomBackButton = backBtn;

            GameObject backIcon = CreateUIObject("BackIcon", backBtnObj.transform);
            RectTransform birt = backIcon.GetComponent<RectTransform>();
            birt.anchorMin = new Vector2(0f, 0.5f);
            birt.anchorMax = new Vector2(0f, 0.5f);
            birt.anchoredPosition = new Vector2(36f, 0f);
            birt.sizeDelta = new Vector2(30f, 30f);
            CreateTMP(backIcon, "<", 24f, TextAlignmentOptions.Center, new Color(0.36f, 0.94f, 0.88f), _displayFont);

            GameObject backLbl = CreateUIObject("Label", backBtnObj.transform);
            RectTransform blrt = backLbl.GetComponent<RectTransform>();
            blrt.anchorMin = Vector2.zero;
            blrt.anchorMax = Vector2.one;
            blrt.offsetMin = new Vector2(36f, 0f);
            blrt.offsetMax = new Vector2(-10f, 0f);
            CreateTMP(backLbl, "Back", 22f, TextAlignmentOptions.Center, Color.white, _bodyFont);

            // "Room" Banner Title
            GameObject bannerObj = CreateUIObject("RoomTitleBanner", roomPanel.transform);
            RectTransform bnrt = bannerObj.GetComponent<RectTransform>();
            bnrt.anchorMin = new Vector2(0f, 1f);
            bnrt.anchorMax = new Vector2(0f, 1f);
            bnrt.pivot = new Vector2(0f, 1f);
            bnrt.anchoredPosition = new Vector2(252f, -120f);
            bnrt.sizeDelta = new Vector2(460f, 62f);
            Image bnBg = bannerObj.AddComponent<Image>();
            bnBg.color = new Color(0.14f, 0.19f, 0.30f, 0.85f);

            GameObject roomTitleObj = CreateUIObject("TitleText", bannerObj.transform);
            RectTransform rtrt = roomTitleObj.GetComponent<RectTransform>();
            rtrt.anchorMin = Vector2.zero;
            rtrt.anchorMax = Vector2.one;
            rtrt.offsetMin = new Vector2(26f, 0f);
            rtrt.offsetMax = new Vector2(-16f, 0f);
            TMP_Text rTitle = CreateTMP(roomTitleObj, "Room", 38f, TextAlignmentOptions.Left, Color.white, _displayFont);
            rTitle.fontStyle = FontStyles.Bold | FontStyles.Italic;

            controller.roomTabs.Clear();

            // --- LEFT CARD: Create Room ---
            GameObject createCard = CreateUIObject("CreateRoomCard", roomPanel.transform);
            RectTransform ccrt = createCard.GetComponent<RectTransform>();
            ccrt.anchorMin = new Vector2(0f, 0.5f);
            ccrt.anchorMax = new Vector2(0f, 0.5f);
            ccrt.pivot = new Vector2(0f, 0.5f);
            ccrt.anchoredPosition = new Vector2(64f, 12f);
            ccrt.sizeDelta = new Vector2(610f, 620f);
            ApplySlicedSprite(createCard, _panelFrameSprite, Color.white, 4.2f);
            createCard.AddComponent<CanvasGroup>();

            // Create Room Header
            CreateSquareHeaderIcon(createCard.transform, new Vector2(58f, -54f), _boxFrameSprite, "+");
            GameObject crTitle = CreateUIObject("CreateTitle", createCard.transform);
            SetTopLeftRect(crTitle, new Vector2(102f, -34f), new Vector2(440f, 34f));
            CreateTMP(crTitle, "Create Room", 26f, TextAlignmentOptions.Left, Color.white, _bodyFont);

            GameObject crSub = CreateUIObject("CreateSub", createCard.transform);
            SetTopLeftRect(crSub, new Vector2(102f, -66f), new Vector2(460f, 24f));
            CreateTMP(crSub, "Buat room baru dan atur pengaturannya.", 15f, TextAlignmentOptions.Left, new Color(0.68f, 0.76f, 0.88f), _bodyFont);

            // Row 1: Room Name Input
            GameObject rnLbl = CreateUIObject("LabelRoomName", createCard.transform);
            SetTopLeftRect(rnLbl, new Vector2(40f, -116f), new Vector2(180f, 42f));
            CreateTMP(rnLbl, "Room Name", 20f, TextAlignmentOptions.Left, Color.white, _bodyFont);

            GameObject rnBg = CreateUIObject("InputRoomNameBg", createCard.transform);
            SetTopLeftRect(rnBg, new Vector2(228f, -114f), new Vector2(342f, 46f));
            ApplySlicedSprite(rnBg, _pillFrameSprite, Color.white, 6f);
            manajer.InputNamaRoom = CreateStyledInputField(rnBg.transform, "InputNamaRoom", Vector2.zero, new Vector2(310f, 36f), "Masukkan nama room...");

            // Row 2: Max Players Stepper (< 2 >)
            controller.maxPlayersRow = CreateRoomStepperRow(createCard.transform, "MaxPlayersRow", -170f, "Max Players", "2",
                out controller.maxPlayerPrevBtn, out controller.maxPlayerValueText, out controller.maxPlayerNextBtn);

            // Row 3: Mode Stepper (< Tron >)
            CreateRoomStepperRow(createCard.transform, "ModeRow", -226f, "Mode", "Tron",
                out controller.modePrevBtn, out controller.modeValueText, out controller.modeNextBtn);

            // Row 4 (Tron / Bomb Tag): Map Stepper (< Random >)
            controller.mapRow = CreateRoomStepperRow(createCard.transform, "MapRow", -282f, "Map", "Random",
                out controller.mapPrevBtn, out controller.mapValueText, out controller.mapNextBtn);

            // Row 4b & 5b (Dancing Line): Song Copyright Filter & Song Selection
            controller.songFilterRow = CreateRoomStepperRow(createCard.transform, "SongFilterRow", -282f, "Filter Lagu", "Semua Lagu",
                out controller.songFilterPrevBtn, out controller.songFilterValueText, out controller.songFilterNextBtn);
            controller.songFilterRow.SetActive(false);

            controller.songSelectRow = CreateRoomStepperRow(createCard.transform, "SongSelectRow", -338f, "Pilih Lagu", "Mr. Brightside [©]",
                out controller.songPrevBtn, out controller.songValueText, out controller.songNextBtn);
            controller.songSelectRow.SetActive(false);

            GameObject dlInfoObj = CreateUIObject("DancingLineInfoText", createCard.transform);
            SetTopLeftRect(dlInfoObj, new Vector2(40f, -396f), new Vector2(530f, 42f));
            TMP_Text dlInfoTxt = CreateTMP(dlInfoObj, "Split Screen 2P  •  Lagu Copyright  •  148 BPM", 15f, TextAlignmentOptions.Center, new Color(0.75f, 0.88f, 1f), _bodyFont);
            dlInfoTxt.textWrappingMode = TextWrappingModes.Normal;
            controller.dancingLineInfoText = dlInfoTxt;
            dlInfoObj.SetActive(false);

            // Hidden functional Dropdowns kept cleanly inside CreateRoomCard for ManajerJaringan serialization
            GameObject hiddenDds = CreateUIObject("SyncedDropdowns", createCard.transform);
            hiddenDds.SetActive(false);
            manajer.DropdownMaxPlayer = CreateUtilityDropdown(hiddenDds.transform, "DropdownMaxPlayer", new List<string> { "2", "3", "4", "5", "6" });
            manajer.DropdownMap = CreateUtilityDropdown(hiddenDds.transform, "DropdownMap", new List<string> { "Random", "Grid Arena", "Neon City" });
            manajer.DropdownGameMode = CreateUtilityDropdown(hiddenDds.transform, "DropdownGameMode", new List<string> { "Tron", "Bomb Tag", "Dancing Line" });

            // Bottom Primary CTA Button ("Create Room")
            GameObject createCtaObj = CreateUIObject("CreateRoomCTAButton", createCard.transform);
            RectTransform ctaRt = createCtaObj.GetComponent<RectTransform>();
            ctaRt.anchorMin = new Vector2(0.5f, 0f);
            ctaRt.anchorMax = new Vector2(0.5f, 0f);
            ctaRt.pivot = new Vector2(0.5f, 0f);
            ctaRt.anchoredPosition = new Vector2(0f, 32f);
            ctaRt.sizeDelta = new Vector2(530f, 68f);
            ApplySlicedSprite(createCtaObj, _pillFrameSprite, Color.white, 5.5f);

            GameObject ctaFill = CreateUIObject("InnerHighlight", createCtaObj.transform);
            RectTransform cfrt = ctaFill.GetComponent<RectTransform>();
            cfrt.anchorMin = Vector2.zero;
            cfrt.anchorMax = Vector2.one;
            cfrt.offsetMin = new Vector2(12f, 8f);
            cfrt.offsetMax = new Vector2(-12f, -8f);
            Image ctaFillImg = ctaFill.AddComponent<Image>();
            ctaFillImg.color = new Color(0.89f, 0.93f, 0.98f, 1f);

            BuildPeopleSilhouetteIcon(createCtaObj.transform, new Vector2(150f, 0f), new Color(0.10f, 0.14f, 0.22f, 1f));

            GameObject ctaLbl = CreateUIObject("Text (TMP)", createCtaObj.transform);
            StretchFull(ctaLbl);
            TMP_Text ctaText = CreateTMP(ctaLbl, "Create Room", 25f, TextAlignmentOptions.Center, new Color(0.10f, 0.14f, 0.22f, 1f), _bodyFont);
            ctaText.margin = new Vector4(36f, 0f, 0f, 0f);

            Button createBtn = createCtaObj.AddComponent<Button>();
            UnityEventTools.AddPersistentListener(createBtn.onClick, manajer.OnRoomCreateButtonClicked);
            controller.createRoomSubmitButton = createBtn;

            // --- RIGHT CARD: Daftar Room ---
            GameObject listCard = CreateUIObject("DaftarRoomCard", roomPanel.transform);
            RectTransform lcrt = listCard.GetComponent<RectTransform>();
            lcrt.anchorMin = new Vector2(1f, 0.5f);
            lcrt.anchorMax = new Vector2(1f, 0.5f);
            lcrt.pivot = new Vector2(1f, 0.5f);
            lcrt.anchoredPosition = new Vector2(-64f, 12f);
            lcrt.sizeDelta = new Vector2(1150f, 620f);
            ApplySlicedSprite(listCard, _panelFrameSprite, Color.white, 4.2f);
            listCard.AddComponent<CanvasGroup>();

            CreateSquareHeaderIcon(listCard.transform, new Vector2(58f, -54f), _boxFrameSprite, "=");
            GameObject drTitle = CreateUIObject("DaftarTitle", listCard.transform);
            SetTopLeftRect(drTitle, new Vector2(102f, -38f), new Vector2(380f, 34f));
            CreateTMP(drTitle, "Daftar Room", 26f, TextAlignmentOptions.Left, Color.white, _bodyFont);

            // Refresh Button top-right
            GameObject refreshObj = CreateUIObject("RefreshButton", listCard.transform);
            RectTransform rfrt = refreshObj.GetComponent<RectTransform>();
            rfrt.anchorMin = new Vector2(1f, 1f);
            rfrt.anchorMax = new Vector2(1f, 1f);
            rfrt.pivot = new Vector2(1f, 1f);
            rfrt.anchoredPosition = new Vector2(-34f, -30f);
            rfrt.sizeDelta = new Vector2(164f, 46f);
            ApplySlicedSprite(refreshObj, _pillFrameSprite, Color.white, 6f);
            Button refreshBtn = refreshObj.AddComponent<Button>();
            UnityEventTools.AddPersistentListener(refreshBtn.onClick, manajer.RefreshRoomList);
            controller.roomRefreshButton = refreshBtn;

            GameObject rfIcon = CreateUIObject("RefreshIcon", refreshObj.transform);
            RectTransform rfirt = rfIcon.GetComponent<RectTransform>();
            rfirt.anchorMin = new Vector2(0f, 0.5f);
            rfirt.anchorMax = new Vector2(0f, 0.5f);
            rfirt.anchoredPosition = new Vector2(28f, 0f);
            rfirt.sizeDelta = new Vector2(28f, 28f);
            Image rfImg = rfIcon.AddComponent<Image>();
            rfImg.sprite = _iconRestartSprite;
            rfImg.preserveAspect = true;

            GameObject rfLbl = CreateUIObject("Label", refreshObj.transform);
            RectTransform rflrt = rfLbl.GetComponent<RectTransform>();
            rflrt.anchorMin = Vector2.zero;
            rflrt.anchorMax = Vector2.one;
            rflrt.offsetMin = new Vector2(34f, 0f);
            rflrt.offsetMax = new Vector2(-8f, 0f);
            CreateTMP(rfLbl, "Refresh", 19f, TextAlignmentOptions.Center, Color.white, _bodyFont);

            // Table Header Row (Room Name | Players | Map | Mode | Ping)
            GameObject tblHead = CreateUIObject("TableHeader", listCard.transform);
            RectTransform thrt = tblHead.GetComponent<RectTransform>();
            thrt.anchorMin = new Vector2(0f, 1f);
            thrt.anchorMax = new Vector2(1f, 1f);
            thrt.pivot = new Vector2(0.5f, 1f);
            thrt.anchoredPosition = new Vector2(0f, -94f);
            thrt.sizeDelta = new Vector2(-68f, 34f);

            AddTableColumnHeader(tblHead.transform, "H_RoomName", 0.02f, 0.37f, "Room Name", TextAlignmentOptions.Left);
            AddTableColumnHeader(tblHead.transform, "H_Players", 0.37f, 0.51f, "Players", TextAlignmentOptions.Center);
            AddTableColumnHeader(tblHead.transform, "H_Map", 0.51f, 0.70f, "Map", TextAlignmentOptions.Center);
            AddTableColumnHeader(tblHead.transform, "H_Mode", 0.70f, 0.85f, "Mode", TextAlignmentOptions.Center);
            AddTableColumnHeader(tblHead.transform, "H_Ping", 0.85f, 0.98f, "Ping", TextAlignmentOptions.Center);

            GameObject headSep = CreateUIObject("HeaderDivider", listCard.transform);
            RectTransform hsrt = headSep.GetComponent<RectTransform>();
            hsrt.anchorMin = new Vector2(0f, 1f);
            hsrt.anchorMax = new Vector2(1f, 1f);
            hsrt.pivot = new Vector2(0.5f, 1f);
            hsrt.anchoredPosition = new Vector2(0f, -130f);
            hsrt.sizeDelta = new Vector2(-68f, 2f);
            Image hsImg = headSep.AddComponent<Image>();
            hsImg.color = new Color(0.36f, 0.94f, 0.88f, 0.35f);

            // ContentRoomList Container (VerticalLayoutGroup for crisp 5-row page)
            GameObject contentObj = CreateUIObject("ContentRoomList", listCard.transform);
            RectTransform cntRt = contentObj.GetComponent<RectTransform>();
            cntRt.anchorMin = new Vector2(0f, 0f);
            cntRt.anchorMax = new Vector2(1f, 1f);
            cntRt.offsetMin = new Vector2(34f, 76f);
            cntRt.offsetMax = new Vector2(-34f, -138f);
            VerticalLayoutGroup vlg = contentObj.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 8f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            manajer.ContentRoomList = contentObj.transform;

            // Empty Room List Notice
            GameObject emptyObj = CreateUIObject("RoomListEmptyText", listCard.transform);
            RectTransform ert = emptyObj.GetComponent<RectTransform>();
            ert.anchorMin = new Vector2(0.5f, 0.5f);
            ert.anchorMax = new Vector2(0.5f, 0.5f);
            ert.anchoredPosition = new Vector2(0f, -15f);
            ert.sizeDelta = new Vector2(680f, 80f);
            manajer.RoomListEmptyText = CreateTMP(emptyObj, "Belum ada room aktif. Klik Create Room atau Join Random!", 20f, TextAlignmentOptions.Center, new Color(0.65f, 0.74f, 0.88f, 0.85f), _bodyFont);

            // Bottom-Right Pagination (< 1 / 1 >)
            GameObject pagRow = CreateUIObject("PaginationRow", listCard.transform);
            RectTransform pgrt = pagRow.GetComponent<RectTransform>();
            pgrt.anchorMin = new Vector2(1f, 0f);
            pgrt.anchorMax = new Vector2(1f, 0f);
            pgrt.pivot = new Vector2(1f, 0f);
            pgrt.anchoredPosition = new Vector2(-34f, 22f);
            pgrt.sizeDelta = new Vector2(210f, 40f);

            Button prevPageBtn = CreateArrowSquareButton(pagRow.transform, "PrevPageButton", new Vector2(-78f, 0f), new Vector2(40f, 38f), "<");
            UnityEventTools.AddPersistentListener(prevPageBtn.onClick, manajer.PrevRoomPage);
            controller.roomPrevPageButton = prevPageBtn;

            GameObject pageBox = CreateUIObject("RoomPageText", pagRow.transform);
            RectTransform pbrt = pageBox.GetComponent<RectTransform>();
            pbrt.anchorMin = new Vector2(0.5f, 0.5f);
            pbrt.anchorMax = new Vector2(0.5f, 0.5f);
            pbrt.anchoredPosition = Vector2.zero;
            pbrt.sizeDelta = new Vector2(90f, 36f);
            manajer.RoomPageText = CreateTMP(pageBox, "1 / 1", 20f, TextAlignmentOptions.Center, Color.white, _monoFont);

            Button nextPageBtn = CreateArrowSquareButton(pagRow.transform, "NextPageButton", new Vector2(78f, 0f), new Vector2(40f, 38f), ">");
            UnityEventTools.AddPersistentListener(nextPageBtn.onClick, manajer.NextRoomPage);
            controller.roomNextPageButton = nextPageBtn;

            // --- BOTTOM STRIP: Join Random Room ---
            GameObject joinStrip = CreateUIObject("JoinRandomCard", roomPanel.transform);
            RectTransform jsrt = joinStrip.GetComponent<RectTransform>();
            jsrt.anchorMin = new Vector2(0.5f, 0f);
            jsrt.anchorMax = new Vector2(0.5f, 0f);
            jsrt.pivot = new Vector2(0.5f, 0f);
            jsrt.anchoredPosition = new Vector2(0f, 84f);
            jsrt.sizeDelta = new Vector2(1792f, 102f);
            ApplySlicedSprite(joinStrip, _pillFrameSprite, Color.white, 5f);
            joinStrip.AddComponent<CanvasGroup>();

            CreateSquareHeaderIcon(joinStrip.transform, new Vector2(68f, -51f), _boxFrameSprite, "?");
            GameObject jrTitle = CreateUIObject("JoinRandomTitle", joinStrip.transform);
            RectTransform jtrt = jrTitle.GetComponent<RectTransform>();
            jtrt.anchorMin = new Vector2(0f, 0.5f);
            jtrt.anchorMax = new Vector2(0f, 0.5f);
            jtrt.anchoredPosition = new Vector2(340f, 14f);
            jtrt.sizeDelta = new Vector2(460f, 34f);
            CreateTMP(jrTitle, "Join Random Room", 26f, TextAlignmentOptions.Left, Color.white, _bodyFont);

            GameObject jrSub = CreateUIObject("JoinRandomSub", joinStrip.transform);
            RectTransform jsbrt = jrSub.GetComponent<RectTransform>();
            jsbrt.anchorMin = new Vector2(0f, 0.5f);
            jsbrt.anchorMax = new Vector2(0f, 0.5f);
            jsbrt.anchoredPosition = new Vector2(340f, -18f);
            jsbrt.sizeDelta = new Vector2(460f, 26f);
            CreateTMP(jrSub, "Masuk ke room acak dengan pemain lain.", 16f, TextAlignmentOptions.Left, new Color(0.68f, 0.76f, 0.88f), _bodyFont);

            GameObject joinBtnObj = CreateUIObject("JoinRandomButton", joinStrip.transform);
            RectTransform jbrt = joinBtnObj.GetComponent<RectTransform>();
            jbrt.anchorMin = new Vector2(1f, 0.5f);
            jbrt.anchorMax = new Vector2(1f, 0.5f);
            jbrt.pivot = new Vector2(1f, 0.5f);
            jbrt.anchoredPosition = new Vector2(-46f, 0f);
            jbrt.sizeDelta = new Vector2(280f, 60f);
            ApplySlicedSprite(joinBtnObj, _pillFrameSprite, Color.white, 5.5f);

            GameObject jFill = CreateUIObject("InnerHighlight", joinBtnObj.transform);
            RectTransform jfrt = jFill.GetComponent<RectTransform>();
            jfrt.anchorMin = Vector2.zero;
            jfrt.anchorMax = Vector2.one;
            jfrt.offsetMin = new Vector2(10f, 7f);
            jfrt.offsetMax = new Vector2(-10f, -7f);
            jFill.AddComponent<Image>().color = new Color(0.89f, 0.93f, 0.98f, 1f);

            GameObject jIcon = CreateUIObject("PlayIcon", joinBtnObj.transform);
            RectTransform jirt = jIcon.GetComponent<RectTransform>();
            jirt.anchorMin = new Vector2(0f, 0.5f);
            jirt.anchorMax = new Vector2(0f, 0.5f);
            jirt.anchoredPosition = new Vector2(82f, 0f);
            jirt.sizeDelta = new Vector2(30f, 30f);
            Image jIconImg = jIcon.AddComponent<Image>();
            jIconImg.sprite = _iconPlaySprite;
            jIconImg.preserveAspect = true;

            GameObject jLbl = CreateUIObject("Label", joinBtnObj.transform);
            StretchFull(jLbl);
            TMP_Text jTxt = CreateTMP(jLbl, "Join", 23f, TextAlignmentOptions.Center, new Color(0.10f, 0.14f, 0.22f, 1f), _bodyFont);
            jTxt.margin = new Vector4(24f, 0f, 0f, 0f);

            Button joinBtn = joinBtnObj.AddComponent<Button>();
            UnityEventTools.AddPersistentListener(joinBtn.onClick, manajer.OnJoinRandomRoomButtonClicked);
            controller.joinRandomJoinButton = joinBtn;
        }

        private static void BuildWaitingRoomPanel(Transform parent, ManajerJaringan manajer)
        {
            GameObject gamePanel = CreateUIObject("GamePanel", parent);
            StretchFull(gamePanel);
            manajer.GamePanel = gamePanel;

            GameObject modal = CreateUIObject("WaitingRoomCard", gamePanel.transform);
            RectTransform mrt = modal.GetComponent<RectTransform>();
            mrt.anchorMin = new Vector2(0.5f, 0.5f);
            mrt.anchorMax = new Vector2(0.5f, 0.5f);
            mrt.anchoredPosition = new Vector2(0f, -15f);
            mrt.sizeDelta = new Vector2(1060f, 660f);
            ApplySlicedSprite(modal, _panelFrameSprite, Color.white, 4f);

            GameObject header = CreateUIObject("HeaderText", modal.transform);
            SetTopCenterRect(header, new Vector2(0f, -38f), new Vector2(780f, 44f));
            CreateTMP(header, "WAITING ROOM", 32f, TextAlignmentOptions.Center, new Color(0.36f, 0.94f, 0.88f), _displayFont);

            GameObject infoObj = CreateUIObject("RoomInfoText", modal.transform);
            SetTopCenterRect(infoObj, new Vector2(0f, -92f), new Vector2(920f, 64f));
            manajer.RoomInfoText = CreateTMP(infoObj, "Room: --  |  Mode: TRON\nPlayers: 1/6", 20f, TextAlignmentOptions.Center, Color.white, _bodyFont);

            // Player List Scroll Area
            GameObject listBg = CreateUIObject("PlayersListContainer", modal.transform);
            RectTransform lbrt = listBg.GetComponent<RectTransform>();
            lbrt.anchorMin = Vector2.zero;
            lbrt.anchorMax = Vector2.one;
            lbrt.offsetMin = new Vector2(54f, 130f);
            lbrt.offsetMax = new Vector2(-54f, -165f);
            Image lbImg = listBg.AddComponent<Image>();
            lbImg.color = new Color(0.05f, 0.08f, 0.16f, 0.72f);

            GameObject content = CreateUIObject("Content", listBg.transform);
            RectTransform crt = content.GetComponent<RectTransform>();
            crt.anchorMin = Vector2.zero;
            crt.anchorMax = Vector2.one;
            crt.offsetMin = new Vector2(18f, 14f);
            crt.offsetMax = new Vector2(-18f, -14f);
            VerticalLayoutGroup vlg = content.AddComponent<VerticalLayoutGroup>();
            vlg.spacing = 10f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            manajer.daftarplayerContent = content;

            // Bottom Action Buttons: Keluar Room | Ganti Mode (Host) | Mulai (Host)
            GameObject leaveBtnObj = CreateActionPillButton(modal.transform, "Batal", new Vector2(-315f, 58f), new Vector2(250f, 58f), _iconExitSprite, "KELUAR ROOM", false);
            UnityEventTools.AddPersistentListener(leaveBtnObj.GetComponent<Button>().onClick, manajer.OnLeaveGameButtonClicked);

            GameObject modeBtnObj = CreateActionPillButton(modal.transform, "TombolGantiMode", new Vector2(0f, 58f), new Vector2(290f, 58f), _iconSettingSprite, "MODE: TRON", false);
            UnityEventTools.AddPersistentListener(modeBtnObj.GetComponent<Button>().onClick, manajer.OnToggleGameModeClicked);
            manajer.TombolGantiMode = modeBtnObj;
            manajer.ModeButtonText = modeBtnObj.GetComponentInChildren<TMP_Text>(true);

            GameObject startBtnObj = CreateActionPillButton(modal.transform, "Mulai", new Vector2(315f, 58f), new Vector2(250f, 58f), _iconPlaySprite, "MULAI GAME", true);
            UnityEventTools.AddPersistentListener(startBtnObj.GetComponent<Button>().onClick, manajer.OnStartGameButtonClicked);
            manajer.TombolMulaiGame = startBtnObj;
        }

        private static void BuildJoinRandomOverlay(Transform parent, ManajerJaringan manajer)
        {
            GameObject overlay = CreateUIObject("RoomAcakPanel", parent);
            StretchFull(overlay);
            Image dim = overlay.AddComponent<Image>();
            dim.color = new Color(0.02f, 0.04f, 0.09f, 0.78f);
            manajer.RoomAcakPanel = overlay;

            GameObject card = CreateUIObject("SearchingCard", overlay.transform);
            RectTransform crt = card.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0.5f, 0.5f);
            crt.anchorMax = new Vector2(0.5f, 0.5f);
            crt.sizeDelta = new Vector2(680f, 340f);
            ApplySlicedSprite(card, _panelFrameSprite, Color.white, 4.2f);

            GameObject tObj = CreateUIObject("TitleText", card.transform);
            SetTopCenterRect(tObj, new Vector2(0f, -64f), new Vector2(560f, 48f));
            CreateTMP(tObj, "MENCARI ROOM ACAK...", 30f, TextAlignmentOptions.Center, new Color(0.36f, 0.94f, 0.88f), _displayFont);

            GameObject descObj = CreateUIObject("Deskripsi", card.transform);
            SetTopCenterRect(descObj, new Vector2(0f, -138f), new Vector2(560f, 64f));
            CreateTMP(descObj, "Menghubungkan ke pertandingan multiplayer yang tersedia.\nJika kosong, room baru akan dibuat otomatis.", 18f, TextAlignmentOptions.Center, Color.white, _bodyFont);

            GameObject cancelObj = CreateActionPillButton(card.transform, "Batal", new Vector2(0f, 56f), new Vector2(240f, 56f), _iconExitSprite, "BATAL", false);
            UnityEventTools.AddPersistentListener(cancelObj.GetComponent<Button>().onClick, manajer.OnCancelButtonClicked);
        }

        private static void BuildTutorialModal(Transform parent, LobbyUIController controller)
        {
            GameObject backdrop = CreateUIObject("TutorialBackdrop", parent);
            StretchFull(backdrop);
            backdrop.AddComponent<Image>().color = new Color(0.02f, 0.04f, 0.09f, 0.80f);
            controller.tutorialBackdrop = backdrop;

            GameObject modal = CreateUIObject("TutorialModal", backdrop.transform);
            RectTransform mrt = modal.GetComponent<RectTransform>();
            mrt.anchorMin = new Vector2(0.5f, 0.5f);
            mrt.anchorMax = new Vector2(0.5f, 0.5f);
            mrt.sizeDelta = new Vector2(1060f, 620f);
            ApplySlicedSprite(modal, _panelFrameSprite, Color.white, 4f);

            GameObject title = CreateUIObject("TitleText", modal.transform);
            SetTopCenterRect(title, new Vector2(0f, -44f), new Vector2(600f, 48f));
            CreateTMP(title, "TUTORIAL & GAME MODES", 32f, TextAlignmentOptions.Center, new Color(0.36f, 0.94f, 0.88f), _displayFont);

            // Top-right Close X button
            GameObject closeObj = CreateUIObject("TutorialCloseButton", modal.transform);
            RectTransform clrt = closeObj.GetComponent<RectTransform>();
            clrt.anchorMin = new Vector2(1f, 1f);
            clrt.anchorMax = new Vector2(1f, 1f);
            clrt.anchoredPosition = new Vector2(-46f, -46f);
            clrt.sizeDelta = new Vector2(46f, 46f);
            Image clImg = closeObj.AddComponent<Image>();
            clImg.sprite = _iconExitSprite;
            clImg.preserveAspect = true;
            controller.tutorialCloseButton = closeObj.AddComponent<Button>();

            // Three Guide Cards
            BuildTutorialInfoBox(modal.transform, "CardControls", new Vector2(-310f, 0f),
                "KONTROL MOBIL",
                "• Tron / Bomb Tag: [W A S D] / Panah\n• Dancing Line: [Spasi]/[Klik] atau [A/D] untuk belok. Menabrak/jatuh hanya mengurangi skor!");
            BuildTutorialInfoBox(modal.transform, "CardModes", new Vector2(0f, 0f),
                "MODE PERMAINAN",
                "• TRON: Jebak lawan dengan Light Trail!\n• BOMB TAG: Lempar bom ke lawan!\n• DANCING LINE: Mode Solo (1P) atau 2P Split Screen mengikuti irama musik!");
            BuildTutorialInfoBox(modal.transform, "CardPowerUps", new Vector2(310f, 0f),
                "ITEM POWER-UP 3D",
                "• Shield : Pelindung anti-tabrakan\n• Speed Up : Akselerasi turbo\n• Length Up : Perpanjang trail (Tron)");

            GameObject okBtnObj = CreateActionPillButton(modal.transform, "TutorialOkButton", new Vector2(0f, 54f), new Vector2(260f, 58f), _iconPlaySprite, "SIAP BERMAIN", true);
            controller.tutorialOkButton = okBtnObj.GetComponent<Button>();

            backdrop.SetActive(false);
        }

        private static void BuildCopyrightWarningModal(Transform parent, LobbyUIController controller)
        {
            GameObject backdrop = CreateUIObject("CopyrightWarningBackdrop", parent);
            StretchFull(backdrop);
            backdrop.AddComponent<Image>().color = new Color(0.02f, 0.03f, 0.08f, 0.85f);
            controller.copyrightWarningBackdrop = backdrop;

            GameObject modal = CreateUIObject("CopyrightWarningModal", backdrop.transform);
            RectTransform mrt = modal.GetComponent<RectTransform>();
            mrt.anchorMin = new Vector2(0.5f, 0.5f);
            mrt.anchorMax = new Vector2(0.5f, 0.5f);
            mrt.sizeDelta = new Vector2(840f, 470f);
            ApplySlicedSprite(modal, _panelFrameSprite, new Color(1f, 0.78f, 0.36f, 1f), 4f);

            GameObject badge = CreateUIObject("WarningBadge", modal.transform);
            SetTopCenterRect(badge, new Vector2(0f, -44f), new Vector2(680f, 46f));
            CreateTMP(badge, "PERINGATAN COPYRIGHT AUDIO", 30f, TextAlignmentOptions.Center, new Color(1f, 0.76f, 0.25f), _displayFont);

            GameObject closeObj = CreateUIObject("CopyrightCloseButton", modal.transform);
            RectTransform clrt = closeObj.GetComponent<RectTransform>();
            clrt.anchorMin = new Vector2(1f, 1f);
            clrt.anchorMax = new Vector2(1f, 1f);
            clrt.anchoredPosition = new Vector2(-42f, -42f);
            clrt.sizeDelta = new Vector2(42f, 42f);
            Image clImg = closeObj.AddComponent<Image>();
            clImg.sprite = _iconExitSprite;
            clImg.preserveAspect = true;
            controller.copyrightCloseButton = closeObj.AddComponent<Button>();

            GameObject bodyBox = CreateUIObject("BodyContainer", modal.transform);
            RectTransform brt = bodyBox.GetComponent<RectTransform>();
            brt.anchorMin = Vector2.zero;
            brt.anchorMax = Vector2.one;
            brt.offsetMin = new Vector2(56f, 128f);
            brt.offsetMax = new Vector2(-56f, -96f);
            bodyBox.AddComponent<Image>().color = new Color(0.05f, 0.07f, 0.14f, 0.76f);

            GameObject bodyTxtObj = CreateUIObject("CopyrightBodyText", bodyBox.transform);
            RectTransform trt = bodyTxtObj.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(28f, 20f);
            trt.offsetMax = new Vector2(-28f, -20f);
            TMP_Text bodyTxt = CreateTMP(bodyTxtObj,
                "PERHATIAN COPYRIGHT!\n\nMode Dancing Line memutar musik berlisensi (copyright).\nHarap berhati-hati jika merekam atau melakukan streaming.",
                20f, TextAlignmentOptions.Center, new Color(0.95f, 0.97f, 1f), _bodyFont);
            bodyTxt.textWrappingMode = TextWrappingModes.Normal;
            controller.copyrightWarningBodyText = bodyTxt;

            GameObject cancelObj = CreateActionPillButton(modal.transform, "CopyrightCancelButton", new Vector2(-180f, 54f), new Vector2(250f, 56f), _iconExitSprite, "BATAL", false);
            controller.copyrightCancelButton = cancelObj.GetComponent<Button>();

            GameObject confirmObj = CreateActionPillButton(modal.transform, "CopyrightConfirmButton", new Vector2(180f, 54f), new Vector2(300f, 56f), _iconPlaySprite, "LANJUTKAN", true);
            controller.copyrightConfirmButton = confirmObj.GetComponent<Button>();

            backdrop.SetActive(false);
        }

        private static void BuildTutorialInfoBox(Transform parent, string name, Vector2 pos, string heading, string body)
        {
            GameObject box = CreateUIObject(name, parent);
            RectTransform rt = box.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(290f, 340f);
            ApplySlicedSprite(box, _boxFrameSprite, Color.white, 4f);

            GameObject hObj = CreateUIObject("Heading", box.transform);
            SetTopCenterRect(hObj, new Vector2(0f, -34f), new Vector2(246f, 34f));
            CreateTMP(hObj, heading, 20f, TextAlignmentOptions.Center, new Color(0.36f, 0.94f, 0.88f), _bodyFont);

            GameObject bObj = CreateUIObject("Body", box.transform);
            RectTransform brt = bObj.GetComponent<RectTransform>();
            brt.anchorMin = Vector2.zero;
            brt.anchorMax = Vector2.one;
            brt.offsetMin = new Vector2(22f, 24f);
            brt.offsetMax = new Vector2(-22f, -72f);
            TMP_Text bodyTxt = CreateTMP(bObj, body, 16f, TextAlignmentOptions.TopLeft, Color.white, _bodyFont);
            bodyTxt.textWrappingMode = TextWrappingModes.Normal;
        }

        private static void BuildSharedFooter(Transform parent, LobbyUIController controller, ManajerJaringan manajer)
        {
            GameObject footer = CreateUIObject("FooterBar", parent);
            RectTransform frt = footer.GetComponent<RectTransform>();
            frt.anchorMin = new Vector2(0f, 0f);
            frt.anchorMax = new Vector2(1f, 0f);
            frt.pivot = new Vector2(0.5f, 0f);
            frt.anchoredPosition = Vector2.zero;
            frt.sizeDelta = new Vector2(0f, 66f);
            footer.AddComponent<Image>().color = new Color(0.05f, 0.08f, 0.14f, 0.72f);

            // Left info badge (i) + hint text
            GameObject iBadge = CreateUIObject("InfoBadge", footer.transform);
            RectTransform irt = iBadge.GetComponent<RectTransform>();
            irt.anchorMin = new Vector2(0f, 0.5f);
            irt.anchorMax = new Vector2(0f, 0.5f);
            irt.anchoredPosition = new Vector2(54f, 0f);
            irt.sizeDelta = new Vector2(26f, 26f);
            Image iBg = iBadge.AddComponent<Image>();
            iBg.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            iBg.color = new Color(0.75f, 0.84f, 0.96f, 0.95f);

            GameObject iTxt = CreateUIObject("I", iBadge.transform);
            StretchFull(iTxt);
            CreateTMP(iTxt, "i", 16f, TextAlignmentOptions.Center, new Color(0.07f, 0.10f, 0.18f), _bodyFont);

            GameObject hintObj = CreateUIObject("FooterHintText", footer.transform);
            RectTransform hrt = hintObj.GetComponent<RectTransform>();
            hrt.anchorMin = new Vector2(0f, 0.5f);
            hrt.anchorMax = new Vector2(0f, 0.5f);
            hrt.anchoredPosition = new Vector2(490f, 0f);
            hrt.sizeDelta = new Vector2(820f, 34f);
            controller.footerHintText = CreateTMP(hintObj, "Join or create a multiplayer room.", 18f, TextAlignmentOptions.Left, new Color(0.84f, 0.90f, 0.98f), _bodyFont);

            // Right keyboard hint pills: [W] / [S] Select  |  [Enter] Confirm
            GameObject keyGroup = CreateUIObject("KeyboardHints", footer.transform);
            RectTransform krt = keyGroup.GetComponent<RectTransform>();
            krt.anchorMin = new Vector2(1f, 0.5f);
            krt.anchorMax = new Vector2(1f, 0.5f);
            krt.pivot = new Vector2(1f, 0.5f);
            krt.anchoredPosition = new Vector2(-46f, 0f);
            krt.sizeDelta = new Vector2(420f, 36f);

            CreateKeyCap(keyGroup.transform, "KeyW", new Vector2(-355f, 0f), new Vector2(30f, 26f), "W");
            CreateSmallLabel(keyGroup.transform, "Slash", new Vector2(-331f, 0f), "/");
            CreateKeyCap(keyGroup.transform, "KeyS", new Vector2(-307f, 0f), new Vector2(30f, 26f), "S");
            CreateSmallLabel(keyGroup.transform, "SelectLbl", new Vector2(-248f, 0f), "Select   |");
            CreateKeyCap(keyGroup.transform, "KeyEnter", new Vector2(-155f, 0f), new Vector2(64f, 26f), "Enter");
            CreateSmallLabel(keyGroup.transform, "ConfirmLbl", new Vector2(-78f, 0f), "Confirm");
        }

        // =========================================================================
        // PREFAB BUILDERS (DaftarRoomPrefab + DaftarPlayerPrefab)
        // =========================================================================

        private static void RebuildLobbyListPrefabs()
        {
            if (File.Exists(DaftarRoomPrefabPath))
            {
                GameObject roomRoot = PrefabUtility.LoadPrefabContents(DaftarRoomPrefabPath);
                if (roomRoot != null)
                {
                    ClearAllChildren(roomRoot.transform);
                    EnsureComponent<Button>(roomRoot);

                    RectTransform rrt = roomRoot.GetComponent<RectTransform>();
                    rrt.sizeDelta = new Vector2(1070f, 56f);

                    Image bg = EnsureComponent<Image>(roomRoot);
                    bg.sprite = _pillFrameSprite;
                    bg.type = Image.Type.Sliced;
                    bg.pixelsPerUnitMultiplier = 6.5f;
                    bg.color = Color.white;

                    AddPrefabCol(roomRoot.transform, "NamaRoomText", 0.02f, 0.37f, "Neon Room", TextAlignmentOptions.Left, Color.white);
                    AddPrefabCol(roomRoot.transform, "MaksPlayerText", 0.37f, 0.51f, "1 / 4", TextAlignmentOptions.Center, Color.white);
                    AddPrefabCol(roomRoot.transform, "MapText", 0.51f, 0.70f, "Grid Arena", TextAlignmentOptions.Center, new Color(0.78f, 0.86f, 0.98f));
                    AddPrefabCol(roomRoot.transform, "ModeText", 0.70f, 0.85f, "Tron", TextAlignmentOptions.Center, new Color(0.36f, 0.94f, 0.88f));

                    // Signal bars + Ping text
                    BuildSignalBarsIcon(roomRoot.transform);
                    AddPrefabCol(roomRoot.transform, "PingText", 0.90f, 0.98f, "32", TextAlignmentOptions.Left, Color.white);

                    PrefabUtility.SaveAsPrefabAsset(roomRoot, DaftarRoomPrefabPath);
                    PrefabUtility.UnloadPrefabContents(roomRoot);
                }
            }

            if (File.Exists(DaftarPlayerPrefabPath))
            {
                GameObject playerRoot = PrefabUtility.LoadPrefabContents(DaftarPlayerPrefabPath);
                if (playerRoot != null)
                {
                    ClearAllChildren(playerRoot.transform);

                    RectTransform prt = playerRoot.GetComponent<RectTransform>();
                    prt.sizeDelta = new Vector2(900f, 58f);

                    Image bg = EnsureComponent<Image>(playerRoot);
                    bg.sprite = _pillFrameSprite;
                    bg.type = Image.Type.Sliced;
                    bg.pixelsPerUnitMultiplier = 6.5f;
                    bg.color = Color.white;

                    GameObject nameObj = CreateUIObject("namaPlayerText", playerRoot.transform);
                    RectTransform nrt = nameObj.GetComponent<RectTransform>();
                    nrt.anchorMin = new Vector2(0.04f, 0f);
                    nrt.anchorMax = new Vector2(0.76f, 1f);
                    nrt.sizeDelta = Vector2.zero;
                    CreateTMP(nameObj, "Nama Player", 22f, TextAlignmentOptions.Left, Color.white, _bodyFont);

                    GameObject indObj = CreateUIObject("IndikatorPlayer", playerRoot.transform);
                    RectTransform irt = indObj.GetComponent<RectTransform>();
                    irt.anchorMin = new Vector2(1f, 0.5f);
                    irt.anchorMax = new Vector2(1f, 0.5f);
                    irt.pivot = new Vector2(1f, 0.5f);
                    irt.anchoredPosition = new Vector2(-28f, 0f);
                    irt.sizeDelta = new Vector2(96f, 34f);
                    ApplySlicedSprite(indObj, _pillFrameSprite, new Color(0.36f, 0.94f, 0.88f, 1f), 7f);

                    GameObject indTxt = CreateUIObject("YouText", indObj.transform);
                    StretchFull(indTxt);
                    CreateTMP(indTxt, "YOU", 16f, TextAlignmentOptions.Center, Color.white, _bodyFont);

                    PrefabUtility.SaveAsPrefabAsset(playerRoot, DaftarPlayerPrefabPath);
                    PrefabUtility.UnloadPrefabContents(playerRoot);
                }
            }
        }

        private static void EnsureUnpackedOptionsOverlayInLobbyHierarchy(Scene lobbyScene)
        {
            foreach (GameObject root in lobbyScene.GetRootGameObjects())
            {
                if (root.GetComponent<OptionsPanelUI>() != null || root.name == "OptionsOverlayCanvas")
                {
                    Object.DestroyImmediate(root);
                }
            }

            // Directly editable in Lobby Scene Hierarchy; place compact gear button clear of OnlineStatusPill
            GameObject optionsObj = DiepGameSetup.BuildOptionsOverlayCanvasObject(true);
            SceneManager.MoveGameObjectToScene(optionsObj, lobbyScene);

            Transform optBtnTr = optionsObj.transform.Find("LobbyOptionButton");
            if (optBtnTr != null)
            {
                RectTransform ort = optBtnTr.GetComponent<RectTransform>();
                if (ort != null)
                {
                    ort.anchoredPosition = new Vector2(-470f, -24f);
                    ort.sizeDelta = new Vector2(54f, 54f);
                }
                Image img = optBtnTr.GetComponent<Image>();
                if (img != null && _iconSettingSprite != null)
                {
                    img.sprite = _iconSettingSprite;
                    img.type = Image.Type.Simple;
                    img.preserveAspect = true;
                    img.color = Color.white;
                }
                TMP_Text lbl = optBtnTr.GetComponentInChildren<TMP_Text>(true);
                if (lbl != null) lbl.text = "";
            }
        }

        // =========================================================================
        // UI BUILDING HELPERS
        // =========================================================================

        private static GameObject BuildNeonRideLogo(Transform parent, string name, Vector2 anchoredTopLeftPos, Vector2 size)
        {
            GameObject root = CreateUIObject(name, parent);
            RectTransform rt = root.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = anchoredTopLeftPos;
            rt.sizeDelta = size;

            if (_logoSprite != null)
            {
                Image logoImg = root.AddComponent<Image>();
                logoImg.sprite = _logoSprite;
                logoImg.preserveAspect = true;
                logoImg.raycastTarget = false;
                logoImg.color = Color.white;
            }
            else
            {
                TMP_Text fallbackTxt = CreateTMP(root, "NEON RIDER", Mathf.Max(28f, size.y * 0.34f), TextAlignmentOptions.Left, Color.white, _displayFont);
                fallbackTxt.fontStyle = FontStyles.Bold | FontStyles.Italic;
            }

            return root;
        }

        private static LobbyUIController.MainMenuEntry CreateMockupMenuButton(
            Transform parent, string name, Vector2 pos, Vector2 size,
            Sprite iconSprite, string label, string hint, int slideIdx, bool startSelected,
            UnityEngine.Events.UnityAction action)
        {
            GameObject btnObj = CreateUIObject(name, parent);
            RectTransform brt = btnObj.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0f, 0.5f);
            brt.anchorMax = new Vector2(0f, 0.5f);
            brt.pivot = new Vector2(0f, 0.5f);
            brt.anchoredPosition = pos;
            brt.sizeDelta = size;

            // Left active selection accent bar
            GameObject activeBar = CreateUIObject("ActiveBar", btnObj.transform);
            RectTransform abrt = activeBar.GetComponent<RectTransform>();
            abrt.anchorMin = new Vector2(0f, 0f);
            abrt.anchorMax = new Vector2(0f, 1f);
            abrt.pivot = new Vector2(1f, 0.5f);
            abrt.anchoredPosition = new Vector2(-12f, 0f);
            abrt.sizeDelta = new Vector2(7f, -8f);
            activeBar.AddComponent<Image>().color = new Color(0.92f, 0.96f, 1f, 1f);
            activeBar.SetActive(startSelected);

            Image frameImg = ApplySlicedSprite(btnObj, _pillFrameSprite, Color.white, 5.2f);
            Button btn = btnObj.AddComponent<Button>();
            UnityEventTools.AddPersistentListener(btn.onClick, action);

            GameObject fillObj = CreateUIObject("InnerFill", btnObj.transform);
            RectTransform frt = fillObj.GetComponent<RectTransform>();
            frt.anchorMin = Vector2.zero;
            frt.anchorMax = Vector2.one;
            frt.offsetMin = new Vector2(11f, 8f);
            frt.offsetMax = new Vector2(-11f, -8f);
            Image fillImg = fillObj.AddComponent<Image>();
            fillImg.color = startSelected ? new Color(0.91f, 0.94f, 0.98f, 1f) : new Color(0.11f, 0.15f, 0.25f, 0.92f);

            GameObject iconObj = CreateUIObject("IconBadge", btnObj.transform);
            RectTransform irt = iconObj.GetComponent<RectTransform>();
            irt.anchorMin = new Vector2(0f, 0.5f);
            irt.anchorMax = new Vector2(0f, 0.5f);
            irt.anchoredPosition = new Vector2(56f, 0f);
            irt.sizeDelta = new Vector2(size.y * 0.62f, size.y * 0.62f);
            Image icImg = iconObj.AddComponent<Image>();
            icImg.sprite = iconSprite;
            icImg.preserveAspect = true;
            icImg.raycastTarget = false;

            GameObject lblObj = CreateUIObject("LabelText", btnObj.transform);
            RectTransform lrt = lblObj.GetComponent<RectTransform>();
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = new Vector2(108f, 0f);
            lrt.offsetMax = new Vector2(-24f, 0f);
            TMP_Text lblTxt = CreateTMP(
                lblObj, label, startSelected ? 28f : 26f, TextAlignmentOptions.Left,
                startSelected ? new Color(0.09f, 0.12f, 0.18f, 1f) : Color.white, _bodyFont
            );
            lblTxt.raycastTarget = false;

            return new LobbyUIController.MainMenuEntry
            {
                id = name,
                button = btn,
                innerFillImage = fillImg,
                frameImage = frameImg,
                activeIndicatorBar = activeBar,
                labelText = lblTxt,
                footerHint = hint,
                previewSlideIndex = slideIdx
            };
        }

        private static GameObject CreateRoomStepperRow(
            Transform parent, string name, float yOffset, string label, string initialValue,
            out Button prevBtn, out TMP_Text valueTMP, out Button nextBtn)
        {
            GameObject row = CreateUIObject(name, parent);
            SetTopLeftRect(row, new Vector2(40f, yOffset), new Vector2(530f, 48f));

            GameObject lblObj = CreateUIObject("Label", row.transform);
            RectTransform lrt = lblObj.GetComponent<RectTransform>();
            lrt.anchorMin = new Vector2(0f, 0.5f);
            lrt.anchorMax = new Vector2(0f, 0.5f);
            lrt.pivot = new Vector2(0f, 0.5f);
            lrt.anchoredPosition = Vector2.zero;
            lrt.sizeDelta = new Vector2(180f, 40f);
            CreateTMP(lblObj, label, 20f, TextAlignmentOptions.Left, Color.white, _bodyFont);

            GameObject ctrlBox = CreateUIObject("StepperBox", row.transform);
            RectTransform cbrt = ctrlBox.GetComponent<RectTransform>();
            cbrt.anchorMin = new Vector2(1f, 0.5f);
            cbrt.anchorMax = new Vector2(1f, 0.5f);
            cbrt.pivot = new Vector2(1f, 0.5f);
            cbrt.anchoredPosition = Vector2.zero;
            cbrt.sizeDelta = new Vector2(342f, 48f);
            ApplySlicedSprite(ctrlBox, _pillFrameSprite, Color.white, 6f);

            prevBtn = CreateArrowSquareButton(ctrlBox.transform, "PrevButton", new Vector2(-142f, 0f), new Vector2(44f, 40f), "<");

            GameObject valObj = CreateUIObject("ValueText", ctrlBox.transform);
            RectTransform vrt = valObj.GetComponent<RectTransform>();
            vrt.anchorMin = new Vector2(0.5f, 0.5f);
            vrt.anchorMax = new Vector2(0.5f, 0.5f);
            vrt.sizeDelta = new Vector2(220f, 38f);
            valueTMP = CreateTMP(valObj, initialValue, 20f, TextAlignmentOptions.Center, Color.white, _bodyFont);

            nextBtn = CreateArrowSquareButton(ctrlBox.transform, "NextButton", new Vector2(142f, 0f), new Vector2(44f, 40f), ">");
            return row;
        }

        private static GameObject CreateActionPillButton(Transform parent, string name, Vector2 bottomCenteredPos, Vector2 size, Sprite iconSprite, string label, bool highlighted)
        {
            GameObject obj = CreateUIObject(name, parent);
            RectTransform rt = obj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = bottomCenteredPos;
            rt.sizeDelta = size;
            ApplySlicedSprite(obj, _pillFrameSprite, Color.white, 5.5f);
            obj.AddComponent<Button>();

            if (highlighted)
            {
                GameObject fill = CreateUIObject("InnerHighlight", obj.transform);
                RectTransform frt = fill.GetComponent<RectTransform>();
                frt.anchorMin = Vector2.zero;
                frt.anchorMax = Vector2.one;
                frt.offsetMin = new Vector2(10f, 7f);
                frt.offsetMax = new Vector2(-10f, -7f);
                fill.AddComponent<Image>().color = new Color(0.90f, 0.94f, 0.98f, 1f);
            }

            if (iconSprite != null)
            {
                GameObject ic = CreateUIObject("Icon", obj.transform);
                RectTransform irt = ic.GetComponent<RectTransform>();
                irt.anchorMin = new Vector2(0f, 0.5f);
                irt.anchorMax = new Vector2(0f, 0.5f);
                irt.anchoredPosition = new Vector2(36f, 0f);
                irt.sizeDelta = new Vector2(size.y * 0.52f, size.y * 0.52f);
                Image iImg = ic.AddComponent<Image>();
                iImg.sprite = iconSprite;
                iImg.preserveAspect = true;
            }

            GameObject lblObj = CreateUIObject("Text (TMP)", obj.transform);
            StretchFull(lblObj);
            TMP_Text txt = CreateTMP(lblObj, label, 20f, TextAlignmentOptions.Center,
                highlighted ? new Color(0.09f, 0.12f, 0.18f, 1f) : Color.white, _bodyFont);
            txt.margin = new Vector4(iconSprite != null ? 22f : 0f, 0f, 0f, 0f);
            return obj;
        }

        private static TMP_InputField CreateStyledInputField(Transform parent, string name, Vector2 pos, Vector2 size, string placeholderStr)
        {
            GameObject inputObj = CreateUIObject(name, parent);
            RectTransform rt = inputObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            Image bgImg = inputObj.AddComponent<Image>();
            bgImg.color = new Color(0.07f, 0.10f, 0.18f, 0.85f);

            GameObject textArea = CreateUIObject("Text Area", inputObj.transform);
            RectTransform tart = textArea.GetComponent<RectTransform>();
            tart.anchorMin = Vector2.zero;
            tart.anchorMax = Vector2.one;
            tart.offsetMin = new Vector2(14f, 4f);
            tart.offsetMax = new Vector2(-14f, -4f);
            textArea.AddComponent<RectMask2D>();

            GameObject phObj = CreateUIObject("Placeholder", textArea.transform);
            StretchFull(phObj);
            TMP_Text phTxt = CreateTMP(phObj, placeholderStr, 18f, TextAlignmentOptions.Left, new Color(0.62f, 0.70f, 0.84f, 0.65f), _bodyFont);

            GameObject txtObj = CreateUIObject("Text", textArea.transform);
            StretchFull(txtObj);
            TMP_Text mainTxt = CreateTMP(txtObj, "", 19f, TextAlignmentOptions.Left, Color.white, _bodyFont);

            TMP_InputField field = inputObj.AddComponent<TMP_InputField>();
            field.textViewport = tart;
            field.textComponent = mainTxt;
            field.placeholder = phTxt;
            field.fontAsset = _bodyFont;
            field.targetGraphic = bgImg;
            return field;
        }

        private static TMP_Dropdown CreateUtilityDropdown(Transform parent, string name, List<string> options)
        {
            GameObject ddObj = CreateUIObject(name, parent);
            ddObj.AddComponent<Image>();
            GameObject capObj = CreateUIObject("Label", ddObj.transform);
            TMP_Text capTxt = capObj.AddComponent<TextMeshProUGUI>();
            TMP_Dropdown dd = ddObj.AddComponent<TMP_Dropdown>();
            dd.captionText = capTxt;
            dd.ClearOptions();
            dd.AddOptions(options);
            dd.value = 0;
            dd.RefreshShownValue();
            return dd;
        }

        private static Button CreateArrowSquareButton(Transform parent, string name, Vector2 pos, Vector2 size, string glyph)
        {
            GameObject btnObj = CreateUIObject(name, parent);
            RectTransform rt = btnObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            ApplySlicedSprite(btnObj, _boxFrameSprite, Color.white, 7f);
            Button btn = btnObj.AddComponent<Button>();

            GameObject lblObj = CreateUIObject("Text", btnObj.transform);
            StretchFull(lblObj);
            CreateTMP(lblObj, glyph, 22f, TextAlignmentOptions.Center, new Color(0.36f, 0.94f, 0.88f), _displayFont);
            return btn;
        }

        private static void CreateSquareHeaderIcon(Transform parent, Vector2 pos, Sprite boxSprite, string glyph)
        {
            GameObject iconObj = CreateUIObject("HeaderIcon_" + glyph, parent);
            RectTransform rt = iconObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(46f, 46f);
            ApplySlicedSprite(iconObj, boxSprite, new Color(0.92f, 0.96f, 1f, 1f), 7f);

            GameObject lbl = CreateUIObject("Glyph", iconObj.transform);
            StretchFull(lbl);
            CreateTMP(lbl, glyph, 24f, TextAlignmentOptions.Center, Color.white, _displayFont);
        }

        private static void BuildPeopleSilhouetteIcon(Transform parent, Vector2 anchoredLeftPos, Color? tintOverride = null)
        {
            Color col = tintOverride ?? Color.white;
            Sprite knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

            GameObject iconRoot = CreateUIObject("PeopleIcon", parent);
            RectTransform rt = iconRoot.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 0.5f);
            rt.anchorMax = new Vector2(0f, 0.5f);
            rt.anchoredPosition = anchoredLeftPos;
            rt.sizeDelta = new Vector2(28f, 24f);

            GameObject head = CreateUIObject("Head", iconRoot.transform);
            RectTransform hrt = head.GetComponent<RectTransform>();
            hrt.anchoredPosition = new Vector2(-3f, 5f);
            hrt.sizeDelta = new Vector2(9f, 9f);
            Image hImg = head.AddComponent<Image>();
            hImg.sprite = knob;
            hImg.color = col;

            GameObject body = CreateUIObject("Body", iconRoot.transform);
            RectTransform brt = body.GetComponent<RectTransform>();
            brt.anchoredPosition = new Vector2(-3f, -5f);
            brt.sizeDelta = new Vector2(15f, 8f);
            body.AddComponent<Image>().color = col;

            GameObject head2 = CreateUIObject("Head2", iconRoot.transform);
            RectTransform h2rt = head2.GetComponent<RectTransform>();
            h2rt.anchoredPosition = new Vector2(7f, 4f);
            h2rt.sizeDelta = new Vector2(7f, 7f);
            Image h2Img = head2.AddComponent<Image>();
            h2Img.sprite = knob;
            h2Img.color = new Color(col.r, col.g, col.b, col.a * 0.7f);
        }

        private static void BuildSignalBarsIcon(Transform parent)
        {
            GameObject group = CreateUIObject("SignalBars", parent);
            RectTransform grt = group.GetComponent<RectTransform>();
            grt.anchorMin = new Vector2(0.85f, 0.5f);
            grt.anchorMax = new Vector2(0.85f, 0.5f);
            grt.anchoredPosition = new Vector2(12f, 0f);
            grt.sizeDelta = new Vector2(24f, 20f);

            for (int i = 0; i < 4; i++)
            {
                GameObject bar = CreateUIObject("Bar_" + i, group.transform);
                RectTransform brt = bar.GetComponent<RectTransform>();
                brt.anchorMin = new Vector2(0f, 0f);
                brt.anchorMax = new Vector2(0f, 0f);
                brt.pivot = new Vector2(0.5f, 0f);
                brt.anchoredPosition = new Vector2(3f + i * 6f, 2f);
                brt.sizeDelta = new Vector2(4f, 5f + i * 4f);
                bar.AddComponent<Image>().color = new Color(0.36f, 0.94f, 0.88f, 0.95f);
            }
        }

        private static void AddTableColumnHeader(Transform parent, string name, float minX, float maxX, string title, TextAlignmentOptions align)
        {
            GameObject col = CreateUIObject(name, parent);
            RectTransform rt = col.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(minX, 0f);
            rt.anchorMax = new Vector2(maxX, 1f);
            rt.sizeDelta = Vector2.zero;
            CreateTMP(col, title, 16f, align, new Color(0.68f, 0.76f, 0.88f), _bodyFont);
        }

        private static void AddPrefabCol(Transform parent, string name, float minX, float maxX, string defaultText, TextAlignmentOptions align, Color color)
        {
            GameObject col = CreateUIObject(name, parent);
            RectTransform rt = col.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(minX, 0f);
            rt.anchorMax = new Vector2(maxX, 1f);
            rt.sizeDelta = Vector2.zero;
            CreateTMP(col, defaultText, 19f, align, color, _bodyFont);
        }

        private static void CreateKeyCap(Transform parent, string name, Vector2 pos, Vector2 size, string label)
        {
            GameObject cap = CreateUIObject(name, parent);
            RectTransform rt = cap.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 0.5f);
            rt.anchorMax = new Vector2(1f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            cap.AddComponent<Image>().color = new Color(0.86f, 0.90f, 0.96f, 1f);

            GameObject txt = CreateUIObject("Text", cap.transform);
            StretchFull(txt);
            CreateTMP(txt, label, 15f, TextAlignmentOptions.Center, new Color(0.08f, 0.12f, 0.18f), _bodyFont);
        }

        private static void CreateSmallLabel(Transform parent, string name, Vector2 pos, string text)
        {
            GameObject lbl = CreateUIObject(name, parent);
            RectTransform rt = lbl.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 0.5f);
            rt.anchorMax = new Vector2(1f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(96f, 28f);
            CreateTMP(lbl, text, 16f, TextAlignmentOptions.Center, new Color(0.82f, 0.88f, 0.96f), _bodyFont);
        }

        private static Image ApplySlicedSprite(GameObject obj, Sprite sprite, Color tint, float ppuMultiplier)
        {
            Image img = EnsureComponent<Image>(obj);
            img.sprite = sprite;
            img.type = (sprite != null && sprite.border != Vector4.zero) ? Image.Type.Sliced : Image.Type.Simple;
            img.pixelsPerUnitMultiplier = ppuMultiplier;
            img.color = tint;
            return img;
        }

        private static TMP_Text CreateTMP(GameObject obj, string text, float size, TextAlignmentOptions align, Color color, TMP_FontAsset font)
        {
            TextMeshProUGUI tmp = EnsureComponent<TextMeshProUGUI>(obj);
            tmp.text = text;
            tmp.fontSize = size;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = align;
            tmp.color = color;
            if (font != null) tmp.font = font;
            return tmp;
        }

        private static GameObject CreateUIObject(string name, Transform parent)
        {
            GameObject obj = new GameObject(name, typeof(RectTransform));
            obj.transform.SetParent(parent, false);
            return obj;
        }

        private static void StretchFull(GameObject obj)
        {
            RectTransform rt = obj.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static void SetTopLeftRect(GameObject obj, Vector2 anchoredPos, Vector2 size)
        {
            RectTransform rt = obj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
        }

        private static void SetTopCenterRect(GameObject obj, Vector2 anchoredPos, Vector2 size)
        {
            RectTransform rt = obj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
        }

        private static T EnsureComponent<T>(GameObject obj) where T : Component
        {
            T comp = obj.GetComponent<T>();
            if (comp == null) comp = obj.AddComponent<T>();
            return comp;
        }

        private static void ClearAllChildren(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Object.DestroyImmediate(parent.GetChild(i).gameObject);
            }
        }
    }

    [InitializeOnLoad]
    public static class LobbyUIAutoUpgrade
    {
        private const string DoneSessionKey = "TronLobbyUI_DancingLine_v4";
        private const string DonePrefKey = "TronLobbyUI_DancingLine_v4";

        static LobbyUIAutoUpgrade()
        {
            EditorApplication.delayCall += () =>
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isBatchMode)
                    return;

                if (SessionState.GetBool(DoneSessionKey, false) || EditorPrefs.GetBool(DonePrefKey, false))
                    return;

                string lobbyPath = "Assets/Scenes/Lobby Scene.unity";
                if (!File.Exists(lobbyPath))
                    return;

                string lobbyYaml = File.ReadAllText(lobbyPath);
                bool hasOldTabs = lobbyYaml.Contains("RoomTabsRow");
                bool hasOld2PLabel = lobbyYaml.Contains("LANJUTKAN (2P)");
                bool hasUpdatedDancingLine = lobbyYaml.Contains("CopyrightWarningBackdrop") && lobbyYaml.Contains("SongFilterRow") && !hasOldTabs && !hasOld2PLabel;

                if (!hasUpdatedDancingLine)
                {
                    SessionState.SetBool(DoneSessionKey, true);
                    Debug.Log("[Neon Ride UI] Memperbarui Lobby UI (Dancing Line Copyright Modal + Song Filter)...");
                    LobbyUISetup.BuildNeonRideLobbyUI(false);
                    EditorPrefs.SetBool(DonePrefKey, true);
                }
                else
                {
                    SessionState.SetBool(DoneSessionKey, true);
                    EditorPrefs.SetBool(DonePrefKey, true);
                }
            };
        }
    }
}
