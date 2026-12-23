using UnityEngine;

namespace DominicanStreet.Fighter
{
    /// <summary>
    /// Controla la representacion visual temporal (capsula 3D) segun el estado del FighterMotor.
    /// Mantiene los pies en y = 0 al agacharse y rota limpiamente en Y al cambiar de lado
    /// (sin usar escala negativa, como recomienda la guia).
    /// </summary>
    public class FighterVisualPlaceholder : MonoBehaviour
    {
        [SerializeField] private FighterMotor motor;
        [SerializeField] private Transform visualRoot;
        [SerializeField, Min(0.1f)] private float referenceCapsuleHeight = 2.0f;

        private void LateUpdate()
        {
            if (motor == null || visualRoot == null || motor.Stats == null)
            {
                return;
            }

            float targetHeight = motor.CurrentHeight;
            float scaleY = targetHeight / referenceCapsuleHeight;

            Vector3 scale = visualRoot.localScale;
            scale.y = scaleY;
            visualRoot.localScale = scale;

            // El pivote de una capsula primitiva de Unity esta en el centro, por eso se eleva la mitad de la altura.
            visualRoot.localPosition = new Vector3(0f, targetHeight * 0.5f, 0f);

            // Facing +1 = mirando hacia +X (Y = 0), Facing -1 = mirando hacia -X (Y = 180).
            float targetYaw = motor.Facing >= 0 ? 0f : 180f;
            visualRoot.localRotation = Quaternion.Euler(0f, targetYaw, 0f);
        }
    }
}
