using DominicanStreet.Combat;
using DominicanStreet.Input;
using UnityEngine;

namespace DominicanStreet.Combat
{
    /// <summary>
    /// Instancia efectos del ParticlePack en el punto exacto de cada impacto o bloqueo.
    /// Escucha el evento OnHitLanded de FighterCombat sin acoplar la logica de dano a los VFX.
    /// </summary>
    public class CombatVfxSpawner : MonoBehaviour
    {
        [Header("Luchadores")]
        [SerializeField] private FighterCombat player1Combat;
        [SerializeField] private FighterCombat player2Combat;

        [Header("Prefabs de particulas (ParticlePack)")]
        [SerializeField] private GameObject lightHitVfxPrefab;
        [SerializeField] private GameObject heavyHitVfxPrefab;
        [SerializeField] private GameObject blockVfxPrefab;

        [Header("Configuracion")]
        [SerializeField, Min(0.1f)] private float effectLifetime = 1.2f;
        [SerializeField, Min(0.1f)] private float lightScale = 0.65f;
        [SerializeField, Min(0.1f)] private float heavyScale = 0.9f;
        [SerializeField, Min(0.1f)] private float blockScale = 0.5f;

        private void OnEnable()
        {
            if (player1Combat != null) player1Combat.OnHitLanded += HandleHitLanded;
            if (player2Combat != null) player2Combat.OnHitLanded += HandleHitLanded;
        }

        private void OnDisable()
        {
            if (player1Combat != null) player1Combat.OnHitLanded -= HandleHitLanded;
            if (player2Combat != null) player2Combat.OnHitLanded -= HandleHitLanded;
        }

        private void HandleHitLanded(Vector3 worldPos, MoveData move, bool blocked)
        {
            GameObject prefab;
            float scale;

            if (blocked)
            {
                prefab = blockVfxPrefab != null ? blockVfxPrefab : lightHitVfxPrefab;
                scale = blockScale;
            }
            else if (move != null && (move.button == FighterButton.HP || move.button == FighterButton.HK))
            {
                prefab = heavyHitVfxPrefab != null ? heavyHitVfxPrefab : lightHitVfxPrefab;
                scale = heavyScale;
            }
            else
            {
                prefab = lightHitVfxPrefab;
                scale = lightScale;
            }

            if (prefab == null)
            {
                return;
            }

            // Adelanta ligeramente en -Z para que las particulas se lean bien delante del cuerpo.
            Vector3 spawnPos = new Vector3(worldPos.x, worldPos.y, -0.35f);
            GameObject instance = Instantiate(prefab, spawnPos, Quaternion.identity);
            instance.transform.localScale = Vector3.one * scale;
            Destroy(instance, effectLifetime);
        }
    }
}
