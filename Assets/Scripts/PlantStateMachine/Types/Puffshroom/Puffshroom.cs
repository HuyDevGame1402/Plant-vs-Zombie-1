using UnityEngine;
using PlantReanimation.Controllers.Puffshroom;

public class Puffshroom : Plant, IIdle, IAttack, ISleep
{
    public enum Phase { Idle, Attack, Sleep }

    [Header("References")]
    [SerializeField] private PuffshroomController puffshroomController;

    [Header("Projectile")]
    [SerializeField] private GameObject bulletPrefab;
    [SerializeField] private Transform muzzle;
    [SerializeField] private Transform projectileParent;

    [Header("Attack Timing")]
    [SerializeField, Min(0f)] private float secondsPerGameTick = 0.01f;
    [SerializeField, Min(0.01f)] private float retryDelay = 0.2f;

    [Header("Runtime (Read Only)")]
    [SerializeField] private Phase phase;
    [SerializeField] private float initialAttackDelay;
    [SerializeField] private float attackDelayRemaining;
    [SerializeField] private bool hasTargetInRange;

    // Vùng dò zombie, chỉnh trên component.
    [SerializeField] private PlantAttackTrigger attackTrigger;

    private IdleState idleState;
    private AttackState attackState;
    private SleepState sleepState;

    private bool statesInitialized;
    private bool isAttacking;
    private bool sleepAnimationStarted;

    private static bool IsNight =>
        DayNightManager.Instance != null && DayNightManager.Instance.IsNight;

    // =========================================================
    // UNITY LIFECYCLE
    // =========================================================

    protected override void Awake()
    {
        base.Awake();
    }

    protected override void Start()
    {
        CalculateInitialAttackDelay();

        if (DayNightManager.Instance == null)
            Debug.LogError("[Puffshroom] Scene chưa có DayNightManager, coi như ban ngày.", this);

        base.Start();
    }

    private void OnEnable()
    {
        if (puffshroomController != null)
        {
            puffshroomController.OnFire += HandleFire;
            puffshroomController.OnShootFinished += HandleShootFinished;
        }
        else
        {
            Debug.LogError("[Puffshroom] Chưa gán PuffshroomController!", this);
        }

        if (statesInitialized)
            stateMachine.ChangeState(IsNight ? (IPlantState)idleState : sleepState);
    }

    private void OnDisable()
    {
        if (puffshroomController != null)
        {
            puffshroomController.OnFire -= HandleFire;
            puffshroomController.OnShootFinished -= HandleShootFinished;
        }

        isAttacking = false;
        hasTargetInRange = false;
        attackDelayRemaining = 0f;
    }

    protected override void Update()
    {
        // Trời sáng thì ngủ ngay, kể cả đang bắn dở.
        if (statesInitialized && !IsNight && phase != Phase.Sleep)
            stateMachine.ChangeState(sleepState);

        base.Update();
    }

    protected override void InitializeStates()
    {
        idleState = new IdleState(this, this);
        attackState = new AttackState(this, this);
        sleepState = new SleepState(this);

        statesInitialized = true;
        stateMachine.ChangeState(IsNight ? (IPlantState)idleState : sleepState);
    }

    private void CalculateInitialAttackDelay()
    {
        if (plantData == null)
        {
            Debug.LogError("[Puffshroom] PlantData chưa được gán!", this);
            return;
        }

        int nominal = Mathf.Max(0, plantData.nominalIntervalTicks);
        int jitter = Mathf.Max(0, plantData.intervalJitterTicks);
        int ticks = Random.Range(Mathf.Max(0, nominal - jitter), nominal + jitter + 1);

        initialAttackDelay = ticks * secondsPerGameTick;
    }

    // =========================================================
    // TARGET
    // =========================================================

    /// <summary>Có zombie cùng lane nằm trong vùng trigger không.</summary>
    private bool HasZombieInRange() => attackTrigger.FindNearest(laneIndex) != null;

    // =========================================================
    // SLEEP
    // =========================================================

    public void OnSleepEnter()
    {
        phase = Phase.Sleep;
        isAttacking = false;
        hasTargetInRange = false;
        attackDelayRemaining = 0f;

        if (puffshroomController != null)
            puffshroomController.gameObject.SetActive(true);

        sleepAnimationStarted =
            puffshroomController != null && puffshroomController.Sleep();
    }

    public void OnSleepUpdate()
    {
        if (IsNight)
        {
            stateMachine.ChangeState(idleState);
            return;
        }

        // Controller có thể chưa sẵn sàng ở frame đầu nên thử lại.
        if (!sleepAnimationStarted && puffshroomController != null)
            sleepAnimationStarted = puffshroomController.Sleep();
    }

    public void OnSleepExit() { }

    // =========================================================
    // IDLE
    // =========================================================

    public void OnIdleEnter()
    {
        phase = Phase.Idle;

        if (puffshroomController == null)
            return;

        puffshroomController.gameObject.SetActive(true);
        puffshroomController.PlayIdle();
    }

    public void OnIdleUpdate()
    {
        bool inRange = HasZombieInRange();

        // Zombie vừa vào tầm thì mới bắt đầu đếm delay.
        if (inRange && !hasTargetInRange)
            attackDelayRemaining = initialAttackDelay;

        hasTargetInRange = inRange;

        if (!inRange)
            return;

        attackDelayRemaining -= Time.deltaTime;

        if (attackDelayRemaining <= 0f)
            stateMachine.ChangeState(attackState);
    }

    public void OnIdleExit() { }

    // =========================================================
    // ATTACK
    // =========================================================

    public void OnAttackEnter()
    {
        phase = Phase.Attack;

        isAttacking =
            puffshroomController != null &&
            HasZombieInRange() &&
            puffshroomController.Shoot();

        if (!isAttacking)
            attackDelayRemaining = retryDelay;
    }

    public void OnAttackUpdate()
    {
        if (!isAttacking)
            stateMachine.ChangeState(idleState);
    }

    public void OnAttackExit()
    {
        isAttacking = false;
    }

    private void HandleShootFinished()
    {
        if (phase != Phase.Attack)
            return;

        attackDelayRemaining = initialAttackDelay;
        stateMachine.ChangeState(idleState);
    }

    // =========================================================
    // SPAWN PROJECTILE
    // =========================================================

    private void HandleFire()
    {
        if (phase != Phase.Attack || !HasZombieInRange())
            return;

        if (bulletPrefab == null || ProjectilePoolManager.Instance == null)
        {
            Debug.LogError("[Puffshroom] Thiếu bulletPrefab hoặc ProjectilePoolManager!", this);
            return;
        }

        Transform spawnPoint = muzzle != null ? muzzle : transform;

        GameObject bullet = ProjectilePoolManager.Instance.GetProjectile(
            bulletPrefab,
            spawnPoint.position,
            spawnPoint.rotation,
            projectileParent);

        if (bullet == null)
            return;

        BulletMovement movement = bullet.GetComponent<BulletMovement>();
        if (movement == null)
        {
            Debug.LogError("[Puffshroom] Bullet Prefab thiếu BulletMovement!", bullet);
            ProjectilePoolManager.Instance.ReturnToPool(bullet);
            return;
        }

        BulletData bulletData = bullet.GetComponent<BulletData>();
        if (bulletData != null && plantData != null)
            bulletData.SetUpDataBullet(plantData.damagePerHit);

        movement.StartFlying();
    }
}