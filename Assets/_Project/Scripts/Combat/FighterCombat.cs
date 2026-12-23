using DominicanStreet.Core;
using DominicanStreet.Fighter;
using DominicanStreet.Input;
using UnityEngine;

namespace DominicanStreet.Combat
{
    public enum AttackPhase
    {
        None,
        Startup,
        Active,
        Recovery
    }

    /// <summary>
    /// Ejecuta ataques, calcula cajas propias (hitbox/hurtbox) y aplica dano a 60 Hz.
    /// No usa Rigidbody ni colliders de PhysX.
    /// </summary>
    public class FighterCombat : MonoBehaviour, IFighterTickable
    {
        [Header("Referencias")]
        [SerializeField] private SimulationClock simulationClock;
        [SerializeField] private LocalPlayerInputProvider inputProvider;
        [SerializeField] private FighterMotor motor;
        [SerializeField] private FighterHealth health;
        [SerializeField] private FighterCombat opponent;

        [Header("Movimientos (ScriptableObjects)")]
        [SerializeField] private MoveData[] moves;

        public MoveData CurrentMove { get; private set; }
        public AttackPhase CurrentPhase { get; private set; } = AttackPhase.None;
        public int MoveFrame { get; private set; }
        public bool HasConnectedCurrentMove { get; private set; }
        public bool HasActiveHitbox { get; private set; }
        public CombatBox2D ActiveHitbox { get; private set; }
        public string LastEvent { get; private set; } = "—";
        public FighterHealth Health => health;
        public FighterMotor Motor => motor;

        /// <summary>
        /// Cuando es true (ej. en hitstun/blockstun en la Tarea 6), no puede iniciar nuevos ataques.
        /// </summary>
        public bool CanAttack { get; set; } = true;

        private static readonly FighterButton[] ButtonPriority =
        {
            FighterButton.HP,
            FighterButton.HK,
            FighterButton.LP,
            FighterButton.LK
        };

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

        public CombatBox2D GetHurtbox()
        {
            if (motor == null || motor.Stats == null)
            {
                return new CombatBox2D(transform.position, new Vector2(0.9f, 2f));
            }

            float width = motor.Stats.pushboxHalfWidth * 2f;
            float height = motor.CurrentHeight;
            Vector2 center = new Vector2(motor.PosX, motor.PosY + height * 0.5f);
            return new CombatBox2D(center, new Vector2(width, height));
        }

        public void Step(int frame)
        {
            HasActiveHitbox = false;

            if (CurrentMove == null)
            {
                TryStartAttackFromBuffer(frame);
                return;
            }

            MoveFrame++;
            UpdatePhase();

            if (CurrentMove == null)
            {
                return;
            }

            if (CurrentPhase == AttackPhase.Active)
            {
                ActiveHitbox = ComputeWorldHitbox(CurrentMove);
                HasActiveHitbox = true;

                if (!HasConnectedCurrentMove && opponent != null)
                {
                    CombatBox2D targetHurtbox = opponent.GetHurtbox();
                    if (ActiveHitbox.Overlaps(targetHurtbox))
                    {
                        HasConnectedCurrentMove = true;
                        int dmg = CurrentMove.damage;
                        opponent.Health?.ApplyDamage(dmg);
                        LastEvent = $"{CurrentMove.moveName} (-{dmg} HP) @{frame}";
                    }
                }
            }
        }

        public void CancelCurrentMove()
        {
            CurrentMove = null;
            CurrentPhase = AttackPhase.None;
            MoveFrame = 0;
            HasConnectedCurrentMove = false;
            HasActiveHitbox = false;

            if (motor != null)
            {
                motor.CanMove = true;
            }
        }

        private void TryStartAttackFromBuffer(int frame)
        {
            if (!CanAttack || inputProvider == null || inputProvider.Buffer == null || moves == null || moves.Length == 0)
            {
                return;
            }

            for (int i = 0; i < ButtonPriority.Length; i++)
            {
                FighterButton btn = ButtonPriority[i];
                if (!inputProvider.Buffer.HasBuffered(btn, frame))
                {
                    continue;
                }

                MoveData move = FindMove(btn);
                if (move == null)
                {
                    continue;
                }

                inputProvider.Buffer.TryConsume(btn, frame);
                StartMove(move);
                return;
            }
        }

        private void StartMove(MoveData move)
        {
            CurrentMove = move;
            MoveFrame = 0;
            HasConnectedCurrentMove = false;
            HasActiveHitbox = false;
            CurrentPhase = AttackPhase.Startup;

            if (motor != null && motor.IsGrounded)
            {
                motor.CanMove = false;
            }
        }

        private void UpdatePhase()
        {
            int startupEnd = CurrentMove.startupFrames;
            int activeEnd = startupEnd + CurrentMove.activeFrames;
            int total = CurrentMove.TotalFrames;

            if (MoveFrame <= startupEnd)
            {
                CurrentPhase = AttackPhase.Startup;
            }
            else if (MoveFrame <= activeEnd)
            {
                CurrentPhase = AttackPhase.Active;
            }
            else if (MoveFrame <= total)
            {
                CurrentPhase = AttackPhase.Recovery;
            }
            else
            {
                CancelCurrentMove();
            }
        }

        private MoveData FindMove(FighterButton button)
        {
            for (int i = 0; i < moves.Length; i++)
            {
                if (moves[i] != null && moves[i].button == button)
                {
                    return moves[i];
                }
            }

            return null;
        }

        private CombatBox2D ComputeWorldHitbox(MoveData move)
        {
            float baseX = motor != null ? motor.PosX : transform.position.x;
            float baseY = motor != null ? motor.PosY : transform.position.y;
            int facing = motor != null ? motor.Facing : 1;

            // Cuando el personaje se agacha, baja ligeramente el origen vertical de la hitbox.
            float crouchShift = (motor != null && motor.State == FighterMovementState.Crouch) ? -0.35f : 0f;

            Vector2 worldCenter = new Vector2(
                baseX + move.hitboxOffset.x * facing,
                baseY + move.hitboxOffset.y + crouchShift);

            return new CombatBox2D(worldCenter, move.hitboxSize);
        }

        private void OnDrawGizmos()
        {
            // Hurtbox en verde
            CombatBox2D hurt = GetHurtbox();
            Gizmos.color = new Color(0.15f, 0.95f, 0.25f, 0.9f);
            Gizmos.DrawWireCube(new Vector3(hurt.Center.x, hurt.Center.y, 0f), new Vector3(hurt.Size.x, hurt.Size.y, 0.4f));

            // Hitbox activa en rojo
            if (HasActiveHitbox)
            {
                Gizmos.color = new Color(1f, 0.15f, 0.15f, 0.95f);
                Gizmos.DrawCube(new Vector3(ActiveHitbox.Center.x, ActiveHitbox.Center.y, 0f), new Vector3(ActiveHitbox.Size.x, ActiveHitbox.Size.y, 0.4f));
            }
        }
    }
}
