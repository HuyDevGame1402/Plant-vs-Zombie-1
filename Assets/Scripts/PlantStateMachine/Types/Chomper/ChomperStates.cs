public interface IChew
{
    void OnChewEnter();
    void OnChewUpdate();
    void OnChewExit();
}

public interface ISwallow
{
    void OnSwallowEnter();
    void OnSwallowUpdate();
    void OnSwallowExit();
}

public class ChewState : IPlantState
{
    private readonly IChew chew;

    public ChewState(IChew chew)
    {
        this.chew = chew;
    }

    public void Enter() => chew.OnChewEnter();
    public void Update() => chew.OnChewUpdate();
    public void Exit() => chew.OnChewExit();
}

public class SwallowState : IPlantState
{
    private readonly ISwallow swallow;

    public SwallowState(ISwallow swallow)
    {
        this.swallow = swallow;
    }

    public void Enter() => swallow.OnSwallowEnter();
    public void Update() => swallow.OnSwallowUpdate();
    public void Exit() => swallow.OnSwallowExit();
}