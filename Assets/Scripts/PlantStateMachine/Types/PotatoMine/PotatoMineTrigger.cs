using System;
using UnityEngine;

/// <summary>
/// Bắt zombie (tag "Zombie") cùng hàng với cây.
/// Dùng 3 lớp kiểm tra để không bị miss:
///  1. OverlapBox quét mỗi FixedUpdate (giống sweep của đạn)
///  2. OnTriggerEnter2D / OnTriggerStay2D
///  3. Kiểm tra vị trí X qua CampaignZombieBoardRegistry (dự phòng)
/// </summary>
[DisallowMultipleComponent]
public class PotatoMineTrigger : MonoBehaviour
{
    [Header("Detection")]
    [SerializeField] private string zombieTag = "Zombie";

    [Tooltip("Tâm vùng quét, tính từ vị trí cây.")]
    [SerializeField] private Vector2 detectOffset = new Vector2(0.25f, 0.3f);

    [Tooltip("Kích thước vùng quét (world units).")]
    [SerializeField] private Vector2 detectSize = new Vector2(0.9f, 0.6f);

    [Tooltip("Bật kiểm tra dự phòng theo vị trí X của zombie trong lane.")]
    [SerializeField] private bool useRegistryFallback = true;

    [Tooltip("Khoảng cách X (world units) để fallback coi là chạm.")]
    [SerializeField, Min(0f)] private float fallbackDistanceX = 0.45f;

    [SerializeField] private bool debugGizmo = true;

    [Header("Runtime (Read Only)")]
    [SerializeField] private bool isActive;

    public event Action<Transform> ZombieDetected;

    private Plant plant;
    private bool detected;

    private readonly Collider2D[] overlapBuffer = new Collider2D[32];

    private void Awake()
    {
        plant = GetComponent<Plant>();
    }

    public void SetActive(bool value)
    {
        isActive = value;

        if (!value)
            return;

        detected = false;
    }

    private void FixedUpdate()
    {
        if (!isActive || detected)
            return;

        // Lớp 1: quét vùng bằng OverlapBox (mask ~0, lọc bằng TAG).
        Vector2 center = (Vector2)transform.position + detectOffset;

        int count = Physics2D.OverlapBoxNonAlloc(
            center, detectSize, 0f, overlapBuffer, ~0
        );

        for (int i = 0; i < count; i++)
        {
            if (TryDetect(overlapBuffer[i]))
                return;
        }

        // Lớp 3: dự phòng theo registry.
        if (useRegistryFallback)
            RegistryCheck();
    }

    // Lớp 2: callback vật lý.
    private void OnTriggerEnter2D(Collider2D other)
    {
        if (isActive && !detected)
            TryDetect(other);
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (isActive && !detected)
            TryDetect(other);
    }

    private bool TryDetect(Collider2D other)
    {
        if (other == null || !other.CompareTag(zombieTag))
            return false;

        Transform zombieRoot = FindZombieRoot(other.transform);

        if (zombieRoot == null)
            return false;

        if (!IsSameLane(zombieRoot))
            return false;

        Raise(zombieRoot);
        return true;
    }

    private void RegistryCheck()
    {
        CampaignZombieBoardRegistry registry =
            CampaignZombieBoardRegistry.Instance;

        if (registry == null || plant == null)
            return;

        float plantX = transform.position.x;

        foreach (GameObject zombieObject in registry.GetZombiesInLane(plant.LaneIndex))
        {
            if (zombieObject == null || !zombieObject.activeInHierarchy)
                continue;

            CampaignZombie zombie =
                zombieObject.GetComponentInParent<CampaignZombie>();

            if (zombie == null || zombie.LaneIndex != plant.LaneIndex)
                continue;

            if (Mathf.Abs(zombie.transform.position.x - plantX) <= fallbackDistanceX)
            {
                Raise(zombie.transform);
                return;
            }
        }
    }

    private bool IsSameLane(Transform zombieRoot)
    {
        if (plant == null)
            return false;

        CampaignZombie zombie = zombieRoot.GetComponentInParent<CampaignZombie>();

        if (zombie == null)
            zombie = zombieRoot.GetComponentInChildren<CampaignZombie>();

        return zombie != null && zombie.LaneIndex == plant.LaneIndex;
    }

    private Transform FindZombieRoot(Transform target)
    {
        Transform current = target;

        while (current != null)
        {
            if (current.CompareTag(zombieTag))
                return current;

            current = current.parent;
        }

        return null;
    }

    private void Raise(Transform zombie)
    {
        if (detected)
            return;

        detected = true;

        Debug.Log($"[PotatoMineTrigger] Zombie '{zombie.name}' chạm mìn!", this);

        ZombieDetected?.Invoke(zombie);
    }

    private void OnDrawGizmosSelected()
    {
        if (!debugGizmo)
            return;

        Gizmos.color = Color.red;
        Gizmos.DrawWireCube(
            (Vector2)transform.position + detectOffset,
            detectSize
        );
    }
}