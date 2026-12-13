using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Events;

namespace PvZ.Data
{
    /// <summary>
    /// Runtime health handler for one zombie instance. Put this component on the zombie GameObject
    /// and assign its ZombieStatsAsset. Damage is routed through armor first, then body health.
    /// </summary>
    public sealed class ZombieHealthRuntime : MonoBehaviour
    {
        [Header("Zombie data")]
        [SerializeField] private ZombieStatsAsset stats;

        [Header("Armor events: argument is armor array index")]
        [SerializeField] private UnityEvent<int> onArmorFirstDamageStage = new UnityEvent<int>();
        [SerializeField] private UnityEvent<int> onArmorSecondDamageStage = new UnityEvent<int>();
        [SerializeField] private UnityEvent<int> onArmorBroken = new UnityEvent<int>();

        [Header("Body events")]
        [SerializeField] private UnityEvent onArmDropped = new UnityEvent();
        [SerializeField] private UnityEvent onHeadDropped = new UnityEvent();
        [SerializeField] private UnityEvent onDeath = new UnityEvent();

        [SerializeField] private UnityEvent onDeathIsBomb = new UnityEvent();
        [SerializeField] private UnityEvent onDeathIsPotatoMine = new UnityEvent();

        [Header("Debug")]
        [SerializeField] private bool debugDamageKey = false;

        [SerializeField] private int currentBodyHealth;
        [SerializeField] private int[] currentArmorHealth = Array.Empty<int>();

        private bool armDropped;
        private bool headDropped;
        private bool dead;
        private bool[] armorStage1Triggered = Array.Empty<bool>();
        private bool[] armorStage2Triggered = Array.Empty<bool>();
        private bool[] armorBrokenTriggered = Array.Empty<bool>();
        private CampaignZombie campaignZombie;

        public ZombieStatsAsset Stats => stats;
        public int CurrentBodyHealth => currentBodyHealth;
        public int MaxBodyHealth => stats != null ? stats.bodyHealth : 0;
        public bool IsDead => dead;
        public int ArmorCount => currentArmorHealth.Length;

        [SerializeField] private int countAttackAfterEmptyHealth = 2;

        private void Awake() => Initialize();

        /// <summary>Sets this instance back to the health values stored in its stats asset.</summary>
        public void Initialize()
        {
            campaignZombie = GetComponent<CampaignZombie>();

            if (stats == null && campaignZombie != null)
                stats = campaignZombie.ZombieDatabase;

            if (stats == null)
            {
                Debug.LogError("ZombieHealthRuntime: chưa gán ZombieStatsAsset (trên component này hoặc trên CampaignZombie).", this);
                return;
            }

            currentBodyHealth = Mathf.Max(0, stats.bodyHealth);
            int count = stats.armor != null ? stats.armor.Length : 0;
            currentArmorHealth = new int[count];
            armorStage1Triggered = new bool[count];
            armorStage2Triggered = new bool[count];
            armorBrokenTriggered = new bool[count];

            for (int i = 0; i < count; i++)
                currentArmorHealth[i] = Mathf.Max(0, stats.armor[i] != null ? stats.armor[i].health : 0);

            armDropped = false;
            headDropped = false;
            dead = currentBodyHealth <= 0;
        }

        private void Update()
        {
            if (debugDamageKey && Input.GetKeyDown(KeyCode.L))
            {
                ApplyDamage(20);
                Debug.Log($"Zombie HP: {currentBodyHealth}/{MaxBodyHealth}");
            }
        }

        /// <summary>
        /// Tổng "máu đe doạ" dùng cho cơ chế rút ngắn countdown giữa các wave
        /// (Board::TotalZombiesHealthInWave): body + giáp; giáp dạng shield (Newspaper, ScreenDoor) tính 20%.
        /// </summary>
        public float GetThreatHealth()
        {
            if (dead)
                return 0f;

            bool shieldLike = campaignZombie != null &&
                (campaignZombie.ZombieType == ZombieType.ScreenDoor ||
                 campaignZombie.ZombieType == ZombieType.Newspaper);

            float total = currentBodyHealth;
            for (int i = 0; i < currentArmorHealth.Length; i++)
                total += shieldLike ? currentArmorHealth[i] * 0.2f : currentArmorHealth[i];

            return total;
        }

        /// <summary>
        /// Applies non-negative damage. Returns the amount that reached body health.
        /// Armor absorbs damage in array order; any overflow continues into the body in this hit.
        /// </summary>
        public int ApplyDamage(int damage, bool isBomb = false, bool isPotatoMine = false, bool isDestroy = false)
        {
            Debug.LogWarning("Damagge Zombie");
            if(currentBodyHealth <= 0 && countAttackAfterEmptyHealth > 0 && isBomb == false)
            {
                countAttackAfterEmptyHealth--;
                if(countAttackAfterEmptyHealth == 0)
                {
                    FinishDeath();
                }
            }

            if (stats == null || dead || damage <= 0) return 0;

            int remainingDamage = damage;
            for (int i = 0; i < currentArmorHealth.Length && remainingDamage > 0; i++)
            {
                if (currentArmorHealth[i] <= 0) continue;

                int armorBefore = currentArmorHealth[i];
                int absorbed = Mathf.Min(armorBefore, remainingDamage);
                currentArmorHealth[i] -= absorbed;
                remainingDamage -= absorbed;
                CheckArmorTransitions(i, armorBefore, currentArmorHealth[i]);
            }

            int bodyDamage = Mathf.Min(currentBodyHealth, remainingDamage);
            int bodyBefore = currentBodyHealth;
            currentBodyHealth -= bodyDamage;
            CheckBodyTransitions(bodyBefore, currentBodyHealth, isBomb);

            if (currentBodyHealth <= 0 && !dead && isBomb && isPotatoMine == false)
            {
                FinishDeath();
                onDeathIsBomb?.Invoke();
            }
            else if(currentBodyHealth <= 0 && !dead && isBomb && isPotatoMine == true)
            {
                FinishDeath();
                onDeathIsPotatoMine?.Invoke();
            }
            else if (isDestroy)
            {
                FinishDeath();
                onDeathIsPotatoMine?.Invoke();
            }

            return bodyDamage;
        }

        public void DesTroyZombie()
        {
            Destroy(gameObject);
        }

        /// <summary>
        /// Giết zombie do mất đầu (cửa tử) dù máu vẫn còn.
        /// Đi qua đúng quy trình chết: Unregister, onDeath, tắt collider.
        /// </summary>
        public void KillByHeadLoss()
        {
            if (stats == null || dead) return;

            currentBodyHealth = 0;
            FinishDeath();
        }

        private void FinishDeath()
        {
            if (dead) return;

            if (campaignZombie != null)
                campaignZombie.NotifyDeath();   // <-- đổi từ Unregister() sang NotifyDeath()

            currentBodyHealth = 0;
            dead = true;
            onDeath?.Invoke();
            DisableCollider2D();
        }

        private void DisableCollider2D()
        {
            if (TryGetComponent(out Collider2D ownCollider))
                ownCollider.enabled = false;

            for (int i = 0; i < transform.childCount; i++)
            {
                if (transform.GetChild(i).TryGetComponent(out Collider2D collider))
                {
                    collider.enabled = false;
                }
            }
        }

        /// <summary>Returns current health for the armor slot at the given index.</summary>
        public int GetArmorHealth(int armorIndex)
        {
            if (armorIndex < 0 || armorIndex >= currentArmorHealth.Length) return 0;
            return currentArmorHealth[armorIndex];
        }

        private void CheckArmorTransitions(int index, int before, int after)
        {
            ZombieArmor armor = stats.armor[index];
            if (armor == null || armor.health <= 0) return;

            float beforeRatio = (float)before / armor.health;
            float afterRatio = (float)after / armor.health;

            if (!armorStage1Triggered[index] && beforeRatio >= armor.firstDamageStageHealthRatio && afterRatio < armor.firstDamageStageHealthRatio)
            {
                armorStage1Triggered[index] = true;
                onArmorFirstDamageStage?.Invoke(index);
            }

            if (!armorStage2Triggered[index] && beforeRatio >= armor.secondDamageStageHealthRatio && afterRatio < armor.secondDamageStageHealthRatio)
            {
                armorStage2Triggered[index] = true;
                onArmorSecondDamageStage?.Invoke(index);
            }

            if (after <= 0 && !armorBrokenTriggered[index])
            {
                armorBrokenTriggered[index] = true;
                onArmorBroken?.Invoke(index);
            }
        }

        private void CheckBodyTransitions(int before, int after, bool isBomb)
        {
            if (stats.bodyHealth <= 0 || after >= before || isBomb) return;
            float beforeRatio = (float)before / stats.bodyHealth;
            float afterRatio = (float)after / stats.bodyHealth;

            if (stats.canLoseBodyParts && !armDropped &&
                beforeRatio >= stats.armDropHealthRatio && afterRatio < stats.armDropHealthRatio)
            {
                armDropped = true;
                onArmDropped?.Invoke();
            }

            // Head-drop animation/state is a separate event from HP reaching zero.
            // The death event fires only when body health actually reaches zero.
            if (stats.canLoseBodyParts && !headDropped &&
                beforeRatio >= stats.headDropHealthRatio && afterRatio <= stats.headDropHealthRatio)
            {
                headDropped = true;
                onHeadDropped?.Invoke();
            }
        }

        public bool HasHead()
        {
            return currentBodyHealth > stats.bodyHealth * stats.headDropHealthRatio;
        }
    }
}