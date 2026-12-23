using System;

namespace DominicanStreet.Input
{
    /// <summary>
    /// Buffer circular de botones pulsados durante una ventana de N cuadros (por defecto 8 a 60 Hz).
    /// Permite que un golpe pulsado unos cuadros antes del fin de una animacion salga al primer cuadro libre.
    /// </summary>
    [Serializable]
    public class InputBuffer
    {
        private struct Entry
        {
            public int Frame;
            public FighterButton UnconsumedButtons;
        }

        private readonly Entry[] _entries;
        private readonly int _windowFrames;
        private int _writeIndex;

        public int WindowFrames => _windowFrames;

        public InputBuffer(int windowFrames = 8)
        {
            _windowFrames = windowFrames < 1 ? 1 : windowFrames;
            _entries = new Entry[_windowFrames];
            Clear();
        }

        public void Record(int frame, FighterButton pressedButtons)
        {
            _entries[_writeIndex] = new Entry
            {
                Frame = frame,
                UnconsumedButtons = pressedButtons
            };
            _writeIndex = (_writeIndex + 1) % _entries.Length;
        }

        public bool HasBuffered(FighterButton button, int currentFrame)
        {
            if (button == FighterButton.None)
            {
                return false;
            }

            for (int i = 0; i < _entries.Length; i++)
            {
                Entry e = _entries[i];
                if (e.Frame <= 0 || currentFrame - e.Frame >= _windowFrames)
                {
                    continue;
                }

                if ((e.UnconsumedButtons & button) == button)
                {
                    return true;
                }
            }

            return false;
        }

        public bool TryConsume(FighterButton button, int currentFrame)
        {
            if (button == FighterButton.None)
            {
                return false;
            }

            for (int i = 0; i < _entries.Length; i++)
            {
                Entry e = _entries[i];
                if (e.Frame <= 0 || currentFrame - e.Frame >= _windowFrames)
                {
                    continue;
                }

                if ((e.UnconsumedButtons & button) == button)
                {
                    _entries[i].UnconsumedButtons &= ~button;
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Devuelve la mascara combinada de botones activos dentro de la ventana actual (util para depuracion).
        /// </summary>
        public FighterButton GetActiveButtons(int currentFrame)
        {
            FighterButton mask = FighterButton.None;
            for (int i = 0; i < _entries.Length; i++)
            {
                Entry e = _entries[i];
                if (e.Frame <= 0 || currentFrame - e.Frame >= _windowFrames)
                {
                    continue;
                }

                mask |= e.UnconsumedButtons;
            }

            return mask;
        }

        public void Clear()
        {
            for (int i = 0; i < _entries.Length; i++)
            {
                _entries[i] = new Entry { Frame = -1, UnconsumedButtons = FighterButton.None };
            }

            _writeIndex = 0;
        }
    }
}
