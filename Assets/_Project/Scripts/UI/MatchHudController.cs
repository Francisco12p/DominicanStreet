using DominicanStreet.Combat;
using DominicanStreet.Core;
using UnityEngine;

namespace DominicanStreet.UI
{
    /// <summary>
    /// Controlador uGUI para el HUD oficial de dominicanstreet:
    /// - Barras de vida con Image.Type.Filled (sin aplastar).
    /// - Retratos y nombres sin espejar; marco y relleno de P2 espejados en X.
    /// - Reloj de domino con un digito en cada mitad (99 a 0).
    /// - Chapitas de ronda gris (pendiente) y dorada (ganada).
    /// - Textos "¡Dale!" y "¡Se acabó!".
    /// - Paneles de Pausa (Esc) y Fin de combate (Revancha / Menú).
    /// </summary>
    public class MatchHudController : MonoBehaviour
    {
        [Header("Referencias de juego")]
        [SerializeField] private RoundManager roundManager;
        [SerializeField] private FighterHealth player1Health;
        [SerializeField] private FighterHealth player2Health;

        [Header("Barras de vida (Image Filled)")]
        [SerializeField] private UnityEngine.UI.Image healthFillP1;
        [SerializeField] private UnityEngine.UI.Image healthFillP2;

        [Header("Nombres")]
        [SerializeField] private TMPro.TMP_Text nameTextP1;
        [SerializeField] private TMPro.TMP_Text nameTextP2;

        [Header("Reloj domino (1 digito por mitad)")]
        [SerializeField] private TMPro.TMP_Text clockDigitLeft;
        [SerializeField] private TMPro.TMP_Text clockDigitRight;

        [Header("Chapitas de rondas")]
        [SerializeField] private UnityEngine.UI.Image[] roundIconsP1;
        [SerializeField] private UnityEngine.UI.Image[] roundIconsP2;
        [SerializeField] private Sprite chapitaPendingSprite;
        [SerializeField] private Sprite chapitaWonSprite;

        [Header("Anuncios centrales")]
        [SerializeField] private GameObject bannerRoot;
        [SerializeField] private TMPro.TMP_Text bannerText;
        [SerializeField] private TMPro.TMP_Text subBannerText;

        [Header("Raiz del HUD")]
        [SerializeField] private GameObject hudRoot;

        [Header("Panel de Pausa (Esc)")]
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private UnityEngine.UI.Button pauseResumeButton;
        [SerializeField] private UnityEngine.UI.Button pauseRestartButton;
        [SerializeField] private UnityEngine.UI.Button pauseMenuButton;

        [Header("Panel de Fin de combate")]
        [SerializeField] private GameObject matchOverPanel;
        [SerializeField] private TMPro.TMP_Text matchOverWinnerText;
        [SerializeField] private UnityEngine.UI.Button matchOverRematchButton;
        [SerializeField] private UnityEngine.UI.Button matchOverMenuButton;

        private void Awake()
        {
            if (pauseResumeButton != null)
                pauseResumeButton.onClick.AddListener(OnResumeClicked);
            if (pauseRestartButton != null)
                pauseRestartButton.onClick.AddListener(OnRestartClicked);
            if (pauseMenuButton != null)
                pauseMenuButton.onClick.AddListener(OnMenuClicked);

            if (matchOverRematchButton != null)
                matchOverRematchButton.onClick.AddListener(OnRematchClicked);
            if (matchOverMenuButton != null)
                matchOverMenuButton.onClick.AddListener(OnMenuClicked);
        }

        private void OnEnable()
        {
            if (roundManager != null)
            {
                roundManager.OnStateChanged += RefreshAll;
            }

            if (player1Health != null)
            {
                player1Health.OnHealthChanged += OnP1HealthChanged;
            }

            if (player2Health != null)
            {
                player2Health.OnHealthChanged += OnP2HealthChanged;
            }

            RefreshAll();
        }

