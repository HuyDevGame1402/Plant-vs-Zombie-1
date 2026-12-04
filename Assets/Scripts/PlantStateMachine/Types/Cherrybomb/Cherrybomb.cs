using System.Collections;
using System.Collections.Generic;
using PlantReanimation.Controllers.Chomper;
using PvZ.Data;
using UnityEngine;

/// <summary>
/// Cherrybomb (không có Idle trong game):
///  1. Vừa trồng xuống là vào Attack ngay: chạy animation "gồng" (clip explode của controller).
///     Trong lúc gồng: KHÔNG gây damage, circle collider vẫn TẮT.
///  2. Khi animation gồng/nổ chạy xong (event Exploded): bật circle trigger lên và
///     gây damage đúng 1 nhịp cho mọi zombie có tag "Zombie" trong vòng nổ.
///
/// Chống miss va chạm:
///  - Quét chủ động bằng Collider2D.OverlapCollider (+ OverlapCircleAll dự phòng)
///    ngay khi bật collider, không phụ thuộc OnTriggerEnter2D.
///  - Quét lặp lại vài bước FixedUpdate.
///  - OnTriggerEnter2D / OnTriggerStay2D là lớp bảo hiểm thứ ba.
///  - HashSet đảm bảo mỗi zombie chỉ bị damage đúng 1 lần.
/// </summary>
public class Cherrybomb : Plant, IAttack
{
    [Header("References")]
    [SerializeField] private CherrybombController cherrybombController;

    [Header("Explosion Area")]
    [Tooltip("Kéo Circle Collider 2D (vòng nổ) vào đây. Script tự ép Is Trigger = true và tắt sẵn.")]
    [SerializeField] private Collider2D explosionCollider;

    [Header("Target")]
    [SerializeField] private string zombieTag = "Zombie";

    [Header("Timing")]
    [Tooltip("Số bước FixedUpdate quét lặp lại sau khi bật collider (chống miss).")]
    [SerializeField, Min(1)] private int scanFixedSteps = 3;

    [Tooltip("Thời gian giữ cây sau khi gây damage rồi mới xóa (để VFX / chữ POWIE chạy xong).")]
    [SerializeField, Min(0f)] private float destroyDelay = 1.5f;

    [SerializeField] private bool destroyAfterExplosion = true;

    [Header("Runtime (Read Only)")]
    [SerializeField] private bool hasDetonated;
    [SerializeField] private int zombiesHitCount;

    private AttackState attackState;

    private bool isExplodeStarted;

    // Mỗi zombie (root) chỉ nhận damage 1 lần.
    private readonly HashSet<Transform> damagedZombies = new HashSet<Transform>();

    private readonly List<Collider2D> overlapResults = new List<Collider2D>(32);
    private ContactFilter2D overlapFilter;

    // =========================================================
    // UNITY LIFECYCLE
    // =========================================================

    protected override void Awake()
    {
        base.Awake();

        overlapFilter = new ContactFilter2D();
        overlapFilter.NoFilter();
        overlapFilter.useTriggers = true;

        if (explosionCollider != null)
        {
            explosionCollider.isTrigger = true;
            explosionCollider.enabled = false;
        }
        else
        {
            Debug.LogError("[Cherrybomb] Chưa gán Explosion Collider (Circle Collider 2D)!", this);
        }
    }

    protected override void Start()
    {
        base.Start();

        if (cherrybombController != null)
        {
            // Plant tự điều khiển việc nổ, tắt tự nổ của controller.
            cherrybombController.autoExplode = false;
        }
    }

    private void OnEnable()
    {
        if (cherrybombController == null)
            return;

        cherrybombController.Exploded -= HandleExplosionAnimationCompleted;
        cherrybombController.Exploded += HandleExplosionAnimationCompleted;
    }

    private void OnDisable()
    {
        if (cherrybombController != null)
            cherrybombController.Exploded -= HandleExplosionAnimationCompleted;
    }

    // =========================================================
    // INITIALIZE: vào thẳng Attack, không có Idle
    // =========================================================

    protected override void InitializeStates()
    {
        attackState = new AttackState(this, this);

        stateMachine.ChangeState(attackState);
    }

    // =========================================================
    // ATTACK STATE (animation gồng + nổ, CHƯA gây damage)
    // =========================================================

    public void OnAttackEnter()
    {
        TryStartExplosionAnimation();
    }

    public void OnAttackUpdate()
    {
        // Nếu controller chưa sẵn sàng lúc Enter thì thử lại mỗi frame.
        if (!isExplodeStarted && !hasDetonated)
            TryStartExplosionAnimation();
    }

    public void OnAttackExit() { }

    private void TryStartExplosionAnimation()
    {
        if (isExplodeStarted || hasDetonated)
            return;

        if (cherrybombController == null)
        {
            Debug.LogError("[Cherrybomb] Chưa gán CherrybombController!", this);
            return;
        }

        // Explode() trả về false nếu controller chưa IsReady -> OnAttackUpdate sẽ thử lại.
        isExplodeStarted = cherrybombController.Explode();
    }

    // =========================================================
    // ANIMATION CHẠY XONG -> GÂY DAMAGE 1 NHỊP
    // =========================================================

    private void HandleExplosionAnimationCompleted()
    {
        if (hasDetonated)
            return;

        hasDetonated = true;
        StartCoroutine(ExplosionDamageRoutine());
    }

    private IEnumerator ExplosionDamageRoutine()
    {
        if (explosionCollider == null)
            yield break;

        damagedZombies.Clear();
        zombiesHitCount = 0;

        explosionCollider.enabled = true;
        Physics2D.SyncTransforms();

        // Quét NGAY lập tức.
        ScanAndDamage();

        // Quét lặp vài bước FixedUpdate để chắc chắn không miss.
        for (int i = 0; i < scanFixedSteps; i++)
        {
            yield return new WaitForFixedUpdate();
            ScanAndDamage();
        }

        explosionCollider.enabled = false;

        Debug.Log($"[Cherrybomb] EXPLODED | Zombies hit: {zombiesHitCount}", this);

        if (destroyAfterExplosion)
            Destroy(gameObject, destroyDelay);
    }

    // =========================================================
    // SCAN
    // =========================================================

    private void ScanAndDamage()
    {
        overlapResults.Clear();
        explosionCollider.OverlapCollider(overlapFilter, overlapResults);

        for (int i = 0; i < overlapResults.Count; i++)
            TryDamageZombie(overlapResults[i]);

        CircleCollider2D circle = explosionCollider as CircleCollider2D;
        if (circle != null)
        {
            Vector2 center = circle.transform.TransformPoint(circle.offset);
            Vector3 s = circle.transform.lossyScale;
            float radius = circle.radius * Mathf.Max(Mathf.Abs(s.x), Mathf.Abs(s.y));

            Collider2D[] extra = Physics2D.OverlapCircleAll(center, radius, ~0);
            for (int i = 0; i < extra.Length; i++)
                TryDamageZombie(extra[i]);
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!hasDetonated)
            return;

        TryDamageZombie(other);
    }

    private void OnTriggerStay2D(Collider2D other)
    {
        if (!hasDetonated)
            return;

        TryDamageZombie(other);
    }

    // =========================================================
    // DAMAGE (cùng cách bắt zombie với BulletMovement)
    // =========================================================

    private void TryDamageZombie(Collider2D other)
    {
        if (other == null || other == explosionCollider)
            return;

        if (!other.CompareTag(zombieTag))
            return;

        Transform zombie = FindZombieRoot(other.transform);
        if (zombie == null)
            return;

        if (!damagedZombies.Add(zombie))
            return;

        if (plantData == null)
        {
            Debug.LogError("[Cherrybomb] PlantData chưa được gán!", this);
            return;
        }

        ZombieHealthRuntime health = zombie.GetComponent<ZombieHealthRuntime>();
        if (health == null)
            health = zombie.GetComponentInChildren<ZombieHealthRuntime>();

        if (health == null)
        {
            Debug.LogWarning(
                "[Cherrybomb] Zombie '" + zombie.name + "' thiếu ZombieHealthRuntime.",
                zombie);
            return;
        }

        health.ApplyDamage(plantData.damagePerHit, true);
        zombiesHitCount++;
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
}