using PvZ.Data;
using UnityEngine;
using PlantReanimation.Controllers.Chomper;

public class Chomper : Plant, IIdle, IAttack, IChew, ISwallow
{
    public enum Phase { Idle, Attack, Chew, Swallow }

    [Header("References")]
    [SerializeField] private ChomperController chomperController;
    [SerializeField] private ChomperAttackTrigger attackTrigger;

    [Header("Timing (giây)")]
    [SerializeField, Min(0f)] private float chewDuration = 40f;
    [SerializeField, Min(0f)] private float attackCooldown = 1f;
    [SerializeField, Min(0.01f)] private float retryDelay = 0.2f;

    [Header("Test")]
    [SerializeField] private KeyCode testKey = KeyCode.T;
    [SerializeField, Min(0f)] private float testChewDuration = 5f;

    [Header("Runtime (Read Only)")]
    [SerializeField] private Phase phase;
    [SerializeField] private float chewRemaining;
    [SerializeField] private CampaignZombie currentTarget;
    [SerializeField] private bool isTestRun;

    private IdleState idleState;
    private AttackState attackState;
    private ChewState chewState;
    private SwallowState swallowState;

    private bool statesInitialized;
    private bool actionFailed;
    private float retryRemaining;
    private bool swallowedTarget; // cú ngoạm vừa rồi có nuốt được không
    private bool targetHadPole; // mục tiêu còn cầm sào lúc bắt đầu cắn

    // =========================================================
    // UNITY LIFECYCLE
    // =========================================================

    protected override void Awake()
    {
        base.Awake();

        if (attackTrigger == null)
            attackTrigger = GetComponent<ChomperAttackTrigger>();

        if (attackTrigger == null)
            Debug.LogError("[Chomper] Chưa gán ChomperAttackTrigger!", this);

        if (plantData == null)
            Debug.LogError("[Chomper] Chưa gán PlantData của Chomper!", this);
    }

    private void OnEnable()
    {
        if (chomperController != null)
        {
            chomperController.BiteHit += HandleBiteHit;
            chomperController.BiteCompleted += HandleBiteCompleted;
            chomperController.SwallowCompleted += HandleSwallowCompleted;
        }
        else
        {
            Debug.LogError("[Chomper] Chưa gán ChomperController!", this);
        }

        // Cây được bật lại (ví dụ lấy từ pool).
        if (statesInitialized)
            stateMachine.ChangeState(idleState);
    }

    private void OnDisable()
    {
        if (chomperController == null)
            return;

        chomperController.BiteHit -= HandleBiteHit;
        chomperController.BiteCompleted -= HandleBiteCompleted;
        chomperController.SwallowCompleted -= HandleSwallowCompleted;
    }

    protected override void Update()
    {
        // Chỉ nhận phím test khi đang Idle.
        if (statesInitialized && phase == Phase.Idle && Input.GetKeyDown(testKey))
            StartAttack(attackTrigger.FindNearest(laneIndex), true);

        base.Update();
    }

    protected override void InitializeStates()
    {
        idleState = new IdleState(this, this);
        attackState = new AttackState(this, this);
        chewState = new ChewState(this);
        swallowState = new SwallowState(this);

        statesInitialized = true;
        stateMachine.ChangeState(idleState);
    }

    private void StartAttack(CampaignZombie target, bool testRun)
    {
        currentTarget = target;   // khi test có thể là null
        isTestRun = testRun;

        PoleVaultingZombieReanim pole = GetPole(target);
        targetHadPole = pole != null && pole.HasPole;

        stateMachine.ChangeState(attackState);
    }

    // =========================================================
    // IDLE
    // =========================================================

    public void OnIdleEnter()
    {
        phase = Phase.Idle;
        currentTarget = null;
        isTestRun = false;
        actionFailed = false;
        chewRemaining = 0f;

        if (chomperController == null)
            return;

        chomperController.gameObject.SetActive(true);
        chomperController.PlayIdle();
    }

