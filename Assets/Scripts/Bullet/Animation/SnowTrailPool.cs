using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pool hoa băng dùng chung cho TẤT CẢ đạn băng.
/// Tự tạo khi được gọi lần đầu, không cần gắn vào scene.
/// </summary>
public class SnowTrailPool : MonoBehaviour
{
    private const int MaxParticles = 80; // trần số hoa băng cùng lúc

    private class Particle
    {
        public SpriteRenderer sr;
        public float age, life, alpha;
    }

    private static SnowTrailPool instance;
    private readonly Stack<Particle> free = new Stack<Particle>();
    private readonly List<Particle> active = new List<Particle>(); // [0] là cũ nhất

    public static void Spawn(Sprite sprite, Vector3 position, float scale,
        float lifetime, float alpha, string sortingLayer, int order)
    {
        if (instance == null)
            instance = new GameObject("SnowTrailPool").AddComponent<SnowTrailPool>();

        Particle p = instance.Get();
        p.age = 0f;
        p.life = Mathf.Max(0.01f, lifetime);
        p.alpha = alpha;

        p.sr.sprite = sprite;
        p.sr.sortingLayerName = sortingLayer;
        p.sr.sortingOrder = order;
        p.sr.color = new Color(1f, 1f, 1f, alpha);
        p.sr.transform.position = position;
        p.sr.transform.localScale = Vector3.one * scale;
        p.sr.gameObject.SetActive(true);

        instance.active.Add(p);
    }

    private Particle Get()
    {
        if (free.Count > 0)
            return free.Pop();

        if (active.Count < MaxParticles)
        {
            GameObject go = new GameObject("IceTrail");
            return new Particle { sr = go.AddComponent<SpriteRenderer>() };
        }

        // Đã chạm trần: lấy lại hoa cũ nhất (đang mờ nhất)
        Particle oldest = active[0];
        active.RemoveAt(0);
        return oldest;
    }

    private void Update()
    {
        for (int i = active.Count - 1; i >= 0; i--)
        {
            Particle p = active[i];
            p.age += Time.deltaTime;

            if (p.age >= p.life)
            {
                p.sr.gameObject.SetActive(false);
                active.RemoveAt(i);
                free.Push(p);
                continue;
            }

            Color c = p.sr.color;
            c.a = Mathf.Lerp(p.alpha, 0f, p.age / p.life);
            p.sr.color = c;
        }
    }
}