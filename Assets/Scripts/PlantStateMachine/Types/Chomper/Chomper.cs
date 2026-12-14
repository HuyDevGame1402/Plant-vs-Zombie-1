using UnityEngine;
using PlantReanimation.Controllers.Chomper;

public class Chomper : Plant, IIdle, IAttack, IChew, ISwallow
{
    public enum Phase { Idle, Attack, Chew, Swallow }

    [Header("References")]
    [SerializeField] private ChomperController chomperController;

    [Header("Timing (giây)")]
    [SerializeField, Min(0f)] private float chewDuration = 40f;
    [SerializeField, Min(0.01f)] private float retryDelay = 0.2f;

    [Header("Test")]
    [SerializeField] private KeyCode testKey = KeyCode.T;
    [SerializeField, Min(0f)] private float testChewDuration = 5f;

    [Header("Runtime (Read Only)")]
    [SerializeField] private Phase phase;
    [SerializeField] private float chewRemaining;
    [SerializeField] private CampaignZombie currentTarget;
    [SerializeField] private bool isTestRun;

    [SerializeField] private PlantAttackTrigger attackTrigger;

    private IdleState idleState;
    private AttackState attackState;
    private ChewState chewState;
    private SwallowState swallowState;

    private bool statesInitialized;
    private bool actionFailed;
    private float retryRemaining;

    // =========================================================
    // UNITY LIFECYCLE
    // =========================================================

    protected override void Awake()
    {
        base.Awake();
    }

    private void OnEnable()
    {
        if (chomperController != null)
        {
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
        actionFailed = chomperController == null || !chomperController.PlayBite();
    }

    public void OnAttackUpdate()
    {
        // Không chuyển state ngay trong Enter, xử lý lỗi ở đây.
        if (!actionFailed)
            return;

        retryRemaining = retryDelay;
        stateMachine.ChangeState(idleState);
    }

    public void OnAttackExit() { }

    private void HandleBiteCompleted()
    {
        if (phase != Phase.Attack)
            return;

        // Zombie chết hoặc rời vùng trước khi ngoạm xong => cắn hụt.
        if (!isTestRun && !attackTrigger.CanReach(currentTarget, laneIndex))
        {
            stateMachine.ChangeState(idleState);
            return;
        }

        // TODO: xử lý ăn/gây damage lên currentTarget tại đây.
        // Lưu ý currentTarget có thể null khi test.

        stateMachine.ChangeState(chewState);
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