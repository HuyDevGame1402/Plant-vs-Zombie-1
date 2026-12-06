using System;
using System.Collections.Generic;

namespace PVZ.Conveyor
{
    // Game cung cấp trạng thái sân cho thuật toán
    public interface IConveyorContext
    {
        int CountOnBoard(BossPlantData plant);   // số cây loại này đang trồng
        int GetCap(BossPlantData plant);         // giới hạn tối đa; không giới hạn -> int.MaxValue
        float GetClusterIntensity();             // 0 = zombie thưa, 1 = dồn cụm (đã làm mượt)
    }

    public class NullConveyorContext : IConveyorContext
    {
        public int CountOnBoard(BossPlantData plant) => 0;
        public int GetCap(BossPlantData plant) => int.MaxValue;
        public float GetClusterIntensity() => 0f;
    }

    public static class ConveyorSelector
    {
        // Thứ tự: luật riêng -> nhân theo zombie -> chống lặp -> minGap -> ép ra (maxDrySpell) -> random theo trọng số
        public static BossPlantData Pick(
            IList<ConveyorCandidate> candidates,
            IReadOnlyList<BossPlantData> bank,
            BossPlantData lastPicked,
            IReadOnlyDictionary<BossPlantData, int> picksSince,
            ConveyorSettings s,
            IConveyorContext ctx,
            Random rng)
        {
            int n = candidates.Count;
            if (n == 0) return null;

            var weights = new int[n];
            var forced = new List<int>();
            float cluster = Clamp01(ctx.GetClusterIntensity());

            for (int i = 0; i < n; i++)
            {
                var c = candidates[i];
                if (c.plant == null) continue;

                int inBank = CountIn(bank, c.plant);
                int total = ctx.CountOnBoard(c.plant) + inBank;
                int w = c.baseWeight;

                // 1) luật riêng
                if (c.rule == WeightRule.BlockWhenCapReached && ctx.GetCap(c.plant) <= total)
                    continue; // weight = 0
                if (c.rule == WeightRule.LinearDecayByCount)
                {
                    int end = Math.Max(1, c.ruleParam);
                    float t = Math.Min(Math.Max(total, 0), end) / (float)end;
                    w = (int)Math.Round(w + (1 - w) * t);
                }

                // 2) nhân theo mức dồn cụm của zombie
                float mul = c.sparseMultiplier + (c.denseMultiplier - c.sparseMultiplier) * cluster;
                if (mul != 1f)
                {
                    int scaled = (int)Math.Round(w * mul);
                    w = (mul > 0f && w > 0) ? Math.Max(1, scaled) : Math.Max(0, scaled);
                }

                // 3) chống lặp (source gốc: chỉ khi có > 2 candidate)
                if (n > 2)
                {
                    if (inBank >= s.heavyCount) w = 1;
                    else if (inBank >= s.mediumCount) w = s.mediumWeight;
                    else if (c.plant == lastPicked) w /= 2;
                }

                // 4) khoảng cách tối thiểu giữa 2 lần ra
                picksSince.TryGetValue(c.plant, out int since);
                if (c.minGap > 0 && since < c.minGap) continue; // weight = 0

                // 5) khô quá lâu -> ép ra
                if (c.maxDrySpell > 0 && since >= c.maxDrySpell)
                {
                    forced.Add(i);
                    w = Math.Max(w, 1);
                }

                weights[i] = Math.Max(w, 0);
            }

            if (forced.Count > 0)
            {
                var only = new int[n];
                foreach (int i in forced) only[i] = weights[i];
                weights = only;
            }
            return WeightedPick(candidates, weights, rng);
        }

        private static BossPlantData WeightedPick(IList<ConveyorCandidate> c, int[] w, Random rng)
        {
            int sum = 0;
            foreach (var x in w) sum += x;
            if (sum <= 0) // fallback an toàn
            {
                var valid = new List<BossPlantData>();
                foreach (var x in c) if (x.plant != null) valid.Add(x.plant);
                return valid.Count > 0 ? valid[rng.Next(valid.Count)] : null;
            }
            int roll = rng.Next(sum);
            for (int i = 0; i < w.Length; i++)
            {
                roll -= w[i];
                if (roll < 0) return c[i].plant;
            }
            return null;
        }

        private static int CountIn(IReadOnlyList<BossPlantData> bank, BossPlantData p)
        {
            int k = 0;
            for (int i = 0; i < bank.Count; i++) if (bank[i] == p) k++;
            return k;
        }

        private static float Clamp01(float v) => v < 0f ? 0f : (v > 1f ? 1f : v);
    }
}