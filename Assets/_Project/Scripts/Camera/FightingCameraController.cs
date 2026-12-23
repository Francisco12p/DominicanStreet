using DominicanStreet.Fighter;
using UnityEngine;

namespace DominicanStreet.CameraSystem
{
    /// <summary>
    /// Controla una camara lateral 2.5D que encuadra siempre a ambos luchadores.
    /// Se coloca en el GameObject de CinemachineCamera (o directamente en Main Camera).
    /// No depende de Unity.Cinemachine por codigo para compilar aunque el paquete aun no este instalado,
    /// y sigue permitiendo usar CinemachineBrain, transiciones e impulsos (camera shake).
    /// </summary>
    public class FightingCameraController : MonoBehaviour
    {
        [Header("Objetivos")]
        [SerializeField] private FighterMotor player1;
        [SerializeField] private FighterMotor player2;

        [Header("Distancia / Zoom (eje Z)")]
        [SerializeField, Min(2f)] private float minDistance = 8.0f;
        [SerializeField, Min(2f)] private float maxDistance = 14.5f;
        [SerializeField, Min(0f)] private float minSeparation = 2.0f;
        [SerializeField, Min(0.1f)] private float maxSeparation = 12.0f;

        [Header("Altura y encuadre")]
        [SerializeField] private float baseHeight = 2.3f;
        [SerializeField, Range(0f, 1f)] private float jumpHeightInfluence = 0.35f;
        [SerializeField, Min(0f)] private float maxHeightOffset = 2.0f;
        [SerializeField] private float lookAtHeight = 1.2f;
        [SerializeField] private float stageZ;

        [Header("Limites laterales")]
        [SerializeField] private bool clampToMaxX = true;
        [SerializeField, Min(0f)] private float maxCameraX = 4.5f;

        [Header("Suavizado")]
        [SerializeField, Min(0.1f)] private float smoothSpeed = 8.0f;
        [SerializeField] private bool snapOnStart = true;

        private void Start()
        {
            if (snapOnStart)
            {
                SnapToTargets();
            }
        }

        private void LateUpdate()
        {
            if (!TryComputeTargetPose(out Vector3 targetPos, out Quaternion targetRot))
            {
                return;
            }

            // Suavizado independiente del framerate.
            float t = 1f - Mathf.Exp(-smoothSpeed * Time.deltaTime);
            transform.position = Vector3.Lerp(transform.position, targetPos, t);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, t);
        }

        /// <summary>
        /// Coloca la camara al instante sobre el encuadre objetivo (util al iniciar o reiniciar rondas).
        /// </summary>
        public void SnapToTargets()
        {
            if (!TryComputeTargetPose(out Vector3 targetPos, out Quaternion targetRot))
            {
                return;
            }

            transform.position = targetPos;
            transform.rotation = targetRot;
        }

        private bool TryComputeTargetPose(out Vector3 targetPos, out Quaternion targetRot)
        {
            if (player1 == null || player2 == null)
            {
                targetPos = transform.position;
                targetRot = transform.rotation;
                return false;
            }

            float p1x = player1.PosX;
            float p2x = player2.PosX;
            float midX = (p1x + p2x) * 0.5f;

            if (clampToMaxX)
            {
                midX = Mathf.Clamp(midX, -maxCameraX, maxCameraX);
            }

            float separation = Mathf.Abs(p1x - p2x);
            float zoomT = Mathf.InverseLerp(minSeparation, maxSeparation, separation);
            float distance = Mathf.Lerp(minDistance, maxDistance, zoomT);

            // Seguimiento suave en altura cuando uno o ambos saltan.
            float avgY = (player1.PosY + player2.PosY) * 0.5f;
            float heightOffset = Mathf.Clamp(avgY * jumpHeightInfluence, 0f, maxHeightOffset);
            float camY = baseHeight + heightOffset;

            targetPos = new Vector3(midX, camY, stageZ - distance);

            Vector3 lookTarget = new Vector3(midX, lookAtHeight + heightOffset * 0.5f, stageZ);
            targetRot = Quaternion.LookRotation(lookTarget - targetPos, Vector3.up);
            return true;
        }

        private void OnDrawGizmosSelected()
        {
            if (clampToMaxX)
            {
                Gizmos.color = Color.magenta;
                Vector3 left = new Vector3(-maxCameraX, baseHeight, stageZ - minDistance);
                Vector3 right = new Vector3(maxCameraX, baseHeight, stageZ - minDistance);
                Gizmos.DrawLine(left, right);
                Gizmos.DrawWireSphere(left, 0.2f);
                Gizmos.DrawWireSphere(right, 0.2f);
            }
        }
    }
}
