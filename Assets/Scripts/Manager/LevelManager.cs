using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Linq;

public class LevelManager : MonoBehaviour
{
    public static LevelManager Instance { get; private set; }

    [Header("Level")]
    [SerializeField] private int currentLevel;
    public int CurrentLevel => currentLevel;

    [Header("Level Configurations")]
    [SerializeField] private List<LevelPlantConfig> levelPlantConfigs;

    [Header("Intro")]
    [SerializeField] private int[] introLevels;
    [SerializeField] private IntroManager introManager;

    [Header("Mini Boss Levels and Final Boss Levels")]
    [SerializeField] private int[] bossLevels;
    [SerializeField] private BossSetupManager setupBossLevelManager;

    private void Awake()
    {
        Instance = this;

        if(LevelSceneManager.Instance != null)
        {
            currentLevel = LevelSceneManager.Instance.levelSelect;
        }
        else
        {
           Debug.LogWarning("LevelSceneManager.Instance is null. Using default currentLevel.");
        }

        if(introManager != null)
        {
            introManager.SetupMapBase(currentLevel);
        }
    }

    private void Start()
    {
        StartLevel();
    }

    public void StartLevel()
    {
        StartCoroutine(InitializeLevel());
    }

    private IEnumerator InitializeLevel()
    {
        InitializePlants();

        if (IsIntroLevel())
        {
            yield return introManager.PlayIntro(currentLevel);
        }

        if (IsInBossLevel())
        {
            yield return setupBossLevelManager.PlaySetupBossLevel(currentLevel);
        }

        StartGameplay();
    }

    private void InitializePlants()
    {
        LevelPlantConfig config = levelPlantConfigs
            .FirstOrDefault(x => x != null && x.level == currentLevel);

        if (config != null && config.useFixedPlants)
        {
            ListPlantSelectManager.Instance.SetFixedPlants(
                config.fixedPlants
            );
        }
        else
        {
            ListPlantSelectManager.Instance.LoadSelectedPlants();
        }
    }

    public bool IsIntroLevel()
    {
        return introLevels.Contains(currentLevel);
    }

    public bool IsInBossLevel()
    {
        return bossLevels.Contains(currentLevel);
    }

    private void StartGameplay()
    {
        // Bắt đầu gameplay
    }
}