        private void OnDisable()
        {
            if (roundManager != null)
            {
                roundManager.OnStateChanged -= RefreshAll;
            }

            if (player1Health != null)
            {
                player1Health.OnHealthChanged -= OnP1HealthChanged;
            }

            if (player2Health != null)
            {
                player2Health.OnHealthChanged -= OnP2HealthChanged;
            }
        }

        public void RefreshAll()
        {
            if (roundManager == null)
            {
                return;
            }

            bool inMatch = roundManager.Phase != MatchPhase.Menu;
            if (hudRoot != null)
            {
                hudRoot.SetActive(inMatch);
            }

            if (nameTextP1 != null)
            {
                nameTextP1.text = roundManager.Player1Name;
            }

            if (nameTextP2 != null)
            {
                nameTextP2.text = roundManager.Player2Name;
            }

            UpdateHealthBars();
            UpdateClock(roundManager.TimerSeconds);
            UpdateRoundIcons(roundIconsP1, roundManager.Player1RoundsWon);
            UpdateRoundIcons(roundIconsP2, roundManager.Player2RoundsWon);

            bool showBanner = inMatch && !roundManager.IsPaused && !string.IsNullOrEmpty(roundManager.BannerText);
            if (bannerRoot != null)
            {
                bannerRoot.SetActive(showBanner);
            }

            if (showBanner)
            {
                if (bannerText != null) bannerText.text = roundManager.BannerText;
                if (subBannerText != null) subBannerText.text = roundManager.SubBannerText;
            }

            if (pausePanel != null)
            {
                pausePanel.SetActive(inMatch && roundManager.IsPaused);
            }

            bool showMatchOver = roundManager.Phase == MatchPhase.MatchOver && !roundManager.IsPaused;
            if (matchOverPanel != null)
            {
                matchOverPanel.SetActive(showMatchOver);
            }

            if (showMatchOver && matchOverWinnerText != null)
            {
                matchOverWinnerText.text = $"GANA {roundManager.WinnerName}";
            }
        }

        private void OnP1HealthChanged(int current, int max)
        {
            if (healthFillP1 != null)
            {
                healthFillP1.fillAmount = max > 0 ? Mathf.Clamp01((float)current / max) : 0f;
            }
        }

        private void OnP2HealthChanged(int current, int max)
        {
            if (healthFillP2 != null)
            {
                healthFillP2.fillAmount = max > 0 ? Mathf.Clamp01((float)current / max) : 0f;
            }
        }

        private void UpdateHealthBars()
        {
            if (healthFillP1 != null && player1Health != null)
            {
                healthFillP1.fillAmount = Mathf.Clamp01(player1Health.Normalized);
            }

            if (healthFillP2 != null && player2Health != null)
            {
                healthFillP2.fillAmount = Mathf.Clamp01(player2Health.Normalized);
            }
        }

        private void UpdateClock(int seconds)
        {
            int clamped = Mathf.Clamp(seconds, 0, 99);
            int tens = clamped / 10;
            int ones = clamped % 10;

            if (clockDigitLeft != null)
            {
                clockDigitLeft.text = tens.ToString();
            }

            if (clockDigitRight != null)
            {
                clockDigitRight.text = ones.ToString();
            }
        }

        private void UpdateRoundIcons(UnityEngine.UI.Image[] icons, int roundsWon)
        {
            if (icons == null)
            {
                return;
            }

            for (int i = 0; i < icons.Length; i++)
            {
                if (icons[i] == null)
                {
                    continue;
                }

                bool won = i < roundsWon;
                Sprite target = won ? chapitaWonSprite : chapitaPendingSprite;
                if (target != null)
                {
                    icons[i].sprite = target;
                }
            }
        }

        private void OnResumeClicked() => roundManager?.ResumeFromPause();
        private void OnRestartClicked() => roundManager?.RestartMatch();
        private void OnRematchClicked() => roundManager?.StartNewMatch();
        private void OnMenuClicked() => roundManager?.ReturnToMenu();
    }
}
