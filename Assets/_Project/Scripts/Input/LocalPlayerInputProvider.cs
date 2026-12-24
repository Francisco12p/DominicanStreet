using DominicanStreet.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DominicanStreet.Input
{
    public enum PlayerSlot
    {
        Player1 = 0,
        Player2 = 1
    }

    /// <summary>
    /// Captura la entrada local de un jugador mediante Unity Input System y la congela
    /// una vez por cada paso fijo del SimulationClock (60 Hz).
    /// Acumula pulsaciones rapidas entre pasos en Update() para no perder inputs.
    /// </summary>
    public class LocalPlayerInputProvider : MonoBehaviour, IFighterTickable, IFighterInputSource
    {
        [Header("Jugador")]
        [SerializeField] private PlayerSlot playerSlot = PlayerSlot.Player1;
        [SerializeField] private SimulationClock simulationClock;

        [Header("Buffer")]
        [SerializeField, Min(1)] private int bufferWindowFrames = 8;

        [Header("Gamepad (opcional)")]
        [SerializeField] private bool allowGamepad = true;
        [SerializeField, Range(0f, 0.9f)] private float stickDeadzone = 0.35f;

        public PlayerSlot Slot => playerSlot;
        public FighterInputFrame CurrentInput { get; private set; }
        public InputBuffer Buffer { get; private set; }
        public FighterButton LastPressedButton { get; private set; }
        public int LastPressedFrame { get; private set; } = -1;

        private FighterButton _latchedPresses;
        private FighterButton _previousHeld;

        private void Awake()
        {
            Buffer = new InputBuffer(bufferWindowFrames);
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
            // Captura flancos de subida entre ticks de 60 Hz para no perder toques rapidos.
            ReadRawState(out _, out _, out FighterButton held, out FighterButton pressedThisRenderFrame);
            _latchedPresses |= pressedThisRenderFrame;
            _latchedPresses |= held & ~_previousHeld;
            _previousHeld = held;
        }

        public void Step(int frame)
        {
            ReadRawState(out int moveX, out int moveY, out FighterButton held, out FighterButton pressedNow);

            FighterButton pressed = _latchedPresses | pressedNow;
            _latchedPresses = FighterButton.None;

            CurrentInput = new FighterInputFrame
            {
                MoveX = moveX,
                MoveY = moveY,
                HeldButtons = held,
                PressedButtons = pressed
            };

            Buffer.Record(frame, pressed);

            if (pressed != FighterButton.None)
            {
                LastPressedButton = pressed;
                LastPressedFrame = frame;
            }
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

        private void ReadRawState(out int moveX, out int moveY, out FighterButton held, out FighterButton pressed)
        {
            moveX = 0;
            moveY = 0;
            held = FighterButton.None;
            pressed = FighterButton.None;

            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                if (playerSlot == PlayerSlot.Player1)
                {
                    ReadPlayer1Keyboard(kb, ref moveX, ref moveY, ref held, ref pressed);
                }
                else
                {
                    ReadPlayer2Keyboard(kb, ref moveX, ref moveY, ref held, ref pressed);
                }
            }

            if (allowGamepad)
            {
                Gamepad pad = GetAssignedGamepad();
                if (pad != null)
                {
                    ReadGamepad(pad, ref moveX, ref moveY, ref held, ref pressed);
                }
            }

            moveX = Mathf.Clamp(moveX, -1, 1);
            moveY = Mathf.Clamp(moveY, -1, 1);
        }

        private static void ReadPlayer1Keyboard(
            Keyboard kb,
            ref int moveX,
            ref int moveY,
            ref FighterButton held,
            ref FighterButton pressed)
        {
            // Direcciones P1: WASD
            if (kb.aKey.isPressed) moveX -= 1;
            if (kb.dKey.isPressed) moveX += 1;
            if (kb.sKey.isPressed) moveY -= 1;
            if (kb.wKey.isPressed) moveY += 1;

            // Botones P1: F (LP), G (HP), V (LK), B (HK)
            SampleKey(kb.fKey, FighterButton.LP, ref held, ref pressed);
            SampleKey(kb.gKey, FighterButton.HP, ref held, ref pressed);
            SampleKey(kb.vKey, FighterButton.LK, ref held, ref pressed);
            SampleKey(kb.bKey, FighterButton.HK, ref held, ref pressed);
        }

        private static void ReadPlayer2Keyboard(
            Keyboard kb,
            ref int moveX,
            ref int moveY,
            ref FighterButton held,
            ref FighterButton pressed)
        {
            // Direcciones P2: Flechas
            if (kb.leftArrowKey.isPressed) moveX -= 1;
            if (kb.rightArrowKey.isPressed) moveX += 1;
            if (kb.downArrowKey.isPressed) moveY -= 1;
            if (kb.upArrowKey.isPressed) moveY += 1;

            // Botones P2: Numpad 4 (LP), Numpad 5 (HP), Numpad 1 (LK), Numpad 2 (HK)
            SampleKey(kb.numpad4Key, FighterButton.LP, ref held, ref pressed);
            SampleKey(kb.numpad5Key, FighterButton.HP, ref held, ref pressed);
            SampleKey(kb.numpad1Key, FighterButton.LK, ref held, ref pressed);
            SampleKey(kb.numpad2Key, FighterButton.HK, ref held, ref pressed);
        }

        private void ReadGamepad(
            Gamepad pad,
            ref int moveX,
            ref int moveY,
            ref FighterButton held,
            ref FighterButton pressed)
        {
            Vector2 stick = pad.leftStick.ReadValue();
            if (pad.dpad.left.isPressed || stick.x < -stickDeadzone) moveX -= 1;
            if (pad.dpad.right.isPressed || stick.x > stickDeadzone) moveX += 1;
            if (pad.dpad.down.isPressed || stick.y < -stickDeadzone) moveY -= 1;
            if (pad.dpad.up.isPressed || stick.y > stickDeadzone) moveY += 1;

            // Mapeo clasico de 4 botones: Oeste=LP, Norte=HP, Sur=LK, Este=HK
            SampleKey(pad.buttonWest, FighterButton.LP, ref held, ref pressed);
            SampleKey(pad.buttonNorth, FighterButton.HP, ref held, ref pressed);
            SampleKey(pad.buttonSouth, FighterButton.LK, ref held, ref pressed);
            SampleKey(pad.buttonEast, FighterButton.HK, ref held, ref pressed);
        }

        private Gamepad GetAssignedGamepad()
        {
            var pads = Gamepad.all;
            if (pads.Count == 0)
            {
                return null;
            }

            // Con 2+ mandos: P1 usa [0], P2 usa [1].
            // Con 1 mando: se asigna a P2 para probar rapidamente 1P teclado vs 2P mando.
            if (pads.Count >= 2)
            {
                return pads[(int)playerSlot];
            }

            return playerSlot == PlayerSlot.Player2 ? pads[0] : null;
        }

        private static void SampleKey(
            UnityEngine.InputSystem.Controls.ButtonControl control,
            FighterButton button,
            ref FighterButton held,
            ref FighterButton pressed)
        {
            if (control == null)
            {
                return;
            }

            if (control.isPressed)
            {
                held |= button;
            }

            if (control.wasPressedThisFrame)
            {
                pressed |= button;
            }
        }
    }
}
