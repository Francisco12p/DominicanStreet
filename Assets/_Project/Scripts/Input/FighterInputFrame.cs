using System;

namespace DominicanStreet.Input
{
    /// <summary>
    /// Los 4 botones base de ataque definidos en la guia de dominicanstreet.
    /// </summary>
    [Flags]
    public enum FighterButton : byte
    {
        None = 0,
        LP = 1 << 0, // Puno debil
        HP = 1 << 1, // Puno fuerte
        LK = 1 << 2, // Patada debil
        HK = 1 << 3  // Patada fuerte
    }

    /// <summary>
    /// Estado de entrada de un jugador para un unico cuadro de simulacion (60 Hz).
    /// </summary>
    [Serializable]
    public struct FighterInputFrame
    {
        public int MoveX; // -1 izquierda, 0 neutral, 1 derecha
        public int MoveY; // -1 abajo, 0 neutral, 1 arriba
        public FighterButton HeldButtons;
        public FighterButton PressedButtons;

        public bool IsHeld(FighterButton button) => (HeldButtons & button) == button;
        public bool WasPressed(FighterButton button) => (PressedButtons & button) == button;

        public static FighterInputFrame Empty => default;
    }
}
