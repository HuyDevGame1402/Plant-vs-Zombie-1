using System.Collections.Generic;
using PvZ.Data;
using UnityEngine;

/// <summary>
/// Vùng dò zombie dùng chung cho các cây. Dùng Physics2D query nên KHÔNG cần
/// thêm Collider/Rigidbody. Chỉ tính collider thân của zombie.
/// Gắn ở object cây hoặc object con của cây.
/// </summary>
public class PlantAttackTrigger : MonoBehaviour
{
    [Header("Vùng tấn công (world units)")]
    [SerializeField] private Vector2 rangeOffset = new Vector2(0.8f, 0.3f);
    [SerializeField] private Vector2 rangeSize = new Vector2(1.6f, 0.6f);

    [Header("Lọc mục tiêu")]
    [SerializeField] private string zombieTag = "Zombie";

    [Tooltip("Cho phép zombie lấn ra sau tâm cây một chút (đang đứng ăn cây).")]
    [SerializeField, Min(0f)] private float backTolerance = 0.3f;

    [Header("Debug")]
    [Tooltip("In ra Console lý do cây bỏ qua zombie.")]
    [SerializeField] private bool logRejected = true;

    private readonly HashSet<string> logged = new HashSet<string>();
    private Plant plant;

    private Vector2 Center => (Vector2)transform.position + rangeOffset;

    // Mốc trước/sau là THÂN CÂY, dù component nằm trên object con.
    private float PlantX => plant != null ? plant.transform.position.x : transform.position.x;

    private void Awake()
    {
        plant = GetComponentInParent<Plant>();
    }

    /// <summary>Zombie gần nhất theo trục X trong vùng, không có thì trả về null.</summary>
    public CampaignZombie FindNearest(int laneIndex)
    {
        CampaignZombie nearest = null;
        float nearestDistance = float.MaxValue;

        // Quét collider trên mọi layer (~0), kể cả Ignore Raycast.
        foreach (Collider2D hit in Physics2D.OverlapBoxAll(Center, rangeSize, 0f, ~0))
        {
            CampaignZombie zombie = GetZombie(hit);

            if (!IsValid(zombie, laneIndex))
                continue;

            float distance = Mathf.Abs(zombie.transform.position.x - PlantX);

            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearest = zombie;
            }
        }

        return nearest;
    }

    /// <summary>Mục tiêu đã khóa còn nằm trong vùng tấn công không.</summary>
    public bool CanReach(CampaignZombie target, int laneIndex)
    {
        if (!IsValid(target, laneIndex))
            return false;

        foreach (Collider2D hit in Physics2D.OverlapBoxAll(Center, rangeSize, 0f, ~0))
        {
            if (GetZombie(hit) == target)
                return true;
        }

        return false;
    }

    private CampaignZombie GetZombie(Collider2D hit)
    {
        if (hit == null)
            return null;

        // Bỏ qua collider con (vùng attack của zombie):
        // nó nằm dưới một object cha đã có Collider2D (thân).
        Transform parent = hit.transform.parent;
        if (parent != null && parent.GetComponentInParent<Collider2D>() != null)
            return null;

        // Tag có thể nằm ở chính collider thân hoặc ở object cha của nó.
        Transform current = hit.transform;
        while (current != null && !current.CompareTag(zombieTag))
            current = current.parent;

        if (current == null)
            return null;

        CampaignZombie zombie = current.GetComponentInParent<CampaignZombie>();

        return zombie != null ? zombie : current.GetComponentInChildren<CampaignZombie>();
    }

    private bool IsValid(CampaignZombie zombie, int laneIndex)
    {
        if (zombie == null ||
            !zombie.gameObject.activeInHierarchy ||
            zombie.LaneIndex != laneIndex ||
            zombie.transform.position.x < PlantX - backTolerance)
            return false;

        // Hết máu nhưng vẫn đang đi nốt => không tấn công.
        ZombieHealthRuntime health = GetHealth(zombie);
        if (health == null)
            return Reject(zombie, "không tìm thấy ZombieHealthRuntime");

        if (health.IsDead || health.CurrentBodyHealth <= 0)
            return Reject(zombie,
                $"máu = {health.CurrentBodyHealth}/{health.MaxBodyHealth}, IsDead = {health.IsDead}");

        // Zombie nhảy sào đang trên không => không với tới.
        PoleVaultingZombieReanim pole =
            zombie.GetComponentInChildren<PoleVaultingZombieReanim>();

        return pole == null || !pole.IsJumping;
    }

    /// <summary>Tìm máu ở object zombie, object con hoặc object cha.</summary>
    public static ZombieHealthRuntime GetHealth(CampaignZombie zombie)
    {
        ZombieHealthRuntime health = zombie.GetComponentInChildren<ZombieHealthRuntime>();

        return health != null ? health : zombie.GetComponentInParent<ZombieHealthRuntime>();
    }

    private bool Reject(CampaignZombie zombie, string reason)
    {
        if (logRejected && logged.Add(zombie.GetInstanceID() + reason))
            Debug.LogWarning($"[PlantAttackTrigger] Bỏ qua '{zombie.name}': {reason}", zombie);

        return false;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireCube(Center, rangeSize);
    }
}