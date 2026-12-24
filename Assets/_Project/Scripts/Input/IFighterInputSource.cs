using DominicanStreet.Core;

namespace DominicanStreet.Input
{
    /// <summary>
    /// Fuente abstracta de entradas para un luchador (puede ser humano local o bot IA).
    /// </summary>
    public interface IFighterInputSource
    {
        PlayerSlot Slot { get; }
        FighterInputFrame CurrentInput { get; }
        InputBuffer Buffer { get; }
        void AssignClock(SimulationClock clock);
    }
}
