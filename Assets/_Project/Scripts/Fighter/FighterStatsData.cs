using UnityEngine;

namespace DominicanStreet.Fighter
{
    /// <summary>
    /// Parametros de movimiento y dimensiones base de un luchador.
    /// Permite ajustar la sensacion de cada personaje (ej. Dona Chancleta vs El Motoconchista) sin tocar codigo.
    /// </summary>
    [CreateAssetMenu(fileName = "FighterStatsData", menuName = "DominicanStreet/Fighter Stats Data")]
    public class FighterStatsData : ScriptableObject
    {
        [Header("Movimiento horizontal")]
        [Min(0f)] public float walkForwardSpeed = 4.6f;
        [Min(0f)] public float walkBackwardSpeed = 3.5f;

        [Header("Salto y gravedad (60 Hz)")]
        [Min(0f)] public float jumpVelocity = 11.5f;
        [Min(0f)] public float jumpHorizontalSpeed = 4.2f;
        [Min(0f)] public float gravity = 32f;

        [Header("Dimensiones y escenario")]
        [Min(0.1f)] public float pushboxHalfWidth = 0.45f;
        [Min(0.5f)] public float standHeight = 2.0f;
        [Min(0.5f)] public float crouchHeight = 1.15f;
        [Min(2f)] public float stageHalfWidth = 7.5f;
    }
}
