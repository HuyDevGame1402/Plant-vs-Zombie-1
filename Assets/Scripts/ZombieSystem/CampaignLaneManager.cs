using System;
using System.Collections.Generic;
using UnityEngine;
using PvZ.Data;

/// <summary>
/// Lưu zombie đang sống theo lane, và chọn lane/vị trí spawn theo luật của
/// Board::RowCanHaveZombieType + Board::PickRowForNewZombie.
/// </summary>
public class CampaignLaneManager : MonoBehaviour
{
    [Serializable]
    public class LaneSpawnPoint
    {
        [Tooltip("Lane index: 0 là trên cùng. Level hồ bơi (21-40) dùng 6 lane.")]
        public Transform spawnPoint;

        [Tooltip("Độ lệch X tối đa (world space) so với spawn point.")]
        [Min(0f)] public float horizontalOffset = 0.5f;
    }

    [Tooltip("5 phần tử cho level thường, 6 phần tử nếu có level hồ bơi/sương mù (21-40).")]
    [SerializeField] private LaneSpawnPoint[] lanes = new LaneSpawnPoint[5];

    [Tooltip("Các lane là hồ bơi ở level 21-40 (game gốc: hàng 2 và 3, đếm từ 0).")]
    [SerializeField] private int[] poolLanes = { 2, 3 };

    [Header("Spacing")]
    [Tooltip("Khoảng cách X tối thiểu giữa 2 zombie spawn cùng lane trong cùng 1 wave.")]
    [SerializeField, Min(0f)] private float minSpacing = 0.6f;

    private readonly List<float>[] usedXThisWave = new List<float>[CampaignRules.MaxLanes];

    private readonly List<CampaignZombie>[] zombiesByLane = new List<CampaignZombie>[CampaignRules.MaxLanes];
    private readonly List<CampaignZombie> allZombies = new();

    // Trạng thái chọn lane
    private readonly float[] lastPicked = new float[CampaignRules.MaxLanes];
    private readonly float[] secondLastPicked = new float[CampaignRules.MaxLanes];
    private readonly int[] lastMoweredWave = new int[CampaignRules.MaxLanes];
    private readonly bool[] laneHasIce = new bool[CampaignRules.MaxLanes];
    private bool stateInitialized;

    private void Awake() => InitState();

    private void InitState()
    {
        if (stateInitialized)
            return;

        for (int i = 0; i < zombiesByLane.Length; i++)
        {
            zombiesByLane[i] ??= new List<CampaignZombie>();
            lastMoweredWave[i] = -100; // giống mWaveRowGotLawnMowered
            laneHasIce[i] = false;
        }

        stateInitialized = true;
    }

    public void ResetPickState()
    {
        InitState();
        for (int i = 0; i < lastPicked.Length; i++)
        {
            lastPicked[i] = 0f;
            secondLastPicked[i] = 0f;
            lastMoweredWave[i] = -100;
        }
    }

    // ------------------------------------------------------------------ spawn picking

    /// <param name="waveIndex">Chỉ số wave bắt đầu từ 0 (wave 1 => 0).</param>
    public bool TryPickSpawn(
        int globalLevel,
        ZombieType type,
        int waveIndex,
        System.Random random,
        System.Random positionRandom,
        out int laneIndex,
        out Vector3 spawnPosition)
    {
        InitState();
        laneIndex = -1;
        spawnPosition = default;

        if (lanes == null || lanes.Length < 5 || lanes.Length > CampaignRules.MaxLanes)
        {
            Debug.LogError("CampaignLaneManager cần 5 hoặc 6 lane entries.", this);
            return false;
        }

        if (globalLevel < 1 || globalLevel > 50)
        {
            Debug.LogError($"Invalid global campaign level: {globalLevel}.", this);
            return false;
        }

        random ??= new System.Random();
        positionRandom ??= new System.Random();

        var weights = new float[lanes.Length];
        float total = 0f;

        for (int i = 0; i < lanes.Length; i++)
        {
            if (!RowCanHaveZombieType(globalLevel, i, type, waveIndex))
                continue;

            int wavesMowered = waveIndex - lastMoweredWave[i];
            float w = wavesMowered <= 1 ? 0.01f : (wavesMowered <= 2 ? 0.5f : 1f);

            weights[i] = w;
            total += w;
        }

        if (total <= 0f)
        {
            Debug.LogError($"Không có lane hợp lệ cho {type} (wave {waveIndex + 1}).", this);
            return false;
        }

        var adjustedWeights = new float[weights.Length];
        float normalizeFactor = 1f / total;
        float totalAdjustedWeight = 0f;
        for (int i = 0; i < weights.Length; i++)
        {
            adjustedWeights[i] = CalculateSmoothWeight(
                weights[i] * normalizeFactor,
                lastPicked[i],
                secondLastPicked[i]);
            totalAdjustedWeight += adjustedWeights[i];
        }

        if (totalAdjustedWeight <= 0f)
        {
            Debug.LogError($"Tổng trọng số lane đã làm mượt không hợp lệ ở level {globalLevel}.", this);
            return false;
        }

        float roll = (float)random.NextDouble() * totalAdjustedWeight;
        float accumulatedWeight = 0f;
        laneIndex = weights.Length - 1;
        for (int i = 0; i < weights.Length - 1; i++)
        {
            accumulatedWeight += adjustedWeights[i];
            if (roll <= accumulatedWeight)
            {
                laneIndex = i;
                break;
            }
        }

        for (int i = 0; i < weights.Length; i++)
        {
            if (weights[i] > 0f)
            {
                lastPicked[i] += 1f;
                secondLastPicked[i] += 1f;
            }
        }

        secondLastPicked[laneIndex] = lastPicked[laneIndex];
        lastPicked[laneIndex] = 0f;

        LaneSpawnPoint lane = lanes[laneIndex];
        Vector3 basePos = lane.spawnPoint.position;
        float x = type == ZombieType.Flag
            ? basePos.x
            : PickSpacedX(laneIndex, basePos.x, lane.horizontalOffset, positionRandom);
        spawnPosition = new Vector3(x, basePos.y, basePos.z);
        return true;
    }

