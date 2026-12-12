using UnityEngine;
using PvZ.Data;

public class ZombieWalkState : ZombieState
{
    protected readonly TriggerAttackZombie attackTrigger;
    protected readonly float moveSpeed;

    // Cây vừa nhảy qua: bỏ qua cho tới khi nó ra khỏi vùng tấn công.
    private GameObject ignoredTarget;

    public ZombieWalkState(
        BaseZombieReanim zombie,
        ZombieStateMachine stateMachine,
        TriggerAttackZombie attackTrigger,
        float moveSpeed,
        GameObject ignoredTarget = null)
        : base(zombie, stateMachine)
    {
        this.attackTrigger = attackTrigger;
        this.moveSpeed = moveSpeed;
        this.ignoredTarget = ignoredTarget;
    }

    public override void Enter()
    {
        zombie.SetAnimationSpeed(1f);
        zombie.SetWalkMotionSpeed(moveSpeed);
        zombie.Walk();
    }

    public override void Update()
    {
        if (zombie.IsDeadOrDying)
            return;

        GameObject target = attackTrigger.CurrentTargetPlant;

        if (ignoredTarget != null)
        {
            if (target == ignoredTarget)
                target = null;          // vẫn là cây đã nhảy qua -> bỏ qua
            else
                ignoredTarget = null;   // cây đó đã ra khỏi vùng -> hết bỏ qua
        }

        if (IsValidTarget(target))
        {
            OnTargetDetected(target);
            return;
        }

        if (zombie.HasGroundMotion)
            return;

        zombie.transform.position += Vector3.left * moveSpeed * zombie.MovementSpeedMultiplier * Time.deltaTime;
    }

    protected virtual void OnTargetDetected(GameObject target)
    {
        stateMachine.ChangeState(CreateAttackState());
    }

    protected ZombieState CreateAttackState()
    {
        return new ZombieAttackState(
            zombie,
            stateMachine,
            attackTrigger,
            moveSpeed,
            GetZombieStats());
    }

    private ZombieStatsAsset GetZombieStats()
    {
        CampaignZombie campaignZombie = zombie.GetComponentInParent<CampaignZombie>();
        if (campaignZombie == null)
            campaignZombie = zombie.GetComponentInChildren<CampaignZombie>();

        return campaignZombie != null ? campaignZombie.ZombieDatabase : null;
    }

    private bool IsValidTarget(GameObject target)
    {
        if (target == null || !target.activeInHierarchy)
            return false;

        PlantHealth health = target.GetComponent<PlantHealth>();
        return health != null && health.IsAlive();
    }
}