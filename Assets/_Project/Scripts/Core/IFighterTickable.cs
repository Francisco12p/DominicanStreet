namespace DominicanStreet.Core
{
    /// <summary>
    /// Interfaz para cualquier sistema de juego que avance con el reloj fijo de 60 pasos/segundo.
    /// </summary>
    public interface IFighterTickable
    {
        void Step(int frame);
    }
}
