
using UnityEngine;

/// <summary>
/// Chạy nhanh khi còn gậy.
/// Gặp bất kỳ Plant cùng lane -> nhảy.
/// Mất gậy giữa chừng -> đi bộ.
/// </summary>
public class ZombieRunState : ZombieWalkState
{
    private readonly PoleVaultingZombieReanim pole;
    private readonly TriggerJumpZombie jumpTrigger;
    private readonly float walkSpeedAfterJump;
    private readonly Collider2D[] hitColliders;

    public ZombieRunState(
        PoleVaultingZombieReanim zombie,
        ZombieStateMachine stateMachine,
        TriggerAttackZombie attackTrigger,
        TriggerJumpZombie jumpTrigger,
        float runSpeed,
        float walkSpeedAfterJump,
        Collider2D[] hitColliders)
        : base(zombie, stateMachine, attackTrigger, runSpeed)
    {
        pole = zombie;
        this.jumpTrigger = jumpTrigger;
        this.walkSpeedAfterJump = walkSpeedAfterJump;
        this.hitColliders = hitColliders;
    }

    public override void Update()
    {
        if (pole.IsDeadOrDying)
            return;

        // Mất gậy -> chuyển sang đi bộ thường.
        if (!pole.HasPole)
        {
            stateMachine.ChangeState(new ZombieWalkState(
                pole,
                stateMachine,
                attackTrigger,
                walkSpeedAfterJump
            ));

            return;
        }

        // ƯU TIÊN KIỂM TRA NHẢY:
        // Bất kỳ Plant cùng lane đều kích hoạt nhảy.
        // Không phụ thuộc CurrentTargetPlant.
        // Không phụ thuộc PotatoMine.CanBeAttacked.
        if (jumpTrigger != null && jumpTrigger.HasPlantInRange())
        {
            stateMachine.ChangeState(new ZombieJumpState(
                pole,
                stateMachine,
                attackTrigger,
                walkSpeedAfterJump,
                hitColliders
            ));

            return;
        }

        // Không có Plant để nhảy -> xử lý logic chạy bình thường.
        base.Update();
    }

    protected override void OnTargetDetected(GameObject target)
    {
        if (pole.HasPole)
        {
            stateMachine.ChangeState(new ZombieJumpState(
                pole,
                stateMachine,
                attackTrigger,
                walkSpeedAfterJump,
                hitColliders
            ));
        }
        else
        {
            stateMachine.ChangeState(CreateAttackState());
        }
    }
}
