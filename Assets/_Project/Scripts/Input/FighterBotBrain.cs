using System.Collections.Generic;
using DominicanStreet.Combat;
using DominicanStreet.Core;
using DominicanStreet.Fighter;
using UnityEngine;

namespace DominicanStreet.Input
{
    public enum BotDifficulty
    {
        Easy,
        Normal
    }

    /// <summary>
    /// IA para el P2 que genera FighterInputFrame igual que un jugador.
    /// Funciona con un buffer de retraso de percepcion (reaction delay) para no leer botones instantaneamente.
    /// </summary>
    public class FighterBotBrain : MonoBehaviour, IFighterTickable, IFighterInputSource
    {
        [Header("Configuracion")]
        [SerializeField] private PlayerSlot playerSlot = PlayerSlot.Player2;
        [SerializeField] private BotDifficulty difficulty = BotDifficulty.Normal;
        [SerializeField] private SimulationClock simulationClock;
        [SerializeField] private FighterMotor selfMotor;
        [SerializeField] private FighterMotor opponentMotor;
        [SerializeField] private FighterCombat selfCombat;
        [SerializeField] private FighterCombat opponentCombat;

        [Header("Buffer")]
        [SerializeField, Min(1)] private int bufferWindowFrames = 8;

        public PlayerSlot Slot => playerSlot;
        public BotDifficulty Difficulty { get => difficulty; set => difficulty = value; }
        public FighterInputFrame CurrentInput { get; private set; }
        public InputBuffer Buffer { get; private set; }

        private struct PerceivedOpponentState
        {
            public int Frame;
            public float PosX;
            public float PosY;
            public bool IsAttacking;
            public AttackPhase Phase;
            public HitHeight HitHeight;
        }

        private readonly Queue<PerceivedOpponentState> _perceptionQueue = new Queue<PerceivedOpponentState>();

        // Temporizadores y estados internos de decision
        private int _actionTimer;
        private int _desiredMoveX;
        private int _desiredMoveY;
        private bool _isDecidingBlock;
        private FighterButton _latchedBotPresses;
        private int _seed;

        private void Awake()
        {
            Buffer = new InputBuffer(bufferWindowFrames);
            _seed = 73856093;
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
            CurrentInput = FighterInputFrame.Empty;
        }

        public void AssignClock(SimulationClock clock)
        {
            if (simulationClock != null)
            {
                simulationClock.Unregister(this);
            }

            simulationClock = clock;

            if (isActiveAndEnabled && simulationClock != null)
            {
                simulationClock.Register(this);
            }
        }

        public void SetupReferences(FighterMotor selfM, FighterMotor oppM, FighterCombat selfC, FighterCombat oppC)
        {
            selfMotor = selfM;
            opponentMotor = oppM;
            selfCombat = selfC;
            opponentCombat = oppC;
        }

        public void Step(int frame)
        {
            // 1. Percepcion con retraso (Reaction Delay)
            RecordOpponentPerception(frame);
            PerceivedOpponentState perceivedOpponent = GetDelayedPerception(frame);

            // 2. Toma de decisiones segun dificultad
            DecideActions(frame, perceivedOpponent);

            // 3. Empaquetar FighterInputFrame igual que un humano
            FighterButton pressed = _latchedBotPresses;
            _latchedBotPresses = FighterButton.None;

            CurrentInput = new FighterInputFrame
            {
                MoveX = _desiredMoveX,
                MoveY = _desiredMoveY,
                HeldButtons = pressed, // los botones de ataque son toques instantaneos
                PressedButtons = pressed
            };

            Buffer.Record(frame, pressed);
        }

        private int GetReactionDelayFrames()
        {
            // Facil: 16 cuadros (~266 ms). Normal: 10 cuadros (~166 ms).
            return difficulty == BotDifficulty.Easy ? 16 : 10;
        }

        private void RecordOpponentPerception(int frame)
        {
            if (opponentMotor == null) return;

            bool isAttacking = opponentCombat != null && opponentCombat.CurrentMove != null;
            AttackPhase phase = isAttacking ? opponentCombat.CurrentPhase : AttackPhase.None;
            HitHeight height = (isAttacking && opponentCombat.CurrentMove != null)
                ? opponentCombat.CurrentMove.hitHeight
                : HitHeight.Mid;

            _perceptionQueue.Enqueue(new PerceivedOpponentState
            {
                Frame = frame,
                PosX = opponentMotor.PosX,
                PosY = opponentMotor.PosY,
                IsAttacking = isAttacking,
                Phase = phase,
                HitHeight = height
            });
        }

