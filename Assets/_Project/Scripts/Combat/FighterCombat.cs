using System;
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

    public enum CombatState
    {
        Normal,
        Hitstun,
        Blockstun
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

        private IFighterInputSource _inputSourceOverride;
        private IFighterInputSource ActiveInput => _inputSourceOverride ?? inputProvider;

        public void SetInputSource(IFighterInputSource source)
        {
            _inputSourceOverride = source;
        }

        public MoveData CurrentMove { get; private set; }
        public AttackPhase CurrentPhase { get; private set; } = AttackPhase.None;
        public CombatState State { get; private set; } = CombatState.Normal;
        public int StunFramesRemaining { get; private set; }
        public int MoveFrame { get; private set; }
        public bool HasConnectedCurrentMove { get; private set; }
        public bool LastHitWasBlocked { get; private set; }
        public int ComboCount { get; private set; }
        public bool HasActiveHitbox { get; private set; }
        public CombatBox2D ActiveHitbox { get; private set; }
        public string LastEvent { get; private set; } = "—";
        public FighterHealth Health => health;
        public FighterMotor Motor => motor;
        public SimulationClock Clock => simulationClock;

        /// <summary>
        /// Se dispara al conectar un golpe o bloqueo: (posicion en mundo, MoveData, si fue bloqueado).
        /// </summary>
        public event Action<Vector3, MoveData, bool> OnHitLanded;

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

            if (ComboCount > 0 && opponent != null && opponent.State != CombatState.Hitstun)
            {
                ComboCount = 0;
            }

            if (State != CombatState.Normal)
            {
                StunFramesRemaining--;
                if (StunFramesRemaining <= 0)
                {
                    StunFramesRemaining = 0;
                    State = CombatState.Normal;
                    CanAttack = true;
                    if (motor != null)
                    {
                        motor.CanMove = true;
                    }
                }

                return;
            }

            if (CurrentMove == null)
            {
                TryStartAttackFromBuffer(frame);
                return;
            }

            // Cadena de combo: solo permite cancelar si el golpe actual ya conecto (hit o block segun MoveData).
            if (HasConnectedCurrentMove && TryCancelIntoCombo(frame))
            {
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
                        int attackerFacing = motor != null ? motor.Facing : 1;
                        bool blocked = opponent.ReceiveHit(CurrentMove, attackerFacing, this);
                        LastHitWasBlocked = blocked;

                        if (blocked)
                        {
                            ComboCount = 0;
                            LastEvent = $"{CurrentMove.moveName} BLOQUEADO (-{CurrentMove.chipDamage}) @{frame}";
                        }
                        else
                        {
                            ComboCount++;
                            string comboTag = ComboCount > 1 ? $" [COMBO x{ComboCount}]" : string.Empty;
                            LastEvent = $"{CurrentMove.moveName} (-{CurrentMove.damage} HP){comboTag} @{frame}";
                        }

                        if (simulationClock != null && CurrentMove.hitstopFrames > 0)
                        {
                            simulationClock.TriggerHitstop(CurrentMove.hitstopFrames);
                        }

                        // Punto de impacto en el solape entre hitbox y hurtbox.
                        float hitX = Mathf.Clamp(targetHurtbox.Center.x, ActiveHitbox.MinX, ActiveHitbox.MaxX);
                        float hitY = Mathf.Clamp(targetHurtbox.Center.y, ActiveHitbox.MinY, ActiveHitbox.MaxY);
                        OnHitLanded?.Invoke(new Vector3(hitX, hitY, 0f), CurrentMove, blocked);
                    }
                }
            }
        }

        /// <summary>
        /// Procesa un impacto entrante: decide bloqueo alto/bajo, dano o chipDamage, stun y pushback.
        /// </summary>
        public bool ReceiveHit(MoveData move, int attackerFacing, FighterCombat attacker)
        {
            if (move == null)
            {
                return false;
            }

            bool blocked = CanBlockMove(move);

            if (blocked)
            {
                health?.ApplyDamage(move.chipDamage);
                State = CombatState.Blockstun;
                StunFramesRemaining = Mathf.Max(1, move.blockstunFrames);
                ApplyMutualPushback(attackerFacing * move.pushbackOnBlock, attacker);
            }
            else
            {
                CancelCurrentMove();
                health?.ApplyDamage(move.damage);
                State = CombatState.Hitstun;
                StunFramesRemaining = Mathf.Max(1, move.hitstunFrames);
                ApplyMutualPushback(attackerFacing * move.pushbackOnHit, attacker);
            }

            CanAttack = false;
            if (motor != null)
            {
                motor.CanMove = false;
            }

            return blocked;
        }

        public void ResetCombatState()
        {
            CancelCurrentMove();
            State = CombatState.Normal;
            StunFramesRemaining = 0;
            ComboCount = 0;
            CanAttack = true;
            LastEvent = "—";

            if (motor != null)
            {
                motor.CanMove = true;
            }
        }

        private bool CanBlockMove(MoveData move)
        {
            if (motor == null || ActiveInput == null)
            {
                return false;
            }

            // No puedes bloquear mientras atacas, en hitstun o en el aire.
            if (CurrentMove != null || State == CombatState.Hitstun || !motor.IsGrounded)
            {
                return false;
            }

            FighterInputFrame input = ActiveInput.CurrentInput;
            bool holdingBack = (input.MoveX * motor.Facing) < 0;
            if (!holdingBack)
            {
                return false;
            }

            bool crouching = motor.State == FighterMovementState.Crouch || input.MoveY < 0;
            switch (move.hitHeight)
            {
                case HitHeight.High:
                    return !crouching;
                case HitHeight.Mid:
                    return true;
                case HitHeight.Low:
                    return crouching;
                default:
                    return true;
            }
        }

        private void ApplyMutualPushback(float signedDistance, FighterCombat attacker)
        {
            if (motor == null || Mathf.Abs(signedDistance) < 0.0001f)
            {
                return;
            }

            float applied = motor.ApplyPushback(signedDistance);
            float leftover = signedDistance - applied;

            // Si el defensor esta contra la esquina, el resto del empuje desplaza al atacante hacia atras.
            if (Mathf.Abs(leftover) > 0.001f && attacker != null && attacker.Motor != null)
            {
                attacker.Motor.ApplyPushback(-leftover);
            }
        }

        public void CancelCurrentMove()
        {
            CurrentMove = null;
            CurrentPhase = AttackPhase.None;
            MoveFrame = 0;
            HasConnectedCurrentMove = false;
            LastHitWasBlocked = false;
            HasActiveHitbox = false;

            if (motor != null)
            {
                motor.CanMove = true;
            }
        }

        private bool TryCancelIntoCombo(int frame)
        {
            if (CurrentMove == null || CurrentMove.cancelInto == null || CurrentMove.cancelInto.Length == 0)
            {
                return false;
            }

            if (LastHitWasBlocked && !CurrentMove.allowCancelOnBlock)
            {
                return false;
            }

            if (ActiveInput == null || ActiveInput.Buffer == null)
            {
                return false;
            }

            for (int i = 0; i < CurrentMove.cancelInto.Length; i++)
            {
                MoveData nextMove = CurrentMove.cancelInto[i];
                if (nextMove == null)
                {
                    continue;
                }

                if (ActiveInput.Buffer.TryConsume(nextMove.button, frame))
                {
                    StartMove(nextMove);
                    return true;
                }
            }

            return false;
        }

        private void TryStartAttackFromBuffer(int frame)
        {
            if (!CanAttack || ActiveInput == null || ActiveInput.Buffer == null || moves == null || moves.Length == 0)
            {
                return;
            }

            for (int i = 0; i < ButtonPriority.Length; i++)
            {
                FighterButton btn = ButtonPriority[i];
                if (!ActiveInput.Buffer.HasBuffered(btn, frame))
                {
                    continue;
                }

                MoveData move = FindMove(btn);
                if (move == null)
                {
                    continue;
                }

                ActiveInput.Buffer.TryConsume(btn, frame);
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
            // Hurtbox: verde normal, amarillo hitstun, cian blockstun
            CombatBox2D hurt = GetHurtbox();
            if (State == CombatState.Hitstun)
            {
                Gizmos.color = new Color(1f, 0.85f, 0.1f, 0.95f);
            }
            else if (State == CombatState.Blockstun)
            {
                Gizmos.color = new Color(0.15f, 0.85f, 1f, 0.95f);
            }
            else
            {
                Gizmos.color = new Color(0.15f, 0.95f, 0.25f, 0.9f);
            }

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
