public class SleepState : IPlantState
{
    private readonly ISleep sleep;

    public SleepState(ISleep sleep)
    {
        this.sleep = sleep;
    }

    public void Enter() => sleep.OnSleepEnter();
    public void Update() => sleep.OnSleepUpdate();
    public void Exit() => sleep.OnSleepExit();
}