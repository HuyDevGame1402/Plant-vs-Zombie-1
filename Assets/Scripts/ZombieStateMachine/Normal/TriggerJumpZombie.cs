
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Collider2D))]
public class TriggerJumpZombie : MonoBehaviour
{
    [SerializeField] private string plantTag = "Plant";

    private Collider2D jumpTrigger;

    private readonly List<Collider2D> overlappingColliders = new();

    private CampaignZombie campaignZombie;

    private void Awake()
    {
        jumpTrigger = GetComponent<Collider2D>();

        campaignZombie = transform.parent != null
            ? transform.parent.GetComponent<CampaignZombie>()
            : null;
    }

    /// <summary>
    /// Kiểm tra có bất kỳ Plant nào cùng lane trong vùng nhảy hay không.
    /// Không kiểm tra trạng thái Potato Mine.
    /// </summary>
    public bool HasPlantInRange()
    {
        if (jumpTrigger == null ||
            !jumpTrigger.enabled ||
            !gameObject.activeInHierarchy)
            return false;

        if (campaignZombie == null)
            return false;

        overlappingColliders.Clear();

        ContactFilter2D filter = new ContactFilter2D
        {
            useTriggers = true,
            useLayerMask = false,
            useDepth = false,
            useNormalAngle = false
        };

        jumpTrigger.OverlapCollider(filter, overlappingColliders);

        foreach (Collider2D hit in overlappingColliders)
        {
            if (hit == null || !hit.CompareTag(plantTag))
                continue;

            Plant plant = hit.GetComponentInParent<Plant>();

            if (plant == null || !plant.gameObject.activeInHierarchy)
                continue;

            // Chỉ cần cùng lane là được.
            if (plant.LaneIndex != campaignZombie.LaneIndex)
                continue;

            return true;
        }

        return false;
    }
}
