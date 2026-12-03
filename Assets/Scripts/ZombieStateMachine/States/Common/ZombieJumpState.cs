using UnityEngine;

/// <summary>
/// Đang nhảy: tắt collider nhận damage, không tấn công.
/// Nhảy xong: bật lại collider, đi bộ tiếp và BỎ QUA cây vừa nhảy qua.
/// </summary>
public class ZombieJumpState : ZombieState
{
    private readonly PoleVaultingZombieReanim pole;
    private readonly TriggerAttackZombie attackTrigger;
    private readonly float walkSpeedAfterJump;
    private readonly Collider2D[] hitColliders;

    private GameObject vaultedPlant;

    public ZombieJumpState(
        PoleVaultingZombieReanim zombie,
        ZombieStateMachine stateMachine,
        TriggerAttackZombie attackTrigger,
        float walkSpeedAfterJump,
        Collider2D[] hitColliders)
        : base(zombie, stateMachine)
    {
        pole = zombie;
        this.attackTrigger = attackTrigger;
        this.walkSpeedAfterJump = walkSpeedAfterJump;
        this.hitColliders = hitColliders;
    }

    public override void Enter()
    {
        // Ghi nhớ cây đang nhảy qua.
        vaultedPlant = attackTrigger.CurrentTargetPlant;

        SetHitCollidersEnabled(false);
        pole.Jump();
    }

    public override void Update()
    {
        if (zombie.IsDeadOrDying)
            return;

        if (pole.IsJumping)
            return;

        stateMachine.ChangeState(new ZombieWalkState(
            zombie, stateMachine, attackTrigger, walkSpeedAfterJump, vaultedPlant));
    }

    public override void Exit()
    {
        SetHitCollidersEnabled(true);
        attackTrigger.RecalculateTargetPlant();
    }

    private void SetHitCollidersEnabled(bool enabled)
    {
        if (hitColliders == null)
            return;

        foreach (Collider2D c in hitColliders)
        {
            if (c != null)
                c.enabled = enabled;
        }
    }
}