        private PerceivedOpponentState GetDelayedPerception(int currentFrame)
        {
            int delay = GetReactionDelayFrames();
            PerceivedOpponentState result = default;

            while (_perceptionQueue.Count > 0 && currentFrame - _perceptionQueue.Peek().Frame >= delay)
            {
                result = _perceptionQueue.Dequeue();
            }

            if (result.Frame == 0 && opponentMotor != null)
            {
                // Fallback si la cola es reciente
                result.PosX = opponentMotor.PosX;
                result.PosY = opponentMotor.PosY;
            }

            return result;
        }

        private void DecideActions(int frame, PerceivedOpponentState perceivedOpponent)
        {
            if (selfMotor == null) return;

            float distance = Mathf.Abs(selfMotor.PosX - perceivedOpponent.PosX);
            int facing = selfMotor.Facing; // +1 mira a derecha, -1 a izquierda

            // A) REACCION A ATAQUE PERCIBIDO (Bloqueo a veces)
            if (perceivedOpponent.IsAttacking && (perceivedOpponent.Phase == AttackPhase.Startup || perceivedOpponent.Phase == AttackPhase.Active))
            {
                if (!_isDecidingBlock)
                {
                    _isDecidingBlock = true;
                    float blockChance = difficulty == BotDifficulty.Easy ? 0.35f : 0.65f;
                    bool shouldBlock = PseudoRandom(frame + 1) < blockChance;

                    if (shouldBlock && distance < 2.5f)
                    {
                        // Caminar hacia atras respecto a su facing
                        _desiredMoveX = -facing;
                        // Si el golpe percibido es Low, agacharse para bloquear bajo
                        _desiredMoveY = (perceivedOpponent.HitHeight == HitHeight.Low) ? -1 : 0;
                        _actionTimer = 20;
                        return;
                    }
                }
            }
            else
            {
                _isDecidingBlock = false;
            }

            // B) SEGUIR ACCION EN CURSO
            if (_actionTimer > 0)
            {
                _actionTimer--;
                return;
            }

            _desiredMoveX = 0;
            _desiredMoveY = 0;

            // C) TOMA DE DECISION DE MOVIMIENTO Y ATAQUE
            float strikeRange = 1.35f;
            float roll = PseudoRandom(frame + 2);

            if (distance > strikeRange + 0.3f)
            {
                // Acercarse al rival
                _desiredMoveX = facing;
                _actionTimer = difficulty == BotDifficulty.Easy ? 15 : 8;

                // Ocasionalmente en Normal puede saltar hacia adelante
                if (difficulty == BotDifficulty.Normal && distance > 3.0f && roll < 0.2f)
                {
                    _desiredMoveY = 1;
                    _actionTimer = 25;
                }
            }
            else if (distance <= strikeRange)
            {
                // Dentro del rango de golpe
                float attackChance = difficulty == BotDifficulty.Easy ? 0.40f : 0.70f;

                if (roll < attackChance)
                {
                    // Elegir boton de ataque
                    FighterButton chosenButton = ChooseAttackButton(roll);
                    _latchedBotPresses |= chosenButton;

                    // Si esta en Normal y conecta un golpe debil, preparar cancel en fuerte (combo)
                    if (difficulty == BotDifficulty.Normal && (chosenButton == FighterButton.LP || chosenButton == FighterButton.LK))
                    {
                        // Proximo tick intentara combo
                        _actionTimer = 8;
                    }
                    else
                    {
                        _actionTimer = difficulty == BotDifficulty.Easy ? 25 : 14;
                    }
                }
                else
                {
                    // Pequeno retroceso o pausa
                    _desiredMoveX = roll < 0.8f ? -facing : 0;
                    _actionTimer = difficulty == BotDifficulty.Easy ? 20 : 10;
                }
            }
        }

        private FighterButton ChooseAttackButton(float roll)
        {
            if (difficulty == BotDifficulty.Easy)
            {
                if (roll < 0.20f) return FighterButton.LP;
                if (roll < 0.35f) return FighterButton.LK;
                return FighterButton.HP;
            }
            else
            {
                // Normal mezcla debiles y fuertes
                if (roll < 0.30f) return FighterButton.LP;
                if (roll < 0.50f) return FighterButton.LK;
                if (roll < 0.65f) return FighterButton.HP;
                return FighterButton.HK;
            }
        }

        private float PseudoRandom(int offset)
        {
            int n = _seed + offset * 1103515245 + 12345;
            _seed = n;
            return (Mathf.Abs(n) % 1000) / 1000f;
        }
    }
}
