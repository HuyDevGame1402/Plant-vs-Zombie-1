using System;
using System.Collections.Generic;
using UnityEngine;

namespace PVZ.Conveyor
{
    // Gắn vào 1 GameObject trong scene. Gọi Begin() khi vào màn.
    public class ConveyorSystem : MonoBehaviour
    {
        public const float TickSeconds = 0.01f; // 10ms như source gốc (100 tick/s)

        public BossLevelDatabase database;
        [Tooltip("Kéo ZombieClusterContext vào đây (tuỳ chọn)")]
        [SerializeField] private ZombieClusterContext clusterContext;
        public Adventure testAdventure = Adventure.Day;
        public int testLevel = 5;

        [Header("Test nhanh (tắt khi đã gọi TryBegin từ code level)")]
        [SerializeField] private bool autoStartOnPlay = true;
        [Tooltip("Số level TUYỆT ĐỐI: 5, 10, 15, ... 50")]
        [SerializeField] private int autoStartAbsoluteLevel = 5;

        public event Action<BossPlantData, int> OnPlantAdded;   // (plant, index)
        public event Action<BossPlantData, int> OnPlantRemoved; // (plant, index)

        public IReadOnlyList<BossPlantData> Bank => _bank;
        public bool Running { get; private set; }

        private readonly List<BossPlantData> _bank = new List<BossPlantData>();
        private readonly Dictionary<BossPlantData, int> _picksSince = new Dictionary<BossPlantData, int>();
        private BossLevelEntry _level;
        private IConveyorContext _ctx = new NullConveyorContext();
        private System.Random _rng;
        private BossPlantData _last;
        private int _countdown;
        private float _acc;

        private void Awake()
        {
            if (clusterContext != null) _ctx = clusterContext;
        }

        private void Start()
        {
            if (!autoStartOnPlay) return;
            if (!TryBegin(autoStartAbsoluteLevel))
                Debug.LogWarning($"[Conveyor] autoStart FAILED: level {autoStartAbsoluteLevel} không có trong database (hoặc database chưa gán).", this);
        }

        public void SetContext(IConveyorContext ctx) => _ctx = ctx ?? new NullConveyorContext();

        [SerializeField] private bool debugLog = true;

        // Gọi bằng SỐ LEVEL TUYỆT ĐỐI (5, 10, 15, 20, ... 50).
        // Trả về false nếu level này KHÔNG phải màn băng chuyền -> dùng chọn cây thường.
        public bool TryBegin(int absoluteLevel, int? seed = null)
        {
            if (database == null)
            {
                Debug.LogError("[Conveyor] Database CHƯA được gán trên ConveyorSystem!", this);
                return false;
            }
            var entry = database.GetByAbsolute(absoluteLevel);
            if (entry == null) return false;
            if (entry.candidates.Count == 0)
                Debug.LogWarning($"[Conveyor] {entry.label}: danh sách Candidates đang TRỐNG, sẽ không ra cây nào.", this);
            BeginEntry(entry, seed);
            return true;
        }

        public void Begin(Adventure a, int level, int? seed = null)
        {
            var entry = database.Get(a, level);
            if (entry == null) { Debug.LogError($"Không có data {a} {level}"); return; }
            BeginEntry(entry, seed);
        }

        private void BeginEntry(BossLevelEntry entry, int? seed)
        {
            _level = entry;
            _rng = seed.HasValue ? new System.Random(seed.Value) : new System.Random();
            _bank.Clear(); _picksSince.Clear(); _last = null; _acc = 0;
            foreach (var c in _level.candidates) if (c.plant != null) _picksSince[c.plant] = 0;

            foreach (var p in _level.initialPlants) AddToBank(p);
            _countdown = _level.settings.initialCountdownTicks;
            Running = true;
            if (debugLog) Debug.Log($"[Conveyor] BEGIN {_level.label} | candidates={_level.candidates.Count}");
        }

        public void Pause() => Running = false;
        public void Resume() { if (_level != null) Running = true; }

        public void Stop() => Running = false;

        // Gọi khi người chơi trồng 1 cây từ băng chuyền
        public void Consume(int index)
        {
            if (index < 0 || index >= _bank.Count) return;
            var p = _bank[index];
            _bank.RemoveAt(index); // không reset countdown (giống source)
            OnPlantRemoved?.Invoke(p, index);
        }

        private void Update()
        {
            if (!Running) return;
            _acc += Time.deltaTime; // timeScale = 0 khi pause -> tự dừng
            while (_acc >= TickSeconds)
            {
                _acc -= TickSeconds;
                Tick();
            }
        }

        private void Tick()
        {
            if (--_countdown > 0) return;

            var s = _level.settings;
            _countdown = NextInterval(s);

            var pick = ConveyorSelector.Pick(_level.candidates, _bank, _last, _picksSince, s, _ctx, _rng);
            _last = pick; // source vẫn nhớ dù bank đầy
            if (pick != null && _bank.Count < s.bankCapacity)
            {
                AddToBank(pick);
                RecordPick(pick);
            }
        }

        // picksSince[x] = số lần ra cây KHÁC kể từ lần cuối ra x
        private void RecordPick(BossPlantData picked)
        {
            var keys = new List<BossPlantData>(_picksSince.Keys);
            foreach (var k in keys) _picksSince[k] = (k == picked) ? 0 : _picksSince[k] + 1;
        }

        private int NextInterval(ConveyorSettings s)
        {
            int count = _bank.Count, baseTicks = 400;
            foreach (var t in s.tiers) // tiers xếp từ ngưỡng cao xuống thấp
                if (count > t.bankCountAbove) { baseTicks = t.baseTicks; break; }

            float jitter = 1f + ((float)_rng.NextDouble() * 2f - 1f) * s.jitterPercent;
            return Mathf.Max(1, (int)(baseTicks * s.intervalMultiplier * jitter));
        }

        private void AddToBank(BossPlantData p)
        {
            if (p == null) return;
            _bank.Add(p);
            if (debugLog) Debug.Log($"[Conveyor] + {p.displayName} (bank={_bank.Count})");
            OnPlantAdded?.Invoke(p, _bank.Count - 1);
        }

        [ContextMenu("Test Begin")]
        private void TestBegin() => Begin(testAdventure, testLevel);
    }
}