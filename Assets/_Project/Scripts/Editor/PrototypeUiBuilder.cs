using System.IO;
using DominicanStreet.Combat;
using DominicanStreet.Core;
using DominicanStreet.Fighter;
using DominicanStreet.Input;
using DominicanStreet.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace DominicanStreet.EditorTools
{
    /// <summary>
    /// Configura los PNG de Assets/_Project/Art/UI/Sprites como Sprites y construye
    /// el Canvas oficial de la Tarea 7 (uGUI + TMP + InputSystemUIInputModule) en la escena actual.
    /// </summary>
    public static class PrototypeUiBuilder
    {
        private const string SpritesFolder = "Assets/_Project/Art/UI/Sprites";
        private const string CanvasName = "MatchHudCanvas";

        [MenuItem("DominicanStreet/Construir UI Tarea 7")]
        public static void BuildTask7Ui()
        {
            // 1. Asegurar TextMesh Pro Essentials si aun no existen
            if (!Directory.Exists("Assets/TextMesh Pro"))
            {
                TMPro.TMP_PackageResourceImporter.ImportResources(true, false, false);
            }

            // 2. Configurar todos los PNG como Sprite via TextureImporter
            ConfigureSpritesInFolder();

            Sprite healthFrame = LoadSprite("health_frame.png");
            Sprite healthFill = LoadSprite("health_fill.png");
            Sprite portraitP1 = LoadSprite("portrait_p1_barbu.png");
            Sprite portraitP2 = LoadSprite("portrait_p2_tiguere.png");
            Sprite chapitaSilver = LoadSprite("chapita_silver.png");
            Sprite chapitaGold = LoadSprite("chapita_gold.png");
            Sprite dominoClock = LoadSprite("domino_clock.png");
            TMPro.TMP_FontAsset customFont = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>("Assets/_Project/Art/UI/Fonts/FightFont SDF.asset");

            // 3. Buscar objetos clave en la escena
            SimulationClock clock = Object.FindFirstObjectByType<SimulationClock>();
            FighterMotor[] motors = Object.FindObjectsByType<FighterMotor>(FindObjectsSortMode.None);
            FighterCombat[] combats = Object.FindObjectsByType<FighterCombat>(FindObjectsSortMode.None);

            FighterMotor p1Motor = FindMotor(motors, "P1", "p1");
            FighterMotor p2Motor = FindMotor(motors, "P2", "p2");
            FighterCombat p1Combat = p1Motor != null ? p1Motor.GetComponent<FighterCombat>() : FindCombat(combats, "P1", "p1");
            FighterCombat p2Combat = p2Motor != null ? p2Motor.GetComponent<FighterCombat>() : FindCombat(combats, "P2", "p2");
            FighterHealth p1Health = p1Combat != null ? p1Combat.Health : null;
            FighterHealth p2Health = p2Combat != null ? p2Combat.Health : null;
            CameraSystem.FightingCameraController fightCam = Object.FindFirstObjectByType<CameraSystem.FightingCameraController>();

            // 4. Asegurar RoundManager en SimulationRoot
            GameObject simRoot = clock != null ? clock.gameObject : new GameObject("SimulationRoot");
            RoundManager roundManager = simRoot.GetComponent<RoundManager>();
            if (roundManager == null)
            {
                roundManager = simRoot.AddComponent<RoundManager>();
            }

            SerializedObject rmSo = new SerializedObject(roundManager);
            SetRef(rmSo, "simulationClock", clock);
            SetRef(rmSo, "player1Motor", p1Motor);
            SetRef(rmSo, "player2Motor", p2Motor);
            SetRef(rmSo, "player1Combat", p1Combat);
            SetRef(rmSo, "player2Combat", p2Combat);
            SetRef(rmSo, "fightingCamera", fightCam);
            rmSo.ApplyModifiedPropertiesWithoutUndo();

            // Enlazar RoundManager en MatchModeSelector si existe
            MatchModeSelector modeSelector = Object.FindFirstObjectByType<MatchModeSelector>();
            if (modeSelector != null)
            {
                SerializedObject msSo = new SerializedObject(modeSelector);
                SetRef(msSo, "roundManager", roundManager);
                msSo.ApplyModifiedPropertiesWithoutUndo();
            }

            // 5. Asegurar exactamente un EventSystem con InputSystemUIInputModule
            EnsureEventSystem();

            // 6. Reemplazar Canvas previo si ya se habia construido con este menu
            GameObject oldCanvas = GameObject.Find(CanvasName);
            if (oldCanvas != null)
            {
                Object.DestroyImmediate(oldCanvas);
            }

            // 7. Crear Canvas principal (1920x1080, Scale With Screen Size, Match 0.5)
            GameObject canvasGo = new GameObject(CanvasName, typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
            Canvas canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;

            UnityEngine.UI.CanvasScaler scaler = canvasGo.GetComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            // Contenedor principal del HUD de combate
            GameObject hudRoot = CreateRect("HudRoot", canvasGo.transform);
            StretchFull(hudRoot.GetComponent<RectTransform>());

            // --- TOP BAR (Barras delgadas + Retratos en bordes + Reloj Domino + Chapitas flanqueando el reloj) ---
            GameObject topBar = CreateRect("TopBar", hudRoot.transform);
            RectTransform topRt = topBar.GetComponent<RectTransform>();
            topRt.anchorMin = new Vector2(0f, 1f);
            topRt.anchorMax = new Vector2(1f, 1f);
            topRt.pivot = new Vector2(0.5f, 1f);
            topRt.anchoredPosition = Vector2.zero;
            topRt.sizeDelta = new Vector2(0f, 190f);

            // P1 (izquierda)
            BuildPlayerTopGroup(topBar.transform, false, "EL BARBÚ", healthFrame, healthFill, portraitP1, chapitaSilver, customFont,
                out UnityEngine.UI.Image p1Fill, out TMPro.TMP_Text p1Name, out UnityEngine.UI.Image[] p1Rounds);

            // P2 (derecha — marco y relleno espejados, retrato y texto SIN espejar)
            BuildPlayerTopGroup(topBar.transform, true, "EL TÍGUERE", healthFrame, healthFill, portraitP2, chapitaSilver, customFont,
                out UnityEngine.UI.Image p2Fill, out TMPro.TMP_Text p2Name, out UnityEngine.UI.Image[] p2Rounds);

            // Reloj central con domino.jpg (1 digito por mitad, centrado entre los dragones)
            GameObject clockGo = CreateImage("DominoClock", topBar.transform, dominoClock, false);
            RectTransform clockRt = clockGo.GetComponent<RectTransform>();
            clockRt.anchorMin = new Vector2(0.5f, 1f);
            clockRt.anchorMax = new Vector2(0.5f, 1f);
            clockRt.pivot = new Vector2(0.5f, 1f);
            clockRt.anchoredPosition = new Vector2(0f, -34f);
            clockRt.sizeDelta = new Vector2(174f, 92f);
            clockGo.GetComponent<UnityEngine.UI.Image>().preserveAspect = true;

            TMPro.TMP_Text digitLeft = CreateTmpText("ClockDigitLeft", clockGo.transform, "9", 56f, new Color(0.10f, 0.07f, 0.05f, 1f), TMPro.TextAlignmentOptions.Center);
            RectTransform dlRt = digitLeft.rectTransform;
            dlRt.anchorMin = new Vector2(0.03f, 0.05f);
            dlRt.anchorMax = new Vector2(0.47f, 0.95f);
            dlRt.offsetMin = Vector2.zero;
            dlRt.offsetMax = Vector2.zero;
            digitLeft.fontStyle = TMPro.FontStyles.Bold;
            if (customFont != null) digitLeft.font = customFont;

            TMPro.TMP_Text digitRight = CreateTmpText("ClockDigitRight", clockGo.transform, "9", 56f, new Color(0.10f, 0.07f, 0.05f, 1f), TMPro.TextAlignmentOptions.Center);
            RectTransform drRt = digitRight.rectTransform;
            drRt.anchorMin = new Vector2(0.53f, 0.05f);
            drRt.anchorMax = new Vector2(0.97f, 0.95f);
            drRt.offsetMin = Vector2.zero;
            drRt.offsetMax = Vector2.zero;
            digitRight.fontStyle = TMPro.FontStyles.Bold;
            if (customFont != null) digitRight.font = customFont;

            // --- BANNER CENTRAL ("¡Dale!" / "¡Se acabó!") ---
            GameObject bannerRoot = CreateRect("BannerRoot", hudRoot.transform);
            RectTransform brRt = bannerRoot.GetComponent<RectTransform>();
            brRt.anchorMin = new Vector2(0.5f, 0.5f);
            brRt.anchorMax = new Vector2(0.5f, 0.5f);
            brRt.pivot = new Vector2(0.5f, 0.5f);
            brRt.anchoredPosition = new Vector2(0f, 70f);
            brRt.sizeDelta = new Vector2(900f, 200f);

            TMPro.TMP_Text bannerText = CreateTmpText("BannerText", bannerRoot.transform, "¡Dale!", 104f, new Color(1f, 0.88f, 0.22f, 1f), TMPro.TextAlignmentOptions.Center);
            StretchFull(bannerText.rectTransform);
            bannerText.fontStyle = TMPro.FontStyles.Bold;
            bannerText.outlineWidth = 0.28f;
            bannerText.outlineColor = new Color(0.12f, 0.05f, 0.02f, 1f);
            if (customFont != null) bannerText.font = customFont;

            TMPro.TMP_Text subBannerText = CreateTmpText("SubBannerText", bannerRoot.transform, "RONDA 1", 36f, Color.white, TMPro.TextAlignmentOptions.Center);
            RectTransform sbRt = subBannerText.rectTransform;
            sbRt.anchorMin = new Vector2(0f, 0f);
            sbRt.anchorMax = new Vector2(1f, 0f);
            sbRt.pivot = new Vector2(0.5f, 1f);
            sbRt.anchoredPosition = new Vector2(0f, 10f);
            sbRt.sizeDelta = new Vector2(0f, 54f);
            subBannerText.fontStyle = TMPro.FontStyles.Bold;
            subBannerText.outlineWidth = 0.2f;
            subBannerText.outlineColor = Color.black;

            // --- PANEL DE PAUSA (Esc) ---
            GameObject pausePanel = CreateOverlayPanel("PausePanel", canvasGo.transform, "PAUSA", out _);
            UnityEngine.UI.Button pauseResume = CreateMenuButton("ResumeButton", pausePanel.transform, "Continuar", new Vector2(0f, 25f));
            UnityEngine.UI.Button pauseRestart = CreateMenuButton("RestartButton", pausePanel.transform, "Reiniciar", new Vector2(0f, -45f));
            UnityEngine.UI.Button pauseMenu = CreateMenuButton("PauseMenuButton", pausePanel.transform, "Volver al menú", new Vector2(0f, -115f));
            pausePanel.SetActive(false);

            // --- PANEL DE FIN DE COMBATE ---
            GameObject matchOverPanel = CreateOverlayPanel("MatchOverPanel", canvasGo.transform, "¡Se acabó!", out TMPro.TMP_Text winnerText);
            winnerText.fontSize = 34f;
            UnityEngine.UI.Button rematchBtn = CreateMenuButton("RematchButton", matchOverPanel.transform, "Revancha", new Vector2(0f, -10f));
            UnityEngine.UI.Button moMenuBtn = CreateMenuButton("MatchOverMenuButton", matchOverPanel.transform, "Volver al menú", new Vector2(0f, -80f));
            matchOverPanel.SetActive(false);

            // 8. Añadir y cablear MatchHudController
            MatchHudController hudController = canvasGo.AddComponent<MatchHudController>();
            SerializedObject hcSo = new SerializedObject(hudController);
            SetRef(hcSo, "roundManager", roundManager);
            SetRef(hcSo, "player1Health", p1Health);
            SetRef(hcSo, "player2Health", p2Health);
            SetRef(hcSo, "healthFillP1", p1Fill);
            SetRef(hcSo, "healthFillP2", p2Fill);
            SetRef(hcSo, "nameTextP1", p1Name);
            SetRef(hcSo, "nameTextP2", p2Name);
            SetRef(hcSo, "clockDigitLeft", digitLeft);
            SetRef(hcSo, "clockDigitRight", digitRight);
            SetSpriteArray(hcSo, "roundIconsP1", p1Rounds);
            SetSpriteArray(hcSo, "roundIconsP2", p2Rounds);
            SetRef(hcSo, "chapitaPendingSprite", chapitaSilver);
            SetRef(hcSo, "chapitaWonSprite", chapitaGold);
            SetRef(hcSo, "bannerRoot", bannerRoot);
            SetRef(hcSo, "bannerText", bannerText);
            SetRef(hcSo, "subBannerText", subBannerText);
            SetRef(hcSo, "hudRoot", hudRoot);
            SetRef(hcSo, "pausePanel", pausePanel);
            SetRef(hcSo, "pauseResumeButton", pauseResume);
            SetRef(hcSo, "pauseRestartButton", pauseRestart);
            SetRef(hcSo, "pauseMenuButton", pauseMenu);
            SetRef(hcSo, "matchOverPanel", matchOverPanel);
            SetRef(hcSo, "matchOverWinnerText", winnerText);
            SetRef(hcSo, "matchOverRematchButton", rematchBtn);
            SetRef(hcSo, "matchOverMenuButton", moMenuBtn);
            hcSo.ApplyModifiedPropertiesWithoutUndo();

            EditorSceneManager.MarkSceneDirty(canvasGo.scene);
            Selection.activeGameObject = canvasGo;
            Debug.Log("[DominicanStreet] UI oficial de la Tarea 7 construida. Guarda la escena con Ctrl+S.");
        }

        private static void BuildPlayerTopGroup(
            Transform parent,
            bool isP2,
            string displayName,
            Sprite frameSprite,
            Sprite fillSprite,
            Sprite portraitSprite,
            Sprite chapitaSilver,
            TMPro.TMP_FontAsset customFont,
            out UnityEngine.UI.Image fillImg,
            out TMPro.TMP_Text nameTxt,
            out UnityEngine.UI.Image[] roundIcons)
        {
            string tag = isP2 ? "P2" : "P1";
            const float groupWidth = 860f;
            GameObject group = CreateRect($"{tag}_HealthGroup", parent);
            RectTransform grt = group.GetComponent<RectTransform>();
            grt.anchorMin = isP2 ? new Vector2(1f, 1f) : new Vector2(0f, 1f);
            grt.anchorMax = grt.anchorMin;
            grt.pivot = grt.anchorMin;
            grt.anchoredPosition = isP2 ? new Vector2(-30f, -8f) : new Vector2(30f, -8f);
            grt.sizeDelta = new Vector2(groupWidth, 175f);

            // Marco de barra delgado (espejado para P2) — SE CREA PRIMERO para quedar DETRAS del relleno de vida
            // (el interior de health_frame.png es marron oscuro opaco, no transparente).
            GameObject frameGo = CreateImage($"{tag}_HealthFrame", group.transform, frameSprite, false);
            RectTransform frameRt = frameGo.GetComponent<RectTransform>();
            frameRt.anchorMin = new Vector2(0f, 1f);
            frameRt.anchorMax = new Vector2(0f, 1f);
            frameRt.pivot = new Vector2(0.5f, 0.5f);
            frameRt.anchoredPosition = isP2 ? new Vector2(groupWidth - 432f, -72f) : new Vector2(432f, -72f);
            frameRt.sizeDelta = new Vector2(780f, 108f);
            frameRt.localScale = isP2 ? new Vector3(-1f, 1f, 1f) : Vector3.one;
            frameGo.GetComponent<UnityEngine.UI.Image>().preserveAspect = false;

            // Relleno de vida delgado (Image.Type.Filled, espejado para P2 sin aplastar)
            // ENCIMA del marco para que sea visible dentro del canal interior.
            GameObject fillGo = CreateImage($"{tag}_HealthFill", group.transform, fillSprite, false);
            RectTransform fillRt = fillGo.GetComponent<RectTransform>();
            fillRt.anchorMin = new Vector2(0f, 1f);
            fillRt.anchorMax = new Vector2(0f, 1f);
            fillRt.pivot = new Vector2(0.5f, 0.5f);
            fillRt.anchoredPosition = isP2 ? new Vector2(groupWidth - 455f, -72f) : new Vector2(455f, -72f);
            fillRt.sizeDelta = new Vector2(598f, 32f);
            fillRt.localScale = isP2 ? new Vector3(-1f, 1f, 1f) : Vector3.one;

            fillImg = fillGo.GetComponent<UnityEngine.UI.Image>();
            fillImg.type = UnityEngine.UI.Image.Type.Filled;
            fillImg.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            fillImg.fillOrigin = (int)UnityEngine.UI.Image.OriginHorizontal.Left; // drena desde el centro hacia el retrato/borde exterior
            fillImg.fillAmount = 1f;

            // Retrato sobre el circulo del marco (SIN espejar)
            GameObject portraitGo = CreateImage($"{tag}_Portrait", group.transform, portraitSprite, false);
            RectTransform prt = portraitGo.GetComponent<RectTransform>();
            prt.anchorMin = new Vector2(0f, 1f);
            prt.anchorMax = new Vector2(0f, 1f);
            prt.pivot = new Vector2(0.5f, 0.5f);
            prt.anchoredPosition = isP2 ? new Vector2(groupWidth - 78f, -72f) : new Vector2(78f, -72f);
            prt.sizeDelta = new Vector2(124f, 124f);
            prt.localScale = Vector3.one;
            portraitGo.GetComponent<UnityEngine.UI.Image>().preserveAspect = true;

            // Nombre debajo de la barra, junto al retrato (como en referencia_ui.jpg, SIN espejar)
            nameTxt = CreateTmpText($"{tag}_Name", group.transform, displayName, 32f, new Color(1f, 0.96f, 0.88f, 1f),
                isP2 ? TMPro.TextAlignmentOptions.Right : TMPro.TextAlignmentOptions.Left);
            RectTransform nrt = nameTxt.rectTransform;
            nrt.anchorMin = new Vector2(0f, 1f);
            nrt.anchorMax = new Vector2(0f, 1f);
            nrt.pivot = isP2 ? new Vector2(1f, 1f) : new Vector2(0f, 1f);
            nrt.anchoredPosition = isP2 ? new Vector2(groupWidth - 165f, -104f) : new Vector2(165f, -104f);
            nrt.sizeDelta = new Vector2(360f, 40f);
            nameTxt.fontStyle = TMPro.FontStyles.Bold | TMPro.FontStyles.UpperCase;
            nameTxt.characterSpacing = 3.5f;
            nameTxt.outlineWidth = 0.28f;
            nameTxt.outlineColor = new Color(0.08f, 0.04f, 0.02f, 1f);
            if (customFont != null) nameTxt.font = customFont;

            // 2 Chapitas de ronda debajo de la barra, flanqueando el reloj domino (como en referencia_ui.jpg)
            roundIcons = new UnityEngine.UI.Image[2];
            for (int i = 0; i < 2; i++)
            {
                GameObject chapGo = CreateImage($"{tag}_RoundChapita_{i + 1}", group.transform, chapitaSilver, false);
                RectTransform crt = chapGo.GetComponent<RectTransform>();
                crt.anchorMin = new Vector2(0f, 1f);
                crt.anchorMax = new Vector2(0f, 1f);
                crt.pivot = new Vector2(0.5f, 0.5f);
                float x = isP2 ? (groupWidth - 760f + i * 56f) : (760f - i * 56f);
                crt.anchoredPosition = new Vector2(x, -132f);
                crt.sizeDelta = new Vector2(48f, 48f);
                UnityEngine.UI.Image ci = chapGo.GetComponent<UnityEngine.UI.Image>();
                ci.preserveAspect = true;
                roundIcons[i] = ci;
            }
        }

        private static void BuildBullaBar(Transform parent, bool isP2, Sprite frameSprite, Sprite segmentSprite, Sprite speakerSprite)
        {
            string tag = isP2 ? "P2" : "P1";
            const float rootWidth = 460f;
            GameObject root = CreateRect($"{tag}_BullaMeter", parent);
            RectTransform rt = root.GetComponent<RectTransform>();
            rt.anchorMin = isP2 ? new Vector2(1f, 0f) : new Vector2(0f, 0f);
            rt.anchorMax = rt.anchorMin;
            rt.pivot = rt.anchorMin;
            rt.anchoredPosition = isP2 ? new Vector2(-36f, 16f) : new Vector2(36f, 16f);
            rt.sizeDelta = new Vector2(rootWidth, 108f);

            // Bocina decorativa en la esquina exterior (como en referencia_ui.jpg)
            GameObject spkGo = CreateImage($"{tag}_BullaSpeaker", root.transform, speakerSprite, false);
            RectTransform srt = spkGo.GetComponent<RectTransform>();
            srt.anchorMin = new Vector2(0f, 0f);
            srt.anchorMax = new Vector2(0f, 0f);
            srt.pivot = new Vector2(0.5f, 0f);
            srt.anchoredPosition = isP2 ? new Vector2(rootWidth - 44f, 0f) : new Vector2(44f, 0f);
            srt.sizeDelta = new Vector2(88f, 104f);
            srt.localScale = isP2 ? new Vector3(-1f, 1f, 1f) : Vector3.one;
            spkGo.GetComponent<UnityEngine.UI.Image>().preserveAspect = true;

            // Contenedor centrado del marco y sus 3 segmentos (evita que el espejo con pivot (1,0) saque la barra de pantalla)
            const float barW = 340f;
            const float barH = 38f;
            GameObject barContainer = CreateRect($"{tag}_BullaBarContainer", root.transform);
            RectTransform bct = barContainer.GetComponent<RectTransform>();
            bct.anchorMin = new Vector2(0f, 0f);
            bct.anchorMax = new Vector2(0f, 0f);
            bct.pivot = new Vector2(0.5f, 0.5f);
            bct.anchoredPosition = isP2 ? new Vector2(rootWidth - (94f + barW * 0.5f), 25f) : new Vector2(94f + barW * 0.5f, 25f);
            bct.sizeDelta = new Vector2(barW, barH);
            bct.localScale = isP2 ? new Vector3(-1f, 1f, 1f) : Vector3.one;

            // Marco de madera (3 segmentos)
            GameObject frameGo = CreateImage($"{tag}_BullaFrame", barContainer.transform, frameSprite, false);
            StretchFull(frameGo.GetComponent<RectTransform>());
            frameGo.GetComponent<UnityEngine.UI.Image>().preserveAspect = false;

            // 1 solo tramo naranja por segmento usando coordenadas normalizadas (encajado dentro de cada hueco)
            float[] segMinX = { 0.055f, 0.355f, 0.655f };
            float[] segMaxX = { 0.335f, 0.635f, 0.915f };
            for (int i = 0; i < 3; i++)
            {
                GameObject segGo = CreateImage($"{tag}_BullaSeg_{i + 1}", barContainer.transform, segmentSprite, false);
                RectTransform segRt = segGo.GetComponent<RectTransform>();
                segRt.anchorMin = new Vector2(segMinX[i], 0.21f);
                segRt.anchorMax = new Vector2(segMaxX[i], 0.79f);
                segRt.offsetMin = Vector2.zero;
                segRt.offsetMax = Vector2.zero;
                UnityEngine.UI.Image segImg = segGo.GetComponent<UnityEngine.UI.Image>();
                segImg.preserveAspect = false;
                segImg.color = new Color(1f, 1f, 1f, 0.92f);
            }

            // Etiqueta "¡BULLA!" justo encima del inicio de la barra (SIN espejar)
            TMPro.TMP_Text label = CreateTmpText($"{tag}_BullaLabel", root.transform, "¡BULLA!", 24f, new Color(1f, 0.96f, 0.88f, 1f),
                isP2 ? TMPro.TextAlignmentOptions.Right : TMPro.TextAlignmentOptions.Left);
            RectTransform lrt = label.rectTransform;
            lrt.anchorMin = new Vector2(0f, 0f);
            lrt.anchorMax = new Vector2(0f, 0f);
            lrt.pivot = isP2 ? new Vector2(1f, 0f) : new Vector2(0f, 0f);
            lrt.anchoredPosition = isP2 ? new Vector2(rootWidth - 102f, 48f) : new Vector2(102f, 48f);
            lrt.sizeDelta = new Vector2(180f, 30f);
            label.fontStyle = TMPro.FontStyles.Bold;
            label.outlineWidth = 0.22f;
            label.outlineColor = Color.black;
        }

        private static GameObject CreateOverlayPanel(string name, Transform parent, string title, out TMPro.TMP_Text subtitleText)
        {
            GameObject overlay = CreateRect(name, parent);
            StretchFull(overlay.GetComponent<RectTransform>());
            UnityEngine.UI.Image bg = overlay.AddComponent<UnityEngine.UI.Image>();
            bg.color = new Color(0.05f, 0.04f, 0.04f, 0.72f);

            TMPro.TMP_Text titleTxt = CreateTmpText("Title", overlay.transform, title, 56f, new Color(1f, 0.88f, 0.25f, 1f), TMPro.TextAlignmentOptions.Center);
            RectTransform trt = titleTxt.rectTransform;
            trt.anchorMin = new Vector2(0.5f, 0.5f);
            trt.anchorMax = new Vector2(0.5f, 0.5f);
            trt.pivot = new Vector2(0.5f, 0.5f);
            trt.anchoredPosition = new Vector2(0f, 140f);
            trt.sizeDelta = new Vector2(600f, 80f);
            titleTxt.fontStyle = TMPro.FontStyles.Bold;

            subtitleText = CreateTmpText("Subtitle", overlay.transform, string.Empty, 28f, Color.white, TMPro.TextAlignmentOptions.Center);
            RectTransform srt = subtitleText.rectTransform;
            srt.anchorMin = new Vector2(0.5f, 0.5f);
            srt.anchorMax = new Vector2(0.5f, 0.5f);
            srt.pivot = new Vector2(0.5f, 0.5f);
            srt.anchoredPosition = new Vector2(0f, 80f);
            srt.sizeDelta = new Vector2(600f, 48f);

            return overlay;
        }

        private static UnityEngine.UI.Button CreateMenuButton(string name, Transform parent, string label, Vector2 anchoredPos)
        {
            GameObject btnGo = CreateRect(name, parent);
            RectTransform rt = btnGo.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = new Vector2(300f, 54f);

            UnityEngine.UI.Image img = btnGo.AddComponent<UnityEngine.UI.Image>();
            img.color = new Color(0.18f, 0.14f, 0.10f, 0.95f);

            UnityEngine.UI.Button btn = btnGo.AddComponent<UnityEngine.UI.Button>();
            UnityEngine.UI.ColorBlock cb = btn.colors;
            cb.highlightedColor = new Color(0.32f, 0.24f, 0.14f, 1f);
            cb.pressedColor = new Color(0.55f, 0.35f, 0.12f, 1f);
            btn.colors = cb;

            TMPro.TMP_Text txt = CreateTmpText("Label", btnGo.transform, label, 26f, new Color(1f, 0.96f, 0.86f, 1f), TMPro.TextAlignmentOptions.Center);
            StretchFull(txt.rectTransform);
            txt.fontStyle = TMPro.FontStyles.Bold;

            return btn;
        }

        private static void ConfigureSpritesInFolder()
        {
            if (!Directory.Exists(SpritesFolder))
            {
                Debug.LogWarning($"[DominicanStreet] No existe la carpeta {SpritesFolder}");
                return;
            }

            string[] pngs = Directory.GetFiles(SpritesFolder, "*.png");
            for (int i = 0; i < pngs.Length; i++)
            {
                string assetPath = pngs[i].Replace('\\', '/');
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
                TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (importer == null) continue;

                bool changed = false;
                if (importer.textureType != TextureImporterType.Sprite)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    changed = true;
                }
                if (importer.spriteImportMode != SpriteImportMode.Single)
                {
                    importer.spriteImportMode = SpriteImportMode.Single;
                    changed = true;
                }
                if (!importer.alphaIsTransparency)
                {
                    importer.alphaIsTransparency = true;
                    changed = true;
                }
                if (importer.mipmapEnabled)
                {
                    importer.mipmapEnabled = false;
                    changed = true;
                }
                if (changed)
                {
                    importer.SaveAndReimport();
                }
            }
        }

        private static Sprite LoadSprite(string fileName)
        {
            return AssetDatabase.LoadAssetAtPath<Sprite>($"{SpritesFolder}/{fileName}");
        }

        private static void EnsureEventSystem()
        {
            EventSystem existing = Object.FindFirstObjectByType<EventSystem>();
            if (existing == null)
            {
                GameObject esGo = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                return;
            }

            if (existing.GetComponent<InputSystemUIInputModule>() == null)
            {
                StandaloneInputModule legacy = existing.GetComponent<StandaloneInputModule>();
                if (legacy != null) Object.DestroyImmediate(legacy);
                existing.gameObject.AddComponent<InputSystemUIInputModule>();
            }
        }

        private static GameObject CreateRect(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static GameObject CreateImage(string name, Transform parent, Sprite sprite, bool raycastTarget)
        {
            GameObject go = CreateRect(name, parent);
            UnityEngine.UI.Image img = go.AddComponent<UnityEngine.UI.Image>();
            img.sprite = sprite;
            img.raycastTarget = raycastTarget;
            return go;
        }

        private static TMPro.TMP_Text CreateTmpText(string name, Transform parent, string text, float fontSize, Color color, TMPro.TextAlignmentOptions align)
        {
            GameObject go = CreateRect(name, parent);
            TMPro.TextMeshProUGUI tmp = go.AddComponent<TMPro.TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static FighterMotor FindMotor(FighterMotor[] motors, string a, string b)
        {
            for (int i = 0; i < motors.Length; i++)
            {
                if (motors[i].name == a || motors[i].name == b) return motors[i];
            }
            return null;
        }

        private static FighterCombat FindCombat(FighterCombat[] combats, string a, string b)
        {
            for (int i = 0; i < combats.Length; i++)
            {
                if (combats[i].name == a || combats[i].name == b) return combats[i];
            }
            return null;
        }

        private static void SetRef(SerializedObject so, string propName, Object value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null) prop.objectReferenceValue = value;
        }

        private static void SetSpriteArray(SerializedObject so, string propName, UnityEngine.UI.Image[] items)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop == null) return;
            prop.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
            }
        }
    }
}
