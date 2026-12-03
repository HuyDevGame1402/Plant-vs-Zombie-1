using UnityEngine;

/// <summary>
/// Chạy nhanh khi còn gậy. Gặp cây -> nhảy. Mất gậy giữa chừng -> đi bộ.
/// </summary>
public class ZombieRunState : ZombieWalkState
{
    private readonly PoleVaultingZombieReanim pole;
    private readonly float walkSpeedAfterJump;
    private readonly Collider2D[] hitColliders;

    public ZombieRunState(
        PoleVaultingZombieReanim zombie,
        ZombieStateMachine stateMachine,
        TriggerAttackZombie attackTrigger,
        float runSpeed,
        float walkSpeedAfterJump,
        Collider2D[] hitColliders)
        : base(zombie, stateMachine, attackTrigger, runSpeed)
    {
        pole = zombie;
        this.walkSpeedAfterJump = walkSpeedAfterJump;
        this.hitColliders = hitColliders;
    }

    public override void Update()
    {
        if (pole.IsDeadOrDying)
            return;

        // Mất gậy trước khi gặp cây (rụng đầu...) -> về đi bộ thường.
        if (!pole.HasPole)
        {
            stateMachine.ChangeState(new ZombieWalkState(
                pole, stateMachine, attackTrigger, walkSpeedAfterJump));
            return;
        }

        base.Update();
    }

    protected override void OnTargetDetected(GameObject target)
    {
        if (pole.HasPole)
        {
            stateMachine.ChangeState(new ZombieJumpState(
                pole, stateMachine, attackTrigger, walkSpeedAfterJump, hitColliders));
        }
        else
        {
            stateMachine.ChangeState(CreateAttackState());
        }
    }
}