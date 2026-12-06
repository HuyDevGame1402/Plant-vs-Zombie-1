using System;
using System.Collections.Generic;
using UnityEngine;

namespace PVZ.Conveyor
{
    public enum Adventure { Day = 0, Night = 1, Pool = 2, Fog = 3, Roof = 4 }

    // Luật chỉnh trọng số động (rút từ source gốc)
    public enum WeightRule
    {
        None,
        LinearDecayByCount,   // trọng số giảm tuyến tính về 1 khi số cây loại này (board + băng chuyền) tăng tới ruleParam (kiểu LilyPad/FlowerPot)
        BlockWhenCapReached   // trọng số = 0 khi đã đủ số lượng tối đa theo context (kiểu GraveBuster)
    }

    [Serializable]
    public class ConveyorCandidate
    {
        public BossPlantData plant;
        [Min(0)] public int baseWeight = 10;
        public WeightRule rule = WeightRule.None;
        public int ruleParam = 18;

        [Header("Theo zombie dồn cụm (0 = thưa, 1 = dồn cụm)")]
        [Tooltip("Hệ số nhân trọng số khi zombie THƯA. VD cây nổ: 0.3 | cây thường: 1.3")]
        public float sparseMultiplier = 1f;
        [Tooltip("Hệ số nhân trọng số khi zombie DỒN CỤM. VD cây nổ: 3 | cây thường: 0.7")]
        public float denseMultiplier = 1f;

        [Header("Công bằng")]
        [Tooltip("Số lần ra cây KHÁC tối thiểu giữa 2 lần ra cây này. 0 = tắt. VD cây nổ: 2")]
        [Min(0)] public int minGap = 0;
        [Tooltip("Sau chừng này lần ra cây khác mà chưa thấy cây này thì BẮT BUỘC ra. 0 = tắt. VD cây nổ: 10")]
        [Min(0)] public int maxDrySpell = 0;
    }

    [Serializable]
    public class IntervalTier
    {
        public int bankCountAbove;   // áp dụng khi số cây trên băng chuyền > giá trị này
        public int baseTicks;        // 1 tick = 10ms (100 tick = 1s)
    }

    [Serializable]
    public class ConveyorSettings
    {
        public int bankCapacity = 10;
        public int initialCountdownTicks = 200;
        public float intervalMultiplier = 1f;
        [Range(0f, 0.5f)] public float jitterPercent = 0.15f; // thời gian KHÔNG cố định: dao động ±15%
        // Mặc định theo source: >8:1000, >6:500, >4:425, còn lại 400
        public List<IntervalTier> tiers = new List<IntervalTier>
        {
            new IntervalTier{ bankCountAbove = 8, baseTicks = 1000 },
            new IntervalTier{ bankCountAbove = 6, baseTicks = 500 },
            new IntervalTier{ bankCountAbove = 4, baseTicks = 425 },
            new IntervalTier{ bankCountAbove = -1, baseTicks = 400 },
        };
        // Chống lặp (source): >=4 -> 1, >=3 -> 5, trùng cây vừa ra -> /2
        public int heavyCount = 4;
        public int mediumCount = 3;
        public int mediumWeight = 5;
    }

    [Serializable]
    public class BossLevelEntry
    {
        public string label;
        public Adventure adventure;
        [Range(1, 10)] public int levelInAdventure = 5;   // 5 hoặc 10
        public int absoluteLevel;                         // (adventure*10 + levelInAdventure)

        [Tooltip("Cây có sẵn trên băng chuyền ngay từ đầu (theo thứ tự)")]
        public List<BossPlantData> initialPlants = new List<BossPlantData>();
        [Tooltip("Danh sách cây có thể xuất hiện + trọng số")]
        public List<ConveyorCandidate> candidates = new List<ConveyorCandidate>();
        public ConveyorSettings settings = new ConveyorSettings();
    }

    [CreateAssetMenu(menuName = "PVZ/Boss Level Database", fileName = "BossLevelDatabase")]
    public class BossLevelDatabase : ScriptableObject
    {
        public List<BossLevelEntry> levels = new List<BossLevelEntry>();

        // Tự tạo sẵn 10 entry khi tạo asset
        private void Reset() => BuildSkeleton();

        [ContextMenu("Build 10 entries skeleton")]
        public void BuildSkeleton()
        {
            levels.Clear();
            foreach (Adventure a in Enum.GetValues(typeof(Adventure)))
                foreach (int lv in new[] { 5, 10 })
                    levels.Add(new BossLevelEntry
                    {
                        adventure = a,
                        levelInAdventure = lv,
                        absoluteLevel = (int)a * 10 + lv,
                        label = $"{a} {lv}"
                    });
        }

        private void OnValidate()
        {
            foreach (var e in levels)
            {
                e.absoluteLevel = (int)e.adventure * 10 + e.levelInAdventure;
                e.label = $"{e.adventure} {e.levelInAdventure} (Lv {e.absoluteLevel})";
            }
        }

        public BossLevelEntry Get(Adventure a, int levelInAdventure) =>
            levels.Find(e => e.adventure == a && e.levelInAdventure == levelInAdventure);

        public BossLevelEntry GetByAbsolute(int absoluteLevel) =>
            levels.Find(e => e.absoluteLevel == absoluteLevel);
    }
}