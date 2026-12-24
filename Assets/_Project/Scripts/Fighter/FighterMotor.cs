using DominicanStreet.Core;
using DominicanStreet.Input;
using UnityEngine;

namespace DominicanStreet.Fighter
{
    public enum FighterMovementState
    {
        Idle,
        WalkForward,
        WalkBackward,
        Crouch,
        Jump
    }

    /// <summary>
    /// Movimiento 2.5D determinista a 60 Hz en un solo plano (X/Y, con Z bloqueada).
    /// No depende de Rigidbody ni de colisiones de PhysX.
    /// </summary>
    public class FighterMotor : MonoBehaviour, IFighterTickable
    {
        [Header("Referencias")]
        [SerializeField] private SimulationClock simulationClock;
        [SerializeField] private LocalPlayerInputProvider inputProvider;
        [SerializeField] private FighterMotor opponent;
        [SerializeField] private FighterStatsData stats;

        [Header("Plano 2.5D")]
        [SerializeField] private float stageZ;
        [SerializeField] private float groundY;

        private IFighterInputSource _inputSourceOverride;
        private IFighterInputSource ActiveInput => _inputSourceOverride ?? inputProvider;

        public void SetInputSource(IFighterInputSource source)
        {
            _inputSourceOverride = source;
        }

        public float PosX { get; private set; }
        public float PosY { get; private set; }
        public float VelX { get; private set; }
        public float VelY { get; private set; }
        public int Facing { get; private set; } = 1; // +1 derecha, -1 izquierda
        public bool IsGrounded => PosY <= groundY + 0.0001f;
        public FighterMovementState State { get; private set; } = FighterMovementState.Idle;
        public FighterStatsData Stats => stats;
        public float CurrentHeight => State == FighterMovementState.Crouch ? stats.crouchHeight : stats.standHeight;
        public bool CanMove { get; set; } = true;

        private void Awake()
        {
            PosX = transform.position.x;
            PosY = groundY;
            UpdateFacingFromOpponent();
            ApplyTransform();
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

        public void Step(int frame)
        {
            if (stats == null)
            {
                return;
            }

            float dt = SimulationClock.StepDelta;
            FighterInputFrame input = ActiveInput != null ? ActiveInput.CurrentInput : FighterInputFrame.Empty;

            if (IsGrounded)
            {
                UpdateFacingFromOpponent();
                StepGrounded(input);
            }
            else
            {
                StepAirborne(dt);
            }

            // Integra posicion en plano 2.5D (X/Y) con Z estrictamente bloqueada.
            PosX += VelX * dt;
            PosY += VelY * dt;

            if (PosY <= groundY)
            {
                PosY = groundY;
                VelY = 0f;
                if (State == FighterMovementState.Jump)
                {
                    VelX = 0f;
                    State = input.MoveY < 0 ? FighterMovementState.Crouch : FighterMovementState.Idle;
                    UpdateFacingFromOpponent();
                }
            }

            PosX = ClampToStage(PosX);

            // Solo uno de los dos resuelve la separacion de pushbox para que sea simetrica y determinista.
            if (opponent != null && ShouldResolvePushbox())
            {
                ResolvePushboxOverlap(this, opponent);
            }

            ApplyTransform();
        }

        /// <summary>
        /// Aplica un desplazamiento horizontal instantaneo (pushback de golpe/bloqueo), respetando los limites del escenario.
        /// Devuelve la distancia realmente aplicada.
        /// </summary>
        public float ApplyPushback(float deltaX)
        {
            float oldX = PosX;
            PosX = ClampToStage(PosX + deltaX);
            ApplyTransform();
            return PosX - oldX;
        }

        public void ResetTo(float startX, int facingDirection)
        {
            PosX = ClampToStage(startX);
            PosY = groundY;
            VelX = 0f;
            VelY = 0f;
            Facing = facingDirection >= 0 ? 1 : -1;
            State = FighterMovementState.Idle;
            CanMove = true;
            ApplyTransform();
        }

        private void StepGrounded(FighterInputFrame input)
        {
            if (!CanMove)
            {
                VelX = 0f;
                return;
            }

            if (input.MoveY > 0)
            {
                State = FighterMovementState.Jump;
                VelY = stats.jumpVelocity;
                VelX = input.MoveX * stats.jumpHorizontalSpeed;
                return;
            }

            if (input.MoveY < 0)
            {
                State = FighterMovementState.Crouch;
                VelX = 0f;
                return;
            }

            if (input.MoveX != 0)
            {
                bool movingForward = (input.MoveX * Facing) > 0;
                State = movingForward ? FighterMovementState.WalkForward : FighterMovementState.WalkBackward;
                float speed = movingForward ? stats.walkForwardSpeed : stats.walkBackwardSpeed;
                VelX = input.MoveX * speed;
                return;
            }

            State = FighterMovementState.Idle;
            VelX = 0f;
        }

        private void StepAirborne(float dt)
        {
            State = FighterMovementState.Jump;
            VelY -= stats.gravity * dt;
        }

        private void UpdateFacingFromOpponent()
        {
            if (opponent == null)
            {
                return;
            }

            float dx = opponent.PosX - PosX;
            if (dx > 0.01f)
            {
                Facing = 1;
            }
            else if (dx < -0.01f)
            {
                Facing = -1;
            }
        }

        private bool ShouldResolvePushbox()
        {
            if (ActiveInput != null && opponent.ActiveInput != null)
            {
                return ActiveInput.Slot < opponent.ActiveInput.Slot;
            }

            return string.CompareOrdinal(gameObject.name, opponent.gameObject.name) < 0;
        }

        private static void ResolvePushboxOverlap(FighterMotor a, FighterMotor b)
        {
            if (a.stats == null || b.stats == null)
            {
                return;
            }

            // Solo separa si las cajas verticales tambien se cruzan.
            float aTop = a.PosY + a.CurrentHeight;
            float bTop = b.PosY + b.CurrentHeight;
            if (a.PosY >= bTop || b.PosY >= aTop)
            {
                return;
            }

            float minDist = a.stats.pushboxHalfWidth + b.stats.pushboxHalfWidth;
            float dx = b.PosX - a.PosX;
            float absDx = Mathf.Abs(dx);

            if (absDx >= minDist)
            {
                return;
            }

            float dir;
            if (absDx > 0.0001f)
            {
                dir = Mathf.Sign(dx);
            }
            else
            {
                dir = a.Facing >= 0 ? 1f : -1f;
            }

            float overlap = minDist - absDx;
            float halfPush = overlap * 0.5f;

            float newA = a.ClampToStage(a.PosX - dir * halfPush);
            float newB = b.ClampToStage(b.PosX + dir * halfPush);

            // Si uno choca con la pared de la esquina, el resto del empuje recae en el otro.
            float remaining = minDist - Mathf.Abs(newB - newA);
            if (remaining > 0.0001f)
            {
                if (Mathf.Approximately(newA, a.PosX - dir * halfPush))
                {
                    newA = a.ClampToStage(newA - dir * remaining);
                }
                else
                {
                    newB = b.ClampToStage(newB + dir * remaining);
                }
            }

            a.PosX = newA;
            b.PosX = newB;
            a.ApplyTransform();
            b.ApplyTransform();
        }

        private float ClampToStage(float x)
        {
            float limit = stats.stageHalfWidth - stats.pushboxHalfWidth;
            return Mathf.Clamp(x, -limit, limit);
        }

        private void ApplyTransform()
        {
            transform.position = new Vector3(PosX, PosY, stageZ);
        }

        private void OnDrawGizmosSelected()
        {
            if (stats == null)
            {
                return;
            }

            // Pushbox actual en amarillo
            float h = Application.isPlaying ? CurrentHeight : stats.standHeight;
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireCube(
                new Vector3(transform.position.x, transform.position.y + h * 0.5f, stageZ),
                new Vector3(stats.pushboxHalfWidth * 2f, h, 0.5f));

            // Limites del escenario en cian
            Gizmos.color = Color.cyan;
            Vector3 leftBottom = new Vector3(-stats.stageHalfWidth, groundY, stageZ);
            Vector3 rightBottom = new Vector3(stats.stageHalfWidth, groundY, stageZ);
            Gizmos.DrawLine(leftBottom, leftBottom + Vector3.up * 4f);
            Gizmos.DrawLine(rightBottom, rightBottom + Vector3.up * 4f);
        }
    }
}
