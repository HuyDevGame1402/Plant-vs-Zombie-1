
using UnityEngine;

public class PoleVaultingZombieAI : NormalZombieAI
{
    [Header("Pole Vaulting")]
    [SerializeField] private float runSpeed = 0.5f;

    [Tooltip("Collider nhận damage của zombie, sẽ tắt khi nhảy.")]
    [SerializeField] private Collider2D[] hitColliders;

    [Header("Jump Detection")]
    [SerializeField] private TriggerJumpZombie jumpTrigger;

    public bool IsJumping()
    {
        PoleVaultingZombieReanim pole =
            zombie as PoleVaultingZombieReanim;

        return pole != null && pole.IsJumping;
    }

    protected override ZombieState CreateInitialState()
    {
        PoleVaultingZombieReanim pole =
            zombie as PoleVaultingZombieReanim;

        if (pole == null)
        {
            Debug.LogError(
                "PoleVaultingZombieAI cần PoleVaultingZombieReanim.",
                this
            );

            return base.CreateInitialState();
        }

        if (jumpTrigger == null && attackTrigger != null)
        {
            jumpTrigger =
                attackTrigger.GetComponent<TriggerJumpZombie>();
        }

        if (jumpTrigger == null)
        {
            Debug.LogError(
                "Không tìm thấy TriggerJumpZombie trên attack trigger object.",
                this
            );
        }

        return new ZombieRunState(
            pole,
            stateMachine,
            attackTrigger,
            jumpTrigger,
            runSpeed,
            moveSpeed,
            hitColliders
        );
    }

    public void LogicDie()
    {
        if (IsJumping())
        {
            gameObject.SetActive(false);
        }
        else
        {
            PoleVaultingZombieReanim pole =
                zombie as PoleVaultingZombieReanim;

            pole.DieBoom();
        }
    }
}
