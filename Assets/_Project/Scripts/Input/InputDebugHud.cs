using DominicanStreet.Core;
using UnityEngine;

namespace DominicanStreet.Input
{
    /// <summary>
    /// HUD temporal de depuracion para verificar el reloj de 60 Hz y los controles de P1/P2.
    /// Solo para pruebas de la Tarea 2.
    /// </summary>
    public class InputDebugHud : MonoBehaviour
    {
        [SerializeField] private SimulationClock simulationClock;
        [SerializeField] private LocalPlayerInputProvider player1;
        [SerializeField] private LocalPlayerInputProvider player2;

        private GUIStyle _boxStyle;
        private GUIStyle _labelStyle;
        private float _fpsTimer;
        private int _fpsFrames;
        private int _currentFps;

        private void Update()
        {
            _fpsFrames++;
            _fpsTimer += Time.unscaledDeltaTime;
            if (_fpsTimer >= 0.5f)
            {
                _currentFps = Mathf.RoundToInt(_fpsFrames / _fpsTimer);
                _fpsFrames = 0;
                _fpsTimer = 0f;
            }
        }

        private void EnsureStyles()
        {
            if (_boxStyle != null)
            {
                return;
            }

            _boxStyle = new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.UpperLeft,
                fontSize = 14,
                padding = new RectOffset(10, 10, 8, 8)
            };

            _labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 13
            };
        }

        private void OnGUI()
        {
            EnsureStyles();

            int frame = simulationClock != null ? simulationClock.CurrentFrame : -1;
            int sps = simulationClock != null ? simulationClock.StepsLastSecond : 0;

            GUI.Box(new Rect(16, 16, 360, 210), "DominicanStreet — Debug Tarea 2", _boxStyle);

            float y = 46f;
            GUI.Label(new Rect(28, y, 336, 22), $"Frame: {frame}   |   Steps/s: {sps}/60   |   FPS: {_currentFps}", _labelStyle);
            y += 28f;

            DrawPlayerBlock("P1 (WASD + F/G/V/B)", player1, frame, ref y);
            y += 10f;
            DrawPlayerBlock("P2 (Flechas + Num 4/5/1/2)", player2, frame, ref y);
        }

        private void DrawPlayerBlock(string title, LocalPlayerInputProvider provider, int frame, ref float y)
        {
            GUI.Label(new Rect(28, y, 336, 20), title, _labelStyle);
            y += 18f;

            if (provider == null)
            {
                GUI.Label(new Rect(28, y, 336, 20), "  (sin asignar)", _labelStyle);
                y += 22f;
                return;
            }

            FighterInputFrame input = provider.CurrentInput;
            FighterButton buffered = provider.Buffer != null ? provider.Buffer.GetActiveButtons(frame) : FighterButton.None;

            GUI.Label(new Rect(28, y, 336, 20), $"  Dir: ({input.MoveX}, {input.MoveY})  |  Held: {input.HeldButtons}", _labelStyle);
            y += 18f;
            GUI.Label(new Rect(28, y, 336, 20), $"  Buffer: {buffered}  |  Ultimo: {provider.LastPressedButton} @{provider.LastPressedFrame}", _labelStyle);
            y += 20f;
        }
    }
}
