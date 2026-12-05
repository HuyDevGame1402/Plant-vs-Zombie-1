using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace PvZ.Data
{
    /// <summary>
    /// Máu riêng cho Wall-nut Bowling: số "lần đỡ". Gắn cùng GameObject với CampaignZombie.
    /// Zombie không có component này thì nut bowling bỏ qua (không đánh được).
    /// </summary>
    public sealed class ZombieBowlingHealth : MonoBehaviour
    {
        [Serializable]
        public class HitThresholdEvent
        {
            [Tooltip("Khi số lần đỡ còn lại về đúng giá trị này thì event chạy (0 = hết đỡ)")]
            public int remainingHits;
            public UnityEvent onReached = new UnityEvent();
        }

        [Header("Số lần đỡ wall-nut")]
        [SerializeField] private int maxHits = 1;

        [Header("Event theo ngưỡng (vd: Normal chỉ cần 0; zombie khác thêm 2, 1, 0...)")]
        [SerializeField] private List<HitThresholdEvent> thresholdEvents = new List<HitThresholdEvent>();

        [Header("Event mỗi lần bị trúng (tham số = số lần đỡ còn lại)")]
        [SerializeField] private UnityEvent<int> onHit = new UnityEvent<int>();

        [Header("Khi về 0")]
        [Tooltip("Tự gọi ZombieHealthRuntime.KillByHeadLoss() để đi đúng quy trình chết (Unregister, onDeath...)")]
        [SerializeField] private bool killWhenDepleted = true;

        [SerializeField] private int remainingHits;

        private ZombieHealthRuntime healthRuntime;

        public int RemainingHits => remainingHits;
        public bool CanBeHit => remainingHits > 0 && (healthRuntime == null || !healthRuntime.IsDead);

        private void Awake()
        {
            healthRuntime = GetComponent<ZombieHealthRuntime>();
            remainingHits = Mathf.Max(0, maxHits);
        }

        /// <summary>Nut bowling gọi. Trừ số lần đỡ, bắn event các ngưỡng vừa đi qua. Trả về số lần đỡ thực sự bị trừ.</summary>
        public int TakeBowlingHit(int damage)
        {
            if (!CanBeHit || damage <= 0) return 0;

            int before = remainingHits;
            int after = Mathf.Max(0, before - damage);
            remainingHits = after;

            onHit?.Invoke(after);

            // Bắn các ngưỡng vừa đi qua, từ cao xuống thấp (nut mạnh có thể nhảy qua nhiều ngưỡng)
            for (int t = before - 1; t >= after; t--)
            {
                for (int i = 0; i < thresholdEvents.Count; i++)
                {
                    if (thresholdEvents[i].remainingHits == t)
                        thresholdEvents[i].onReached?.Invoke();
                }
            }

            if (after <= 0 && killWhenDepleted && healthRuntime != null)
                healthRuntime.KillByHeadLoss();

            return before - after;
        }
    }
}