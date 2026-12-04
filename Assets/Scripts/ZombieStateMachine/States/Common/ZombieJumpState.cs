
using UnityEngine;

/// <summary>
/// Đang nhảy:
/// - Tắt collider nhận damage.
/// - Không tấn công.
/// - Xóa zombie khỏi CampaignZombieBoardRegistry.
///
/// Nhảy xong:
/// - Đăng ký zombie trở lại lane.
/// - Bật lại collider nhận damage.
/// - Đi bộ tiếp và bỏ qua cây vừa nhảy qua.
/// </summary>
public class ZombieJumpState : ZombieState
{
    private readonly PoleVaultingZombieReanim pole;
    private readonly TriggerAttackZombie attackTrigger;
    private readonly float walkSpeedAfterJump;
    private readonly Collider2D[] hitColliders;

    private GameObject vaultedPlant;

    // Đảm bảo chỉ đăng ký lại một lần khi tiếp đất.
    private bool hasRegisteredBackToBoard;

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

        hasRegisteredBackToBoard = false;

        // Tắt collider nhận damage khi bắt đầu nhảy.
        SetHitCollidersEnabled(false);

        // Xóa zombie khỏi danh sách zombie của lane.
        // Khi đang nhảy, Peashooter sẽ không thể tìm thấy zombie này.
        CampaignZombieBoardRegistry registry =
            CampaignZombieBoardRegistry.Instance;

        if (registry != null)
        {
            registry.UnregisterZombieFromBoard(pole.transform.parent.GetComponent<CampaignZombie>());
        }

        // Bắt đầu animation nhảy.
        pole.Jump();
    }

    public override void Update()
    {
        if (zombie.IsDeadOrDying)
            return;

        // Vẫn đang nhảy thì chưa làm gì thêm.
        if (pole.IsJumping)
            return;

        // Đã tiếp đất: đăng ký zombie trở lại board.
        RegisterZombieBackToBoard();

        // Chuyển sang trạng thái đi bộ.
        stateMachine.ChangeState(new ZombieWalkState(
            zombie,
            stateMachine,
            attackTrigger,
            walkSpeedAfterJump,
            vaultedPlant
        ));
    }

    public override void Exit()
    {
        // Bật lại collider nhận damage.
        SetHitCollidersEnabled(true);

        // Cập nhật lại cây mục tiêu sau khi nhảy.
        attackTrigger.RecalculateTargetPlant();
    }

    /// <summary>
    /// Đăng ký zombie trở lại Registry sau khi tiếp đất.
    /// LaneIndex của zombie được Registry sử dụng để xác định lane.
    /// </summary>
    private void RegisterZombieBackToBoard()
    {
        if (hasRegisteredBackToBoard)
            return;

        hasRegisteredBackToBoard = true;

        CampaignZombieBoardRegistry registry =
            CampaignZombieBoardRegistry.Instance;

        if (registry == null)
        {
            Debug.LogWarning(
                "CampaignZombieBoardRegistry không tồn tại. " +
                "Không thể đăng ký Pole Vaulting Zombie trở lại board.",
                pole
            );

            return;
        }

        bool registered = registry.RegisterZombieEnteredBoard(pole.transform.parent.GetComponent<CampaignZombie>());

        if (registered)
        {
           
        }
        else
        {
            
        }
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
