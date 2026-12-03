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
    }

    private void InitializeStateMachine()
    {
        stateMachine.Initialize(CreateInitialState());
        initialized = true;
    }

    // Zombie đặc biệt override hàm này để đổi state khởi đầu.
    protected virtual ZombieState CreateInitialState()
    {
        return new ZombieWalkState(zombie, stateMachine, attackTrigger, moveSpeed);
    }
}