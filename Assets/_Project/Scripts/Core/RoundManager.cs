using System;
using DominicanStreet.CameraSystem;
using DominicanStreet.Combat;
using DominicanStreet.Core;
using DominicanStreet.Fighter;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DominicanStreet.Core
{
    public enum MatchPhase
    {
        Menu,
        Intro,
        Fighting,
        RoundOver,
        MatchOver
    }

    /// <summary>
    /// Controla rondas (mejor de 3, gana quien llegue a 2), reloj de 99 a 0 (60 pasos = 1 s),
    /// empates por tiempo (se repite la ronda), textos "¡Dale!" / "¡Se acabó!" y pausa con Esc.
    /// No modifica el ritmo del combate ni el comportamiento del bot.
    /// </summary>
    public class RoundManager : MonoBehaviour, IFighterTickable
    {
        [Header("Referencias")]
        [SerializeField] private SimulationClock simulationClock;
        [SerializeField] private FighterMotor player1Motor;
        [SerializeField] private FighterMotor player2Motor;
        [SerializeField] private FighterCombat player1Combat;
        [SerializeField] private FighterCombat player2Combat;
        [SerializeField] private FightingCameraController fightingCamera;

        [Header("Configuracion de rondas")]
        [SerializeField, Min(1)] private int roundsToWin = 2;
        [SerializeField, Min(10)] private int roundDurationSeconds = 99;
        [SerializeField, Min(15)] private int introFrames = 75;       // ~1.25 s ("¡Dale!")
        [SerializeField, Min(30)] private int roundOverFrames = 110;  // ~1.83 s ("¡Se acabó!")
        [SerializeField] private float player1StartX = -2.0f;
        [SerializeField] private float player2StartX = 2.0f;

        [Header("Nombres oficiales")]
        [SerializeField] private string player1Name = "EL BARBÚ";
        [SerializeField] private string player2Name = "EL TÍGUERE";

        public MatchPhase Phase { get; private set; } = MatchPhase.Menu;
        public int CurrentRound { get; private set; } = 1;
        public int Player1RoundsWon { get; private set; }
        public int Player2RoundsWon { get; private set; }
        public int RoundsToWin => roundsToWin;
        public int TimerSeconds { get; private set; } = 99;
        public bool IsPaused { get; private set; }
        public string Player1Name => player1Name;
        public string Player2Name => player2Name;
        public string BannerText { get; private set; } = string.Empty;
        public string SubBannerText { get; private set; } = string.Empty;
        public string WinnerName { get; private set; } = string.Empty;

        public event Action OnStateChanged;
        public event Action OnReturnToMenuRequested;

        private int _phaseFramesRemaining;
        private int _secondStepCounter;
        private bool _wasPausedBeforePauseMenu;

        private void Awake()
        {
            TimerSeconds = roundDurationSeconds;
        }

        private void OnEnable()
        {
            if (simulationClock != null)
            {
                simulationClock.Register(this);
            }
        }

        private void OnDisable()
        {
            if (simulationClock != null)
            {
                simulationClock.Unregister(this);
            }
        }

        private void Update()
        {
            if (Phase == MatchPhase.Menu || Phase == MatchPhase.MatchOver)
            {
                return;
            }

            Keyboard kb = Keyboard.current;
            if (kb != null && kb.escapeKey.wasPressedThisFrame)
            {
                if (IsPaused)
                {
                    ResumeFromPause();
                }
                else
                {
                    PauseGame();
                }
            }
        }

        public void StartNewMatch()
        {
            IsPaused = false;
            CurrentRound = 1;
            Player1RoundsWon = 0;
            Player2RoundsWon = 0;
            WinnerName = string.Empty;

            BeginRound();
            simulationClock?.Resume();
        }

        public void BeginRound()
        {
            TimerSeconds = roundDurationSeconds;
            _secondStepCounter = 0;
            _phaseFramesRemaining = introFrames;
            Phase = MatchPhase.Intro;
            BannerText = "¡Dale!";
            SubBannerText = $"RONDA {CurrentRound}";

            ResetFightersForRound();
            SetFightersControlEnabled(false);

            NotifyStateChanged();
        }

        public void PauseGame()
        {
            if (IsPaused || Phase == MatchPhase.Menu || Phase == MatchPhase.MatchOver)
            {
                return;
            }

            IsPaused = true;
            _wasPausedBeforePauseMenu = simulationClock != null && simulationClock.IsPaused;
            simulationClock?.Pause();
            NotifyStateChanged();
        }

        public void ResumeFromPause()
        {
            if (!IsPaused)
            {
                return;
            }

            IsPaused = false;
            if (!_wasPausedBeforePauseMenu)
            {
                simulationClock?.Resume();
            }

            NotifyStateChanged();
        }

        public void RestartMatch()
        {
            IsPaused = false;
            StartNewMatch();
        }

        public void ReturnToMenu()
        {
            IsPaused = false;
            Phase = MatchPhase.Menu;
            BannerText = string.Empty;
            SubBannerText = string.Empty;
            simulationClock?.Pause();
            NotifyStateChanged();
            OnReturnToMenuRequested?.Invoke();
        }

        public void Step(int frame)
        {
            if (IsPaused || Phase == MatchPhase.Menu || Phase == MatchPhase.MatchOver)
            {
                return;
            }

            if (Phase == MatchPhase.Intro)
            {
                _phaseFramesRemaining--;
                if (_phaseFramesRemaining <= 0)
                {
                    Phase = MatchPhase.Fighting;
                    BannerText = string.Empty;
                    SubBannerText = string.Empty;
                    SetFightersControlEnabled(true);
                    NotifyStateChanged();
                }

                return;
            }

            if (Phase == MatchPhase.Fighting)
            {
                CheckFightingOutcome();
                if (Phase != MatchPhase.Fighting)
                {
                    return;
                }

                // 60 pasos = 1 segundo exacto
                _secondStepCounter++;
                if (_secondStepCounter >= SimulationClock.StepsPerSecond)
                {
                    _secondStepCounter = 0;
                    if (TimerSeconds > 0)
                    {
                        TimerSeconds--;
                        NotifyStateChanged();
                    }

                    if (TimerSeconds <= 0)
                    {
                        ResolveTimeOver();
                    }
                }

                return;
            }

            if (Phase == MatchPhase.RoundOver)
            {
                _phaseFramesRemaining--;
                if (_phaseFramesRemaining <= 0)
                {
                    if (Player1RoundsWon >= roundsToWin || Player2RoundsWon >= roundsToWin)
                    {
                        Phase = MatchPhase.MatchOver;
                        BannerText = "¡Se acabó!";
                        WinnerName = Player1RoundsWon >= roundsToWin ? player1Name : player2Name;
                        SubBannerText = $"GANA {WinnerName}";
                        SetFightersControlEnabled(false);
                        NotifyStateChanged();
                    }
                    else
                    {
                        BeginRound();
                    }
                }
            }
        }

        private void CheckFightingOutcome()
        {
            bool p1Ko = player1Combat != null && player1Combat.Health != null && player1Combat.Health.IsKO;
            bool p2Ko = player2Combat != null && player2Combat.Health != null && player2Combat.Health.IsKO;

            if (!p1Ko && !p2Ko)
            {
                return;
            }

            if (p1Ko && p2Ko)
            {
                // Doble K.O.: se repite la ronda sin sumar chapita.
                EnterRoundOver(0, "¡Se acabó!", "EMPATE — SE REPITE");
            }
            else if (p2Ko)
            {
                EnterRoundOver(1, "¡Se acabó!", $"K.O. — {player1Name}");
            }
            else
            {
                EnterRoundOver(2, "¡Se acabó!", $"K.O. — {player2Name}");
            }
        }

        private void ResolveTimeOver()
        {
            int hp1 = player1Combat != null && player1Combat.Health != null ? player1Combat.Health.CurrentHealth : 0;
            int hp2 = player2Combat != null && player2Combat.Health != null ? player2Combat.Health.CurrentHealth : 0;

            if (hp1 == hp2)
            {
                // Si empatan en vida, se repite la ronda sin sumar chapita.
                EnterRoundOver(0, "¡Se acabó!", "EMPATE — SE REPITE");
            }
            else if (hp1 > hp2)
            {
                EnterRoundOver(1, "¡Se acabó!", $"TIEMPO — {player1Name}");
            }
            else
            {
                EnterRoundOver(2, "¡Se acabó!", $"TIEMPO — {player2Name}");
            }
        }

        private void EnterRoundOver(int winnerPlayer, string banner, string subBanner)
        {
            Phase = MatchPhase.RoundOver;
            _phaseFramesRemaining = roundOverFrames;
            BannerText = banner;
            SubBannerText = subBanner;
            SetFightersControlEnabled(false);

            if (winnerPlayer == 1)
            {
                Player1RoundsWon++;
                CurrentRound++;
            }
            else if (winnerPlayer == 2)
            {
                Player2RoundsWon++;
                CurrentRound++;
            }

            NotifyStateChanged();
        }

        private void ResetFightersForRound()
        {
            player1Motor?.ResetTo(player1StartX, 1);
            player2Motor?.ResetTo(player2StartX, -1);

            player1Combat?.ResetCombatState();
            player2Combat?.ResetCombatState();

            player1Combat?.Health?.ResetHealth();
            player2Combat?.Health?.ResetHealth();

            fightingCamera?.SnapToTargets();
        }

        private void SetFightersControlEnabled(bool enabled)
        {
            if (player1Motor != null) player1Motor.CanMove = enabled;
            if (player2Motor != null) player2Motor.CanMove = enabled;
            if (player1Combat != null) player1Combat.CanAttack = enabled;
            if (player2Combat != null) player2Combat.CanAttack = enabled;
        }

        private void NotifyStateChanged()
        {
            OnStateChanged?.Invoke();
        }
    }
}
