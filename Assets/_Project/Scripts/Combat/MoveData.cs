using DominicanStreet.Input;
using UnityEngine;

namespace DominicanStreet.Combat
{
    public enum HitHeight
    {
        High,
        Mid,
        Low
    }

    /// <summary>
    /// Datos de un golpe almacenados en un ScriptableObject para balancear sin tocar codigo.
    /// </summary>
    [CreateAssetMenu(fileName = "MoveData", menuName = "DominicanStreet/Move Data")]
    public class MoveData : ScriptableObject
    {
        [Header("Identificacion")]
        public string moveName = "Jab (LP)";
        public FighterButton button = FighterButton.LP;
        public HitHeight hitHeight = HitHeight.High;

        [Header("Cuadros a 60 Hz")]
        [Min(1)] public int startupFrames = 5;
        [Min(1)] public int activeFrames = 3;
        [Min(1)] public int recoveryFrames = 8;

        [Header("Dano")]
        [Min(0)] public int damage = 8;
        [Min(0)] public int chipDamage = 1;

        [Header("Hitbox local (+X es hacia adelante)")]
        public Vector2 hitboxOffset = new Vector2(0.95f, 1.35f);
        public Vector2 hitboxSize = new Vector2(1.1f, 0.55f);

        [Header("Impacto y bloqueo")]
        [Min(0)] public int hitstopFrames = 5;
        [Min(0)] public int hitstunFrames = 14;
        [Min(0)] public int blockstunFrames = 10;
        [Min(0f)] public float pushbackOnHit = 0.55f;
        [Min(0f)] public float pushbackOnBlock = 0.45f;

        [Header("Cadenas de combo (solo al conectar)")]
        public MoveData[] cancelInto;
        public bool allowCancelOnBlock = true;

        public int TotalFrames => startupFrames + activeFrames + recoveryFrames;
    }
}
