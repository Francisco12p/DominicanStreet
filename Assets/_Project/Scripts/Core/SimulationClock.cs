using System;
using System.Collections.Generic;
using UnityEngine;

namespace DominicanStreet.Core
{
    /// <summary>
    /// Reloj determinista de simulacion fija a 60 pasos por segundo.
    /// Independiente de la tasa de render (Update) y de la fisica de Unity (FixedUpdate).
    /// </summary>
    public class SimulationClock : MonoBehaviour
    {
        public const int StepsPerSecond = 60;
        public const double StepDeltaDouble = 1.0 / StepsPerSecond;
        public const float StepDelta = 1f / StepsPerSecond;

        [Header("Configuracion")]
        [SerializeField, Min(1)] private int maxStepsPerFrame = 4;
        [SerializeField] private bool startPaused;

        public int CurrentFrame { get; private set; }
        public int StepsLastSecond { get; private set; }
        public bool IsPaused { get; private set; }
        public int HitstopFramesRemaining { get; private set; }
        public bool IsInHitstop => HitstopFramesRemaining > 0;

        /// <summary>
        /// Se dispara al final de cada paso fijo de simulacion con el numero de cuadro actual.
        /// </summary>
        public event Action<int> OnStep;

        private readonly List<IFighterTickable> _tickables = new List<IFighterTickable>();
        private double _accumulator;
        private double _rateTimer;
        private int _stepsThisSecond;

        private void Awake()
        {
            IsPaused = startPaused;
        }

        private void Update()
        {
            if (IsPaused)
            {
                return;
            }

            float dt = Time.deltaTime;
            // Limita picos de lag (ej. breakpoints o cambios de ventana) para evitar la espiral de la muerte.
            double maxDelta = StepDeltaDouble * maxStepsPerFrame;
            if (dt > maxDelta)
            {
                dt = (float)maxDelta;
            }

            _accumulator += dt;
            _rateTimer += dt;

            int executed = 0;
            while (_accumulator >= StepDeltaDouble && executed < maxStepsPerFrame)
            {
                _accumulator -= StepDeltaDouble;
                AdvanceOneStep();
                executed++;
            }

            if (_rateTimer >= 1.0)
            {
                StepsLastSecond = _stepsThisSecond;
                _stepsThisSecond = 0;
                _rateTimer -= 1.0;
            }
        }

        public void Register(IFighterTickable tickable)
        {
            if (tickable == null || _tickables.Contains(tickable))
            {
                return;
            }

            _tickables.Add(tickable);
        }

        public void Unregister(IFighterTickable tickable)
        {
            if (tickable == null)
            {
                return;
            }

            _tickables.Remove(tickable);
        }

        public void Pause()
        {
            IsPaused = true;
        }

        public void Resume()
        {
            IsPaused = false;
        }

        public void TriggerHitstop(int frames)
        {
            if (frames <= 0)
            {
                return;
            }

            if (frames > HitstopFramesRemaining)
            {
                HitstopFramesRemaining = frames;
            }
        }

        public void ResetClock()
        {
            CurrentFrame = 0;
            _accumulator = 0.0;
            _rateTimer = 0.0;
            _stepsThisSecond = 0;
            StepsLastSecond = 0;
            HitstopFramesRemaining = 0;
        }

        /// <summary>
        /// Ejecuta exactamente un paso de simulacion (util tambien para pruebas automatizadas).
        /// </summary>
        public void AdvanceOneStep()
        {
            CurrentFrame++;
            _stepsThisSecond++;

            if (HitstopFramesRemaining > 0)
            {
                HitstopFramesRemaining--;
                return;
            }

            for (int i = 0; i < _tickables.Count; i++)
            {
                _tickables[i].Step(CurrentFrame);
            }

            OnStep?.Invoke(CurrentFrame);
        }
    }
}
