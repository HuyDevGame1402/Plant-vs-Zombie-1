using UnityEngine;

public class PoleVaultingZombieAI : NormalZombieAI
{
    [Header("Pole Vaulting")]
    [SerializeField] private float runSpeed = 0.5f;

    [Tooltip("Collider nhận damage của zombie, sẽ tắt khi nhảy. KHÔNG kéo attack trigger vào đây.")]
    [SerializeField] private Collider2D[] hitColliders;

    /// <summary>
    /// True nếu zombie đang trong animation nhảy sào, false nếu không nhảy.
    /// </summary>
    public bool IsJumping()
    {
        PoleVaultingZombieReanim pole = zombie as PoleVaultingZombieReanim;

        return pole != null && pole.IsJumping;
    }

    protected override ZombieState CreateInitialState()
    {
        PoleVaultingZombieReanim pole = zombie as PoleVaultingZombieReanim;

        if (pole == null)
        {
            Debug.LogError("PoleVaultingZombieAI cần PoleVaultingZombieReanim.", this);
            return base.CreateInitialState();
        }

        // moveSpeed (0.3) là tốc độ đi bộ sau khi nhảy.
        return new ZombieRunState(
            pole,
            stateMachine,
            attackTrigger,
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
            PoleVaultingZombieReanim pole = zombie as PoleVaultingZombieReanim;
            pole.DieBoom();
        }
    }
}