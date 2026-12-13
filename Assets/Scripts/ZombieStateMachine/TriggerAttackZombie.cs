
using System.Collections.Generic;
using PvZ.Data;
using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class TriggerAttackZombie : MonoBehaviour
{
    [SerializeField] private string plantTag = "Plant";
    [SerializeField] private ZombieHealthRuntime zombieHealth;

    [Tooltip("Khoảng thời gian giữa các lần kiểm tra lại vùng trigger.")]
    [SerializeField, Min(0.02f)] private float rescanInterval = 0.1f;

    [SerializeField] private GameObject currentTargetPlant;
    public GameObject CurrentTargetPlant => currentTargetPlant;

    private Collider2D attackTrigger;
    private readonly List<Collider2D> overlappingColliders = new();
    private readonly HashSet<Plant> plantsInRange = new();

    private float rescanTimer;

    private void Awake()
    {
        attackTrigger = GetComponent<Collider2D>();
        attackTrigger.isTrigger = true;
    }

    private void OnEnable()
    {
        RescanPlantsInRange();
    }

    private void Update()
    {
        rescanTimer += Time.deltaTime;

        if (rescanTimer >= rescanInterval)
        {
            rescanTimer = 0f;
            RescanPlantsInRange();
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        RescanPlantsInRange();
    }

    private void OnTriggerExit2D(Collider2D other)
    {
        // Quét lại để xử lý trường hợp một cây có nhiều collider.
        RescanPlantsInRange();
    }

    private void OnDisable()
    {
        plantsInRange.Clear();
        overlappingColliders.Clear();
        currentTargetPlant = null;
    }

    public void RecalculateTargetPlant()
    {
        RescanPlantsInRange();
    }

    private void RescanPlantsInRange()
    {
        plantsInRange.Clear();
        overlappingColliders.Clear();

        if (attackTrigger == null ||
            !attackTrigger.enabled ||
            !gameObject.activeInHierarchy)
        {
            currentTargetPlant = null;
            return;
        }

        var filter = new ContactFilter2D
        {
            useTriggers = true,
            useLayerMask = false,
            useDepth = false,
            useNormalAngle = false
        };

        attackTrigger.OverlapCollider(filter, overlappingColliders);

        foreach (Collider2D hit in overlappingColliders)
        {
            if (hit == null || !hit.CompareTag(plantTag))
                continue;

            Plant plant = hit.GetComponentInParent<Plant>();

            if (IsValidTarget(plant))
            {
                plantsInRange.Add(plant);
            }

            if (plant != null)
            {
                PlantHealth health = plant.GetComponent<PlantHealth>();
                PotatoMine potatoMine = plant.GetComponent<PotatoMine>();

                //Debug.Log(
                //    $"[Target Check] Plant={plant.name}, " +
                //    $"Active={plant.gameObject.activeInHierarchy}, " +
                //    $"HasHealth={health != null}, " +
                //    $"Alive={health?.IsAlive()}, " +
                //    $"PlantLane={plant.LaneIndex}, " +
                //    $"ZombieLane={transform.parent?.GetComponent<CampaignZombie>()?.LaneIndex}, " +
                //    $"EatPriority={plant.EatPriority}, " +
                //    $"IsPotatoMine={potatoMine != null}, " +
                //    $"CanBeAttacked={potatoMine == null || potatoMine.CanBeAttacked}"
                //);
            }
        }

        currentTargetPlant = FindHighestPriorityPlant();
    }

    private bool IsValidTarget(Plant plant)
    {
        if (plant == null || !plant.gameObject.activeInHierarchy)
            return false;

        PlantHealth health = plant.GetComponent<PlantHealth>();

        if (health == null || !health.IsAlive())
            return false;

        // POTATO MINE:
        // Khi bắt đầu trồi lên hoặc đã hoàn thiện,
        // zombie không được phép chọn làm mục tiêu tấn công.
        // Tag vẫn giữ nguyên là Plant.
        PotatoMine potatoMine = plant.GetComponent<PotatoMine>();

        if (potatoMine != null && !potatoMine.CanBeAttacked)
            return false;

        CampaignZombie campaignZombie = transform.parent != null
            ? transform.parent.GetComponent<CampaignZombie>()
            : null;

        if (campaignZombie == null)
            return false;

        return plant.LaneIndex == campaignZombie.LaneIndex;
    }

    private GameObject FindHighestPriorityPlant()
    {
        Plant bestPlant = null;

        foreach (Plant plant in plantsInRange)
        {
            if (bestPlant == null || plant.EatPriority > bestPlant.EatPriority)
            {
                bestPlant = plant;
            }
        }

        return bestPlant != null ? bestPlant.gameObject : null;
    }

    private bool IsZombieAliveAndHasHead()
    {
        return zombieHealth != null && zombieHealth.HasHead();
    }

    private bool IsZombieInNormalState()
    {
        return true;
    }
}
