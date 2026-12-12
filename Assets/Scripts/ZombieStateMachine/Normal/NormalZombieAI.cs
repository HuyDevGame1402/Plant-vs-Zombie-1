using UnityEngine;

public class NormalZombieAI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] protected BaseZombieReanim zombie;
    [SerializeField] protected TriggerAttackZombie attackTrigger;

    [Header("Movement")]
    [SerializeField] protected float moveSpeed = 0.3f;

    protected ZombieStateMachine stateMachine;
    private bool initialized;
    private float effectTimeRemaining;
    private float movementMultiplier = 1f;
    private float animationMultiplier = 1f;
    private bool frozenTint;

    protected virtual void Awake()
    {
        if (zombie == null)
            zombie = GetComponent<BaseZombieReanim>();

        if (attackTrigger == null)
            attackTrigger = GetComponentInChildren<TriggerAttackZombie>();

        stateMachine = new ZombieStateMachine();
    }

    private void Update()
    {
        if (!initialized)
        {
            if (zombie == null || !zombie.IsReady || attackTrigger == null)
                return;

            InitializeStateMachine();
            return;
        }

        if (zombie.IsDeadOrDying)
            return;

        stateMachine.Update();
        UpdateTimedEffect();
    }
    public void ApplySlowEffect(float movementRate, float animationRate, float duration, bool freeze = false)
    {
        movementMultiplier = Mathf.Clamp01(movementRate);
        animationMultiplier = Mathf.Clamp01(animationRate);
        frozenTint = freeze;
        if (duration <= 0f)
        {
            effectTimeRemaining = 0f;
            movementMultiplier = 1f;
            animationMultiplier = 1f;
            frozenTint = false;
        }
        else if (duration > effectTimeRemaining)
        {
            effectTimeRemaining = duration;
        }
        ApplyEffectValues();
    }
    private void UpdateTimedEffect()
    {
        if (effectTimeRemaining <= 0f) return;
        effectTimeRemaining -= Time.deltaTime;
        if (effectTimeRemaining > 0f) return;
        effectTimeRemaining = 0f;
        movementMultiplier = 1f;
        animationMultiplier = 1f;
        frozenTint = false;
        ApplyEffectValues();
    }
    private void ApplyEffectValues()
    {
        if (zombie == null) return;
        zombie.SetSpeedMultipliers(movementMultiplier, animationMultiplier);
        zombie.SetFrozenTint(frozenTint);
    }

    private void InitializeStateMachine()
    {
        stateMachine.Initialize(CreateInitialState());
        initialized = true;
        ApplyEffectValues();
    }

    // Zombie đặc biệt override hàm này để đổi state khởi đầu.
    protected virtual ZombieState CreateInitialState()
    {
        return new ZombieWalkState(zombie, stateMachine, attackTrigger, moveSpeed);
    }
}