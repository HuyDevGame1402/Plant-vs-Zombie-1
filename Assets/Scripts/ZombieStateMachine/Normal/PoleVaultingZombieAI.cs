using UnityEngine;

public class PoleVaultingZombieAI : NormalZombieAI
{
    [Header("Pole Vaulting")]
    [SerializeField] private float runSpeed = 0.5f;

    [Tooltip("Collider nhận damage của zombie, sẽ tắt khi nhảy. KHÔNG kéo attack trigger vào đây.")]
    [SerializeField] private Collider2D[] hitColliders;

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
}
