using UnityEngine;

namespace DominicanStreet.Combat
{
    /// <summary>
    /// Caja rectangular propia (AABB) en el plano 2.5D (X/Y).
    /// Se usa para hitboxes y hurtboxes sin depender de Rigidbody ni de colisiones de PhysX.
    /// </summary>
    public readonly struct CombatBox2D
    {
        public readonly Vector2 Center;
        public readonly Vector2 Size;

        public float MinX => Center.x - Size.x * 0.5f;
        public float MaxX => Center.x + Size.x * 0.5f;
        public float MinY => Center.y - Size.y * 0.5f;
        public float MaxY => Center.y + Size.y * 0.5f;

        public CombatBox2D(Vector2 center, Vector2 size)
        {
            Center = center;
            Size = size;
        }

        public bool Overlaps(CombatBox2D other)
        {
            return MinX <= other.MaxX &&
                   MaxX >= other.MinX &&
                   MinY <= other.MaxY &&
                   MaxY >= other.MinY;
        }
    }
}
