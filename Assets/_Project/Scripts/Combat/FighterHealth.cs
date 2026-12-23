using System;
using UnityEngine;

namespace DominicanStreet.Combat
{
    /// <summary>
    /// Gestiona la vida de un luchador en el prototipo.
    /// </summary>
    public class FighterHealth : MonoBehaviour
    {
        [SerializeField, Min(1)] private int maxHealth = 100;

        public int MaxHealth => maxHealth;
        public int CurrentHealth { get; private set; }
        public bool IsKO => CurrentHealth <= 0;
        public float Normalized => maxHealth > 0 ? (float)CurrentHealth / maxHealth : 0f;

        public event Action<int, int> OnHealthChanged;
        public event Action OnKO;

        private void Awake()
        {
            ResetHealth();
        }

        public void ApplyDamage(int amount)
        {
            if (amount <= 0 || IsKO)
            {
                return;
            }

            CurrentHealth = Mathf.Max(0, CurrentHealth - amount);
            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);

            if (CurrentHealth == 0)
            {
                OnKO?.Invoke();
            }
        }

        public void ResetHealth()
        {
            CurrentHealth = maxHealth;
            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
        }
    }
}