    private static float CalculateSmoothWeight(float weight, float last, float secondLast)
    {
        if (weight < 1e-6f)
            return 0f;

        float expectedLength1 = 1f / weight;
        float expectedLength2 = expectedLength1 * 2f;
        float advancedLength1 = last + 1f - expectedLength1;
        float advancedLength2 = secondLast + 1f - expectedLength2;
        float factor1 = 1f + advancedLength1 / expectedLength1 * 2f;
        float factor2 = 1f + advancedLength2 / expectedLength2 * 2f;
        float finalFactor = Mathf.Clamp(factor1 * 0.75f + factor2 * 0.25f, 0.01f, 100f);
        return weight * finalFactor;
    }

    /// <summary>Gọi đầu mỗi wave để xoá danh sách vị trí đã dùng trong từng lane.</summary>
    public void BeginSpawnWave()
    {
        for (int i = 0; i < usedXThisWave.Length; i++)
            usedXThisWave[i]?.Clear();
    }

    /// <summary>
    /// Thử vài vị trí ngẫu nhiên trong ±range, lấy vị trí xa các zombie đã spawn cùng lane nhất.
    /// Nếu vẫn gần hơn minSpacing thì xếp tiếp về bên PHẢI (phía sau) zombie ngoài cùng.
    /// </summary>
    private float PickSpacedX(int laneIndex, float baseX, float range, System.Random random)
    {
        List<float> used = usedXThisWave[laneIndex] ??= new List<float>();

        float best = baseX;
        float bestDist = -1f;
        for (int k = 0; k < 8; k++)
        {
            float candidate = baseX + ((float)random.NextDouble() * 2f - 1f) * range;
            float d = MinDistance(used, candidate);
            if (d > bestDist)
            {
                bestDist = d;
                best = candidate;
            }
        }

        if (used.Count > 0 && bestDist < minSpacing)
        {
            float maxX = float.MinValue;
            foreach (float u in used)
                if (u > maxX) maxX = u;
            best = maxX + minSpacing;
        }

        used.Add(best);
        return best;
    }

    private static float MinDistance(List<float> used, float x)
    {
        float min = float.MaxValue;
        foreach (float u in used)
        {
            float d = Mathf.Abs(u - x);
            if (d < min) min = d;
        }
        return min;
    }

    /// <summary>Port của Board::RowCanHaveZombieType (phần dùng được trong Adventure).</summary>
    public bool RowCanHaveZombieType(int globalLevel, int row, ZombieType type, int waveIndex)
    {
        if (!IsRowActive(globalLevel, row))
            return false;

        bool poolRow = IsPoolLane(globalLevel, row);

        if (poolRow)
        {
            if (!CampaignRules.CanGoInPool(type) && type != ZombieType.Balloon)
                return false;
            if (waveIndex < 5 && !CampaignRules.IsPoolOnly(type))
                return false;
        }
        else if (CampaignRules.IsPoolOnly(type))
        {
            return false;
        }

        if (type == ZombieType.BobsledTeam && !laneHasIce[row])
            return false;

        if (row == 0 && type == ZombieType.Gargantuar)
            return false;

        if (type == ZombieType.Dancing && !CampaignRules.IsPoolStage(globalLevel))
            return IsRowActive(globalLevel, row - 1) && IsRowActive(globalLevel, row + 1);

        return true;
    }

    private bool IsRowActive(int globalLevel, int row)
        => row >= 0
        && lanes != null
        && row < lanes.Length
        && IsLaneAllowed(globalLevel, row)
        && lanes[row] != null
        && lanes[row].spawnPoint != null;

    public bool IsPoolLane(int globalLevel, int row)
    {
        if (!CampaignRules.IsPoolStage(globalLevel) || poolLanes == null)
            return false;

        for (int i = 0; i < poolLanes.Length; i++)
            if (poolLanes[i] == row)
                return true;
        return false;
    }

    public static bool IsLaneAllowed(int globalLevel, int laneIndex)
    {
        if (globalLevel < 1 || globalLevel > 50)
            return false;
        if (laneIndex < 0 || laneIndex >= CampaignRules.LaneCountForLevel(globalLevel))
            return false;

        if (globalLevel == 1)
            return laneIndex == 2;

        if (globalLevel == 2 || globalLevel == 3)
            return laneIndex >= 1 && laneIndex <= 3;

        return true;
    }

    // ------------------------------------------------------------------ hooks cho gameplay

    /// <summary>Gọi khi Zomboni để lại vệt băng (true) / băng tan (false).</summary>
    public void SetLaneHasIce(int laneIndex, bool hasIce)
    {
        InitState();
        if (IsValidLane(laneIndex))
            laneHasIce[laneIndex] = hasIce;
    }

    /// <summary>Board::CanAddBobSled (đơn giản hoá: có bất kỳ lane nào có băng).</summary>
    public bool CanAddBobsled()
    {
        InitState();
        for (int i = 0; i < laneHasIce.Length; i++)
            if (laneHasIce[i])
                return true;
        return false;
    }

    /// <summary>Gọi khi xe cắt cỏ của lane bị kích hoạt, để lane đó bớt bị spawn dồn.</summary>
    public void NotifyLaneMowered(int laneIndex, int waveIndex)
    {
        InitState();
        if (IsValidLane(laneIndex))
            lastMoweredWave[laneIndex] = waveIndex;
    }

    /// <summary>
    /// Board::TotalZombiesHealthInWave. waveNumber bắt đầu từ 1.
    /// Bỏ qua Bungee; giáp kiểu "shield" (Newspaper, ScreenDoor) tính 20%.
    /// </summary>
    public float GetWaveThreatHealth(int waveNumber)
    {
        float total = 0f;
        IReadOnlyList<CampaignZombie> zombies = GetAllZombies();

        for (int i = 0; i < zombies.Count; i++)
        {
            CampaignZombie z = zombies[i];
            if (z == null || z.WaveNumber != waveNumber || z.ZombieType == ZombieType.Bungee)
                continue;

            ZombieHealthRuntime hp = z.GetComponent<ZombieHealthRuntime>();
            if (hp == null)
                hp = z.GetComponentInChildren<ZombieHealthRuntime>();

            total += hp != null ? hp.GetThreatHealth() : 270f;
        }

        return total;
    }

    // ------------------------------------------------------------------ registry

    public IReadOnlyList<CampaignZombie> GetZombiesInLane(int laneIndex)
    {
        InitState();
        if (!IsValidLane(laneIndex))
            return Array.Empty<CampaignZombie>();

        RemoveDestroyed(zombiesByLane[laneIndex]);
        return zombiesByLane[laneIndex];
    }

    public IReadOnlyList<CampaignZombie> GetAllZombies()
    {
        RemoveDestroyed(allZombies);
        return allZombies;
    }

    public bool HasZombieInLane(int laneIndex)
        => GetZombiesInLane(laneIndex).Count > 0;

    public int GetZombieCountInLane(int laneIndex)
        => GetZombiesInLane(laneIndex).Count;

    public int GetTotalZombieCount()
        => GetAllZombies().Count;

    public void RegisterZombie(CampaignZombie zombie)
    {
        if (zombie == null)
            return;

        InitState();
        int laneIndex = zombie.LaneIndex;
        if (!IsValidLane(laneIndex))
        {
            Debug.LogError($"Cannot register zombie with invalid lane index {laneIndex}.", zombie);
            return;
        }

        RemoveFromLists(zombie);
        zombiesByLane[laneIndex].Add(zombie);
        allZombies.Add(zombie);
    }

    public void UnregisterZombie(CampaignZombie zombie)
    {
        if (zombie == null)
            return;

        InitState();
        RemoveFromLists(zombie);
    }

    private bool IsValidLane(int laneIndex)
        => laneIndex >= 0 && laneIndex < zombiesByLane.Length;

    private void RemoveFromLists(CampaignZombie zombie)
    {
        for (int i = 0; i < zombiesByLane.Length; i++)
            zombiesByLane[i]?.Remove(zombie);
        allZombies.Remove(zombie);
    }

    private static void RemoveDestroyed(List<CampaignZombie> list)
    {
        for (int i = list.Count - 1; i >= 0; i--)
        {
            if (list[i] == null)
                list.RemoveAt(i);
        }
    }

    private void OnDrawGizmos()
    {
        if (lanes == null)
            return;

        Color previousColor = Gizmos.color;
        Gizmos.color = Color.green;
        const float halfWidth = 10f;

        for (int i = 0; i < lanes.Length; i++)
        {
            if (lanes[i] == null || lanes[i].spawnPoint == null)
                continue;

            Vector3 center = lanes[i].spawnPoint.position;
            Gizmos.DrawLine(
                center + Vector3.left * halfWidth,
                center + Vector3.right * halfWidth);
        }

        Gizmos.color = previousColor;
    }
}