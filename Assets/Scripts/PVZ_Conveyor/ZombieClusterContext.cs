using System.Collections.Generic;
using UnityEngine;

namespace PVZ.Conveyor
{
    // Đọc zombie từ CampaignZombieBoardRegistry, tính mức "dồn cụm" 0..1 cho thuật toán băng chuyền.
    // Ý tưởng: cây nổ (3x3) chỉ đáng giá khi nhiều zombie nằm gần nhau TRẢI QUA >= 2 hàng.
    // Zombie xếp thành 1 hàng dọc 1 lane thì nut lăn thường ăn trọn hàng nên không tính là cụm.
    public class ZombieClusterContext : MonoBehaviour, IConveyorContext
    {
        [Header("Vùng nổ")]
        [SerializeField, Min(1)] private int laneCount = 5;
        [Tooltip("Nửa bề rộng vùng nổ theo trục X (world units). Chỉnh theo kích thước ô cỏ của bạn.")]
        [SerializeField, Min(0.1f)] private float blastRadiusX = 1.5f;

        [Header("Quy đổi sang 0..1")]
        [Tooltip("Số zombie trong vùng nổ ứng với intensity = 0")]
        [SerializeField] private float sparseCount = 1f;
        [Tooltip("Số zombie trong vùng nổ ứng với intensity = 1")]
        [SerializeField] private float denseCount = 4f;
        [Tooltip("Cụm chỉ nằm trong 1 hàng thì điểm nhân hệ số này")]
        [SerializeField, Range(0f, 1f)] private float singleLaneFactor = 0.5f;

        [Header("Làm mượt")]
        [SerializeField, Min(0.05f)] private float sampleInterval = 0.25f;
        [Tooltip("Tốc độ intensity đổi mỗi giây (tránh nhấp nháy)")]
        [SerializeField, Min(0.05f)] private float smoothSpeed = 1.5f;

        [SerializeField] private bool debugLog;

        public float Intensity { get; private set; }

        private float _target, _timer;
        private List<float>[] _xs;

        private void Awake()
        {
            _xs = new List<float>[laneCount];
            for (int i = 0; i < laneCount; i++) _xs[i] = new List<float>(16);
        }

        private void Update()
        {
            _timer += Time.deltaTime; // timeScale = 0 khi pause -> tự dừng
            if (_timer >= sampleInterval)
            {
                _timer = 0f;
                _target = Evaluate();
                if (debugLog) Debug.Log($"[Cluster] target={_target:F2} smooth={Intensity:F2}");
            }
            Intensity = Mathf.MoveTowards(Intensity, _target, smoothSpeed * Time.deltaTime);
        }

        private float Evaluate()
        {
            var reg = CampaignZombieBoardRegistry.Instance;
            if (reg == null) return 0f;

            // Lưu ý: tắt logLaneDetails trong Registry, nếu không sẽ spam log mỗi lần lấy.
            for (int l = 0; l < laneCount; l++)
            {
                _xs[l].Clear();
                var list = reg.GetZombiesInLane(l);
                for (int i = 0; i < list.Count; i++)
                {
                    var go = list[i];
                    if (go != null && go.activeInHierarchy) _xs[l].Add(go.transform.position.x);
                }
            }

            float best = 0f;
            for (int center = 0; center < laneCount; center++)
            {
                int lo = Mathf.Max(0, center - 1), hi = Mathf.Min(laneCount - 1, center + 1);
                for (int lane = lo; lane <= hi; lane++)
                {
                    foreach (float cx in _xs[lane]) // thử đặt tâm nổ tại từng zombie
                    {
                        int count = 0, lanesHit = 0;
                        for (int l = lo; l <= hi; l++)
                        {
                            int inLane = 0;
                            var xs = _xs[l];
                            for (int k = 0; k < xs.Count; k++)
                                if (Mathf.Abs(xs[k] - cx) <= blastRadiusX) inLane++;
                            count += inLane;
                            if (inLane > 0) lanesHit++;
                        }
                        float score = lanesHit >= 2 ? count : count * singleLaneFactor;
                        if (score > best) best = score;
                    }
                }
            }
            return Mathf.Clamp01(Mathf.InverseLerp(sparseCount, denseCount, best));
        }

        // ===== IConveyorContext =====
        public float GetClusterIntensity() => Intensity;
        public int CountOnBoard(BossPlantData plant) => 0;        // Day 5 chưa cần
        public int GetCap(BossPlantData plant) => int.MaxValue;
    }
}