
using UnityEngine;
using PlantReanimation.Controllers.Peashooter;

public class Peashooter : Plant, IIdle, IAttack
{
    [Header("References")]
    [SerializeField] private PeashooterController peashooterControllerAnimation;

    [Header("Projectile")]
    [SerializeField] private GameObject bulletPrefab;
    [SerializeField] private Transform muzzle;
    [SerializeField] private Transform projectileParent;

    [Tooltip("Peashooter = 1, Repeater = 2, Gatling = 4.")]
    [SerializeField, Min(1)] private int shotsPerBurst = 1;

    [Header("Target Detection")]
    [Tooltip("Zombie phải nằm phía trước cây theo trục X.")]
    [SerializeField] private bool shootTowardsPositiveX = true;

    [Header("Attack Timing")]
    [SerializeField, Min(0f)]
    private float secondsPerGameTick = 0.01f;

    [SerializeField, Min(0.01f)]
    private float retryDelay = 0.2f;

    [Header("Runtime Timing (Read Only)")]
    [SerializeField] private float initialAttackDelay;
    [SerializeField] private float attackDelayRemaining;

    [Header("Runtime Target State (Read Only)")]
    [SerializeField] private bool hasZombie;
    [SerializeField] private bool hasTargetInFront;

    private IdleState idleState;
    private AttackState attackState;

    private bool statesInitialized;
    private bool isSubscribed;
    private bool isAttacking;


    // =========================================================
    // UNITY LIFECYCLE
    // =========================================================

    protected override void Start()
    {
        CalculateInitialAttackDelay();

        base.Start();

        if (peashooterControllerAnimation != null)
        {
            peashooterControllerAnimation.shotsPerBurst =
                Mathf.Max(1, shotsPerBurst);
        }

        SubscribeToLane();
    }

    private void OnEnable()
    {
        SubscribeToAnimationEvents();

        if (statesInitialized)
        {
            SubscribeToLane();
        }
    }

    private void OnDisable()
    {
        UnsubscribeFromLane();
        UnsubscribeFromAnimationEvents();

        hasZombie = false;
        hasTargetInFront = false;
        isAttacking = false;
        attackDelayRemaining = 0f;
    }


    // =========================================================
    // INITIALIZE
    // =========================================================

    protected override void InitializeStates()
    {
        idleState = new IdleState(this, this);
        attackState = new AttackState(this, this);

        statesInitialized = true;

        stateMachine.ChangeState(idleState);
    }


    // =========================================================
    // INITIAL ATTACK DELAY
    // =========================================================

    private void CalculateInitialAttackDelay()
    {
        if (plantData == null)
        {
            Debug.LogError(
                "[Peashooter] PlantData chưa được gán!",
                this
            );

            initialAttackDelay = 0f;
            return;
        }

        int nominalTicks = Mathf.Max(
            0,
            plantData.nominalIntervalTicks
        );

        int variationTicks = Mathf.Max(
            0,
            plantData.intervalJitterTicks
        );

        int minTicks = Mathf.Max(
            0,
            nominalTicks - variationTicks
        );

        int maxTicks = nominalTicks + variationTicks;

        // Random đúng một lần khi bắt đầu.
        int randomTicks = Random.Range(
            minTicks,
            maxTicks + 1
        );

        initialAttackDelay =
            randomTicks * secondsPerGameTick;

        Debug.Log(
            $"[Peashooter] INITIAL ATTACK DELAY | " +
            $"Random: {randomTicks} ticks | " +
            $"Delay: {initialAttackDelay:F3}s",
            this
        );
    }


    // =========================================================
    // LANE SUBSCRIPTION
    // =========================================================

    private void SubscribeToLane()
    {
        if (isSubscribed)
            return;

        if (CampaignZombieBoardRegistry.Instance == null)
        {
            Debug.LogError(
                "[Peashooter] CampaignZombieBoardRegistry chưa được khởi tạo!",
                this
            );

            return;
        }

        CampaignZombieBoardRegistry.Instance.SubscribeToLane(
            laneIndex,
            OnLaneStarted,
            OnLaneStopped
        );

        isSubscribed = true;
    }

    private void UnsubscribeFromLane()
    {
        if (!isSubscribed)
            return;

        if (CampaignZombieBoardRegistry.Instance != null)
        {
            CampaignZombieBoardRegistry.Instance.UnsubscribeFromLane(
                laneIndex,
                OnLaneStarted,
                OnLaneStopped
            );
        }

        isSubscribed = false;
    }


    // =========================================================
    // TARGET DETECTION
    // =========================================================

    /// <summary>
    /// Kiểm tra xem có ít nhất một zombie nằm phía trước
    /// Peashooter trong cùng lane hay không.
    /// </summary>
    private bool HasZombieInFront()
    {
        CampaignZombieBoardRegistry registry =
            CampaignZombieBoardRegistry.Instance;

        if (registry == null)
            return false;

        var zombies = registry.GetZombiesInLane(laneIndex);

        float plantX = transform.position.x;

        foreach (GameObject zombieObject in zombies)
        {
            if (zombieObject == null)
                continue;

            if (!zombieObject.activeInHierarchy)
                continue;

            CampaignZombie zombie =
                zombieObject.GetComponentInParent<CampaignZombie>();

            if (zombie == null)
                continue;

            // Đảm bảo zombie thực sự thuộc lane của cây.
            if (zombie.LaneIndex != laneIndex)
                continue;

            float zombieX = zombie.transform.position.x;

            bool isInFront = shootTowardsPositiveX
                ? zombieX > plantX
                : zombieX < plantX;

            if (isInFront)
            {
                return true;
            }
        }

        return false;
    }


    /// <summary>
    /// Cập nhật trạng thái mục tiêu.
    /// Chỉ bắt đầu Attack Delay khi chuyển từ
    /// không có mục tiêu sang có mục tiêu.
    /// </summary>
    private void RefreshTargetState()
    {
        bool currentTargetState = HasZombieInFront();

        if (currentTargetState == hasTargetInFront)
            return;

        hasTargetInFront = currentTargetState;

        if (hasTargetInFront)
        {
            if (!isAttacking)
            {
                attackDelayRemaining = initialAttackDelay;
            }

            Debug.Log(
                "[Peashooter] TARGET ACQUIRED | " +
                "Có zombie phía trước!",
                this
            );
        }
        else
        {
            if (!isAttacking)
            {
                attackDelayRemaining = 0f;
            }

            Debug.Log(
                "[Peashooter] TARGET LOST | " +
                "Không còn zombie phía trước!",
                this
            );
        }
    }


    // =========================================================
    // ANIMATION EVENTS
    // =========================================================

    private void SubscribeToAnimationEvents()
    {
        if (peashooterControllerAnimation == null)
        {
            Debug.LogError(
                "[Peashooter] Chưa gán PeashooterController!",
                this
            );

            return;
        }

        peashooterControllerAnimation.OnAttackCompleted -=
            HandleAttackCompleted;

        peashooterControllerAnimation.OnAttackCompleted +=
            HandleAttackCompleted;

        peashooterControllerAnimation.OnFire -= HandleFire;
        peashooterControllerAnimation.OnFire += HandleFire;
    }

    private void UnsubscribeFromAnimationEvents()
    {
        if (peashooterControllerAnimation == null)
            return;

        peashooterControllerAnimation.OnAttackCompleted -=
            HandleAttackCompleted;

        peashooterControllerAnimation.OnFire -= HandleFire;
    }


    // =========================================================
    // SPAWN PROJECTILE
    // =========================================================

    private void HandleFire()
    {
        // Kiểm tra lại mục tiêu ngay tại frame bắn.
        if (!HasZombieInFront())
        {
            Debug.Log(
                "[Peashooter] FIRE CANCELLED | " +
                "Không còn zombie phía trước.",
                this
            );

            return;
        }

        if (bulletPrefab == null)
        {
            Debug.LogWarning(
                "[Peashooter] Chưa gán bulletPrefab!",
                this
            );

            return;
        }

        if (ProjectilePoolManager.Instance == null)
        {
            Debug.LogError(
                "[Peashooter] ProjectilePoolManager chưa tồn tại!",
                this
            );

            return;
        }

        Transform spawnPoint = muzzle != null
            ? muzzle
            : transform;

        GameObject bullet =
            ProjectilePoolManager.Instance.GetProjectile(
                bulletPrefab,
                spawnPoint.position,
                spawnPoint.rotation,
                projectileParent
            );

        if (bullet == null)
            return;

        bullet.GetComponent<BulletData>()?
            .SetUpDataBullet(plantData.damagePerHit);

        BulletMovement movement =
            bullet.GetComponent<BulletMovement>();

        if (movement == null)
        {
            Debug.LogError(
                "[Peashooter] Bullet Prefab thiếu BulletMovement!",
                bullet
            );

            ProjectilePoolManager.Instance.ReturnToPool(bullet);

            return;
        }

        movement.StartFlying();

        Debug.Log(
            $"[Peashooter] FIRE SUCCESS | " +
            $"Shot: {peashooterControllerAnimation.CurrentShotIndex + 1}/" +
            $"{shotsPerBurst}",
            this
        );
    }


    // =========================================================
    // LANE EVENTS
    // =========================================================

    private void OnLaneStarted()
    {
        hasZombie = true;

        Debug.Log(
            $"[Peashooter] Lane {laneIndex} has zombie.",
            this
        );

        // Không kết luận có mục tiêu chỉ từ Lane Event.
        // HasZombieInFront() sẽ tự kiểm tra vị trí thực tế.
    }

    private void OnLaneStopped()
    {
        hasZombie = false;
        hasTargetInFront = false;

        if (!isAttacking)
        {
            attackDelayRemaining = 0f;
        }

        Debug.Log(
            $"[Peashooter] Lane {laneIndex} không còn zombie.",
            this
        );
    }


    // =========================================================
    // IDLE STATE
    // =========================================================

    public void OnIdleEnter()
    {
        if (peashooterControllerAnimation == null)
            return;

        peashooterControllerAnimation.gameObject.SetActive(true);

        peashooterControllerAnimation.PlayAnimationIdle();

        Debug.Log("[Peashooter] Enter Idle", this);
    }

    public void OnIdleUpdate()
    {
        if (isAttacking)
            return;

        // Luôn kiểm tra xem có zombie phía trước hay không.
        RefreshTargetState();

        if (!hasTargetInFront)
            return;

        attackDelayRemaining -= Time.deltaTime;

        if (attackDelayRemaining <= 0f)
        {
            attackDelayRemaining = 0f;

            stateMachine.ChangeState(attackState);
        }
    }

    public void OnIdleExit()
    {
        Debug.Log("[Peashooter] Exit Idle", this);
    }


    // =========================================================
    // ATTACK STATE
    // =========================================================

    public void OnAttackEnter()
    {
        Debug.Log("[Peashooter] Enter Attack", this);

        // Kiểm tra mục tiêu lần nữa trước khi chạy animation.
        if (!HasZombieInFront())
        {
            hasTargetInFront = false;
            isAttacking = false;
            attackDelayRemaining = 0f;

            return;
        }

        if (peashooterControllerAnimation == null)
        {
            isAttacking = false;
            attackDelayRemaining = retryDelay;
            return;
        }

        isAttacking = peashooterControllerAnimation.Shoot();

        if (!isAttacking)
        {
            Debug.LogWarning(
                "[Peashooter] Không thể bắt đầu bắn. Sẽ thử lại.",
                this
            );

            attackDelayRemaining = retryDelay;
        }
    }

    public void OnAttackUpdate()
    {
        if (!isAttacking)
        {
            stateMachine.ChangeState(idleState);
        }
    }

    public void OnAttackExit()
    {
        isAttacking = false;

        Debug.Log("[Peashooter] Exit Attack", this);
    }


    // =========================================================
    // ATTACK COMPLETED EVENT
    // =========================================================

    private void HandleAttackCompleted()
    {
        if (!isAttacking)
            return;

        Debug.Log(
            "[Peashooter] Attack animation completed",
            this
        );

        isAttacking = false;

        // Kiểm tra lại sau khi animation kết thúc.
        hasTargetInFront = HasZombieInFront();

        if (hasTargetInFront)
        {
            // Giữ nguyên Attack Delay ban đầu.
            // Không random lại.
            attackDelayRemaining = initialAttackDelay;

            Debug.Log(
                $"[Peashooter] Next attack delay: " +
                $"{attackDelayRemaining:F3}s",
                this
            );
        }
        else
        {
            attackDelayRemaining = 0f;

            Debug.Log(
                "[Peashooter] Không có mục tiêu tiếp theo.",
                this
            );
        }

        stateMachine.ChangeState(idleState);
    }
}