    public void OnIdleUpdate()
    {
        if (retryRemaining > 0f)
        {
            retryRemaining -= Time.deltaTime;
            return;
        }

        if (attackTrigger == null || plantData == null)
            return;

        CampaignZombie target = attackTrigger.FindNearest(laneIndex);

        if (target != null)
            StartAttack(target, false);
    }

    public void OnIdleExit() { }

    // =========================================================
    // ATTACK (cắn)
    // =========================================================

    public void OnAttackEnter()
    {
        phase = Phase.Attack;
        swallowedTarget = false;
        actionFailed = chomperController == null || !chomperController.PlayBite();
    }

    public void OnAttackUpdate()
    {
        // Không chuyển state ngay trong Enter, xử lý lỗi ở đây.
        if (actionFailed)
            ReturnToIdle(retryDelay);
    }

    public void OnAttackExit() { }

    // Đúng lúc hàm đóng lại: gây damage / nuốt.
    private void HandleBiteHit()
    {
        if (phase != Phase.Attack || isTestRun)
            return;

        // Cắn hụt: zombie chết, rời vùng, đang nhảy hoặc đã nhảy qua.
        if (!attackTrigger.CanReach(currentTarget, laneIndex) || HasVaulted(currentTarget))
            return;

        ZombieHealthRuntime health = ChomperAttackTrigger.GetHealth(currentTarget);
        bool edible = health.Stats != null && health.Stats.canBeEatenByChomper;

        // Nuốt được và sát thương đặc biệt đủ kết liễu.
        if (edible && plantData.damageSpecialAmount >= GetTotalHealth(health))
        {
            Swallow(health);
            swallowedTarget = true;
            return;
        }

        health.ApplyDamage(edible
            ? plantData.damageSpecialAmount
            : plantData.damagePerHit);
    }

    // Animation cắn chạy xong: chỉ quyết định state tiếp theo.
    private void HandleBiteCompleted()
    {
        if (phase != Phase.Attack)
            return;

        if (isTestRun || swallowedTarget)
            stateMachine.ChangeState(chewState);
        else
            ReturnToIdle(attackCooldown);
    }

    private void ReturnToIdle(float delay)
    {
        retryRemaining = delay;
        stateMachine.ChangeState(idleState);
    }

    private static int GetTotalHealth(ZombieHealthRuntime health)
    {
        int total = health.CurrentBodyHealth;

        for (int i = 0; i < health.ArmorCount; i++)
            total += health.GetArmorHealth(i);

        return total;
    }

    // Zombie biến mất vào miệng cây, không chạy animation chết.
    private void Swallow(ZombieHealthRuntime health)
    {
        health.ApplyDamage(plantData.damageSpecialAmount, false, false, true);
        currentTarget = null;
    }

    private static PoleVaultingZombieReanim GetPole(CampaignZombie zombie)
    {
        return zombie != null
            ? zombie.GetComponentInChildren<PoleVaultingZombieReanim>()
            : null;
    }

    private bool HasVaulted(CampaignZombie zombie)
    {
        PoleVaultingZombieReanim pole = GetPole(zombie);

        return pole != null && (pole.IsJumping || (targetHadPole && !pole.HasPole));
    }

    // =========================================================
    // CHEW (nhai)
    // =========================================================

    public void OnChewEnter()
    {
        phase = Phase.Chew;
        chewRemaining = isTestRun ? testChewDuration : chewDuration;

        if (chomperController != null)
            chomperController.PlayChew();
    }

    public void OnChewUpdate()
    {
        chewRemaining -= Time.deltaTime;

        if (chewRemaining > 0f)
            return;

        chewRemaining = 0f;
        stateMachine.ChangeState(swallowState);
    }

    public void OnChewExit() { }

    // =========================================================
    // SWALLOW (nuốt)
    // =========================================================

    public void OnSwallowEnter()
    {
        phase = Phase.Swallow;
        actionFailed = chomperController == null || !chomperController.PlaySwallow();
    }

    public void OnSwallowUpdate()
    {
        if (actionFailed)
            stateMachine.ChangeState(idleState);
    }

    public void OnSwallowExit() { }

    private void HandleSwallowCompleted()
    {
        if (phase == Phase.Swallow)
            stateMachine.ChangeState(idleState);
    }
}