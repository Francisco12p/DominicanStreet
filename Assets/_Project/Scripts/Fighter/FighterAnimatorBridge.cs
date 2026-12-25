using DominicanStreet.Combat;
using DominicanStreet.Core;
using DominicanStreet.Fighter;
using DominicanStreet.Input;
using UnityEngine;

namespace DominicanStreet.Fighter
{
    /// <summary>
    /// Conecta el Animator del modelo 3D humanoide con FighterMotor y FighterCombat.
    /// - No modifica el ritmo del combate ni usa Root Motion (la posicion sigue siendo 100% determinista).
    /// - Congela el Animator durante el HITSTOP para que el impacto se sienta pesado.
    /// - Rota limpiamente en Y (+90 derecha / -90 izquierda) sin escala negativa.
    /// - Simula agachado y salto de forma sutil mientras no haya clips dedicados.
    /// </summary>
    public class FighterAnimatorBridge : MonoBehaviour
    {
        [Header("Referencias")]
        [SerializeField] private FighterMotor motor;
        [SerializeField] private FighterCombat combat;
        [SerializeField] private Animator animator;
        [SerializeField] private Transform modelRoot;

        [Header("Orientacion")]
        [SerializeField] private float rightFacingYaw = 90f;
        [SerializeField] private float leftFacingYaw = -90f;

        [Header("Ajuste temporal para agacharse (sin clip dedicado)")]
        [SerializeField, Range(0.5f, 1f)] private float crouchScaleY = 0.72f;
        [SerializeField, Min(1f)] private float crouchBlendSpeed = 16f;

        private static readonly int MoveStateHash = Animator.StringToHash("MoveState");
        private static readonly int IsBlockingHash = Animator.StringToHash("IsBlocking");
        private static readonly int IsHitstunHash = Animator.StringToHash("IsHitstun");

        private static readonly int StateIdle = Animator.StringToHash("Idle");
        private static readonly int StateWalkF = Animator.StringToHash("Walk_F");
        private static readonly int StateWalkB = Animator.StringToHash("Walk_B");
        private static readonly int StateGuard = Animator.StringToHash("Guard");
        private static readonly int StateGuardHit = Animator.StringToHash("Guard_Hit");
        private static readonly int StateHit = Animator.StringToHash("Hit");
        private static readonly int StateKO = Animator.StringToHash("KO");
        private static readonly int StateAtkLP = Animator.StringToHash("Atk_LP");
        private static readonly int StateAtkHP = Animator.StringToHash("Atk_HP");
        private static readonly int StateAtkLK = Animator.StringToHash("Atk_LK");
        private static readonly int StateAtkHK = Animator.StringToHash("Atk_HK");

        private MoveData _lastMove;
        private int _lastMoveFrame = -1;
        private CombatState _lastCombatState = CombatState.Normal;
        private int _currentBaseHash;
        private float _currentScaleY = 1f;
        private bool _hasGuardHitState;
        private bool _hasKOState;
        private bool _wasKO;

        private void Awake()
        {
            if (animator != null)
            {
                animator.applyRootMotion = false;
                _hasGuardHitState = animator.HasState(0, StateGuardHit);
                _hasKOState = animator.HasState(0, StateKO);
            }
        }

        private void LateUpdate()
        {
            if (motor == null || animator == null)
            {
                return;
            }

            // 1. Orientacion limpia en Y (sin escala negativa).
            Transform root = modelRoot != null ? modelRoot : animator.transform;
            float yaw = motor.Facing >= 0 ? rightFacingYaw : leftFacingYaw;
            root.localRotation = Quaternion.Euler(0f, yaw, 0f);

            // 2. Flexion temporal al agacharse (pies siempre en y = 0).
            float targetScaleY = motor.State == FighterMovementState.Crouch ? crouchScaleY : 1f;
            _currentScaleY = Mathf.Lerp(_currentScaleY, targetScaleY, 1f - Mathf.Exp(-crouchBlendSpeed * Time.deltaTime));
            root.localScale = new Vector3(1f, _currentScaleY, 1f);
            root.localPosition = Vector3.zero;

            // 3. Congelar animacion durante HITSTOP.
            SimulationClock clock = combat != null ? combat.Clock : null;
            if (clock != null && clock.IsInHitstop)
            {
                animator.speed = 0f;
                return;
            }

            animator.speed = 1f;

            // 4. Sincronizar parametros y disparar estados directos.
            CombatState combatState = combat != null ? combat.State : CombatState.Normal;
            MoveData move = combat != null ? combat.CurrentMove : null;
            int moveFrame = combat != null ? combat.MoveFrame : -1;

            animator.SetInteger(MoveStateHash, (int)motor.State);
            animator.SetBool(IsBlockingHash, combatState == CombatState.Blockstun);
            animator.SetBool(IsHitstunHash, combatState == CombatState.Hitstun);

            // Prioridad 0: K.O. (caida estilo Mortal Kombat hasta que empiece la siguiente ronda)
            bool isKO = combat != null && combat.Health != null && combat.Health.IsKO;
            if (isKO)
            {
                if (!_wasKO)
                {
                    _wasKO = true;
                    if (_hasKOState)
                    {
                        PlayState(StateKO, 0.05f, true);
                    }
                    else
                    {
                        PlayState(StateHit, 0.05f, true);
                    }
                }
                _lastMove = null;
                _lastMoveFrame = -1;
                return;
            }
            else if (_wasKO)
            {
                // Al reiniciar la ronda vuelve a ponerse de pie
                _wasKO = false;
                _lastCombatState = CombatState.Normal;
                PlayState(StateIdle, 0.12f, true);
            }

            // Prioridad 1: Hitstun
            if (combatState == CombatState.Hitstun)
            {
                if (_lastCombatState != CombatState.Hitstun)
                {
                    PlayState(StateHit, 0.04f, true);
                }
                _lastCombatState = combatState;
                _lastMove = null;
                _lastMoveFrame = -1;
                return;
            }

            // Prioridad 2: Blockstun
            if (combatState == CombatState.Blockstun)
            {
                if (_lastCombatState != CombatState.Blockstun)
                {
                    int guardState = _hasGuardHitState ? StateGuardHit : StateGuard;
                    PlayState(guardState, 0.04f, true);
                }
                _lastCombatState = combatState;
                _lastMove = null;
                _lastMoveFrame = -1;
                return;
            }

            _lastCombatState = combatState;

            // Prioridad 3: Ataque actual
            if (move != null)
            {
                bool isNewAttack = move != _lastMove || moveFrame < _lastMoveFrame;
                if (isNewAttack)
                {
                    PlayState(GetAttackHash(move.button), 0.04f, true);
                    _lastMove = move;
                }

                // Sincroniza ligeramente la velocidad para que la pose no se corte rara en golpes rapidos.
                if (move.TotalFrames > 0)
                {
                    float moveSeconds = move.TotalFrames * SimulationClock.StepDelta;
                    AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
                    if (info.length > 0.05f && moveSeconds > 0.05f)
                    {
                        animator.speed = Mathf.Clamp(info.length / moveSeconds, 0.85f, 2.2f);
                    }
                }

                _lastMoveFrame = moveFrame;
                return;
            }

            _lastMove = null;
            _lastMoveFrame = -1;

            // Prioridad 4: Movimiento base
            int targetHash = StateIdle;
            if (motor.State == FighterMovementState.WalkForward) targetHash = StateWalkF;
            else if (motor.State == FighterMovementState.WalkBackward) targetHash = StateWalkB;

            if (_currentBaseHash != targetHash)
            {
                PlayState(targetHash, 0.08f, false);
            }
        }

        private void PlayState(int stateHash, float fadeDuration, bool forceRestart)
        {
            if (!animator.HasState(0, stateHash))
            {
                return;
            }

            if (forceRestart)
            {
                animator.CrossFadeInFixedTime(stateHash, fadeDuration, 0, 0f);
            }
            else
            {
                animator.CrossFadeInFixedTime(stateHash, fadeDuration, 0);
            }

            _currentBaseHash = stateHash;
        }

        private static int GetAttackHash(FighterButton button)
        {
            switch (button)
            {
                case FighterButton.LP: return StateAtkLP;
                case FighterButton.HP: return StateAtkHP;
                case FighterButton.LK: return StateAtkLK;
                case FighterButton.HK: return StateAtkHK;
                default: return StateAtkLP;
            }
        }
    }
}
