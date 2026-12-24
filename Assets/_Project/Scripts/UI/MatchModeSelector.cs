using DominicanStreet.Combat;
using DominicanStreet.Core;
using DominicanStreet.Fighter;
using DominicanStreet.Input;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DominicanStreet.UI
{
    public enum MatchMode
    {
        PlayerVsPlayer,
        PlayerVsCpuEasy,
        PlayerVsCpuNormal
    }

    /// <summary>
    /// Menu inicial del prototipo para alternar P2 entre Jugador local y Bot IA (Facil / Normal).
    /// Pulsa Tab durante la partida para volver a abrir el menu.
    /// </summary>
    public class MatchModeSelector : MonoBehaviour
    {
        [Header("Referencias")]
        [SerializeField] private SimulationClock simulationClock;
        [SerializeField] private RoundManager roundManager;
        [SerializeField] private FighterMotor player1Motor;
        [SerializeField] private FighterMotor player2Motor;
        [SerializeField] private FighterCombat player1Combat;
        [SerializeField] private FighterCombat player2Combat;
        [SerializeField] private LocalPlayerInputProvider player2HumanInput;
        [SerializeField] private FighterBotBrain player2BotInput;

        [Header("Estado inicial")]
        [SerializeField] private bool showMenuOnStart = true;

        public MatchMode CurrentMode { get; private set; } = MatchMode.PlayerVsPlayer;

        private bool _menuVisible;
        private GUIStyle _boxStyle;
        private GUIStyle _buttonStyle;

        private void Awake()
        {
            _menuVisible = showMenuOnStart;
            if (_menuVisible && simulationClock != null)
            {
                simulationClock.Pause();
            }
        }

        private void OnEnable()
        {
            if (roundManager != null)
            {
                roundManager.OnReturnToMenuRequested += ShowMenu;
            }
        }

        private void OnDisable()
        {
            if (roundManager != null)
            {
                roundManager.OnReturnToMenuRequested -= ShowMenu;
            }
        }

        private void Update()
        {
            // Cuando RoundManager esta presente, Esc gestiona la pausa y Tab vuelve al menu si se necesita.
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.tabKey.wasPressedThisFrame && (roundManager == null || !roundManager.IsPaused))
            {
                ToggleMenu();
            }
        }

        public void ShowMenu()
        {
            _menuVisible = true;
            simulationClock?.Pause();
        }

        public void ToggleMenu()
        {
            _menuVisible = !_menuVisible;
            if (simulationClock == null) return;

            if (_menuVisible) simulationClock.Pause();
            else simulationClock.Resume();
        }

        public void SelectMode(MatchMode mode)
        {
            CurrentMode = mode;

            bool useBot = mode != MatchMode.PlayerVsPlayer;

            if (player2HumanInput != null)
            {
                player2HumanInput.enabled = !useBot;
            }

            if (player2BotInput != null)
            {
                player2BotInput.enabled = useBot;
                player2BotInput.SetupReferences(player2Motor, player1Motor, player2Combat, player1Combat);
                player2BotInput.Difficulty = mode == MatchMode.PlayerVsCpuEasy
                    ? BotDifficulty.Easy
                    : BotDifficulty.Normal;
            }

            IFighterInputSource activeSource = useBot
                ? (IFighterInputSource)player2BotInput
                : player2HumanInput;

            if (player2Motor != null) player2Motor.SetInputSource(activeSource);
            if (player2Combat != null) player2Combat.SetInputSource(activeSource);

            // Reinicio rapido al elegir modo (RoundManager inicia con "¡Dale!")
            if (roundManager != null)
            {
                _menuVisible = false;
                roundManager.StartNewMatch();
            }
            else
            {
                player1Motor?.ResetTo(-2f, 1);
                player2Motor?.ResetTo(2f, -1);
                player1Combat?.ResetCombatState();
                player2Combat?.ResetCombatState();
                player1Combat?.Health?.ResetHealth();
                player2Combat?.Health?.ResetHealth();

                _menuVisible = false;
                simulationClock?.Resume();
            }
        }

        private void EnsureStyles()
        {
            if (_boxStyle != null) return;

            _boxStyle = new GUIStyle(GUI.skin.box)
            {
                fontSize = 18,
                alignment = TextAnchor.UpperCenter,
                padding = new RectOffset(16, 16, 16, 16)
            };

            _buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 15
            };
        }

        private void OnGUI()
        {
            if (!_menuVisible)
            {
                GUI.Label(new Rect(Screen.width * 0.5f - 120f, Screen.height - 28f, 240f, 24f), $"Modo: {CurrentMode}  (Tab = Menu)");
                return;
            }

            EnsureStyles();

            float w = 320f;
            float h = 220f;
            Rect panel = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            GUI.Box(panel, "dominicanstreet — Modo de juego", _boxStyle);

            float bx = panel.x + 25f;
            float bw = w - 50f;
            float by = panel.y + 56f;

            if (GUI.Button(new Rect(bx, by, bw, 38f), "Jugador vs Jugador", _buttonStyle))
                SelectMode(MatchMode.PlayerVsPlayer);

            by += 48f;
            if (GUI.Button(new Rect(bx, by, bw, 38f), "Jugador vs CPU (Facil)", _buttonStyle))
                SelectMode(MatchMode.PlayerVsCpuEasy);

            by += 48f;
            if (GUI.Button(new Rect(bx, by, bw, 38f), "Jugador vs CPU (Normal)", _buttonStyle))
                SelectMode(MatchMode.PlayerVsCpuNormal);
        }
    }
}
