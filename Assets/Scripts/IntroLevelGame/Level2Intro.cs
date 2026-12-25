using System.Collections;
using UnityEngine;

public class Level2Intro : MonoBehaviour, ILevelIntro
{
    [Header("Intro Camera & Environment")]
    [SerializeField] private CameraIntroController cameraIntroController;

    [SerializeField] private LevelSodRollMover sodRollMoverLane1;
    [SerializeField] private LevelSodRollMover sodRollMoverLane3;

    [SerializeField] private LevelSodRollAnimation grassAnimation;

    [SerializeField] private float debrisSettleDelay = 0.3f;

    [SerializeField] private GameObject guiGameSelect;
    [SerializeField] private GameObject imageBgText;
    [SerializeField] private GameObject[] arrayText = new GameObject[11];
    [SerializeField] private GameObject menuGUI;
    [SerializeField] private GameObject sunGUI;

    [SerializeField] private int plantSunCount = 0;


    [SerializeField] private ButtonSelectPlant buttonSelectPeashooer;

    [SerializeField] private GameObject lawn1, lawn2, lawn3;

    [Header("Zombie wave Start")]
    [SerializeField] private GameObject spawnWaveZombie;
    [SerializeField] private GameObject loaderbarZombieGUI;

    [SerializeField] private bool isStartGame;

    public IEnumerator PlayIntro()
    {
        ListPlantSelectManager.Instance.SetIsSelecting(false);
        spawnWaveZombie.GetComponent<CampaignWaveSpawner>().debugSkipInitialCountdown = true;
        grassAnimation.grassType =
            LevelSodRollAnimation.GrassType.Sod3Row;

        grassAnimation.BuildSprites();
        grassAnimation.BuildStatic();
        grassAnimation.Apply(0f);

        buttonSelectPeashooer.SetIsLockedPlant(true);

        yield return StartCoroutine(
            cameraIntroController.PlayCameraIntro()
        );

        if (sodRollMoverLane1 != null &&
            sodRollMoverLane3 != null)
        {
            sodRollMoverLane1.Play();
            sodRollMoverLane3.Play();

            yield return new WaitUntil(
                () => sodRollMoverLane1.IsFinished &&
                      sodRollMoverLane3.IsFinished
            );

            if (debrisSettleDelay > 0f)
                yield return new WaitForSeconds(debrisSettleDelay);
        }

        lawn1.SetActive(true);
        lawn2.SetActive(true);
        lawn3.SetActive(true);

        guiGameSelect.SetActive(true);
        imageBgText.SetActive(true);
        arrayText[0].SetActive(true);
        menuGUI.SetActive(true);

        CreatePlantManager manager = CreatePlantManager.Instance;

        if (manager == null)
        {
            Debug.LogError("CreatePlantManager chưa được khởi tạo!");
            yield break;
        }

        SunMoneyManager sunManager = SunMoneyManager.Instance;

        if (sunManager == null)
        {
            Debug.LogError("SunMoneyManager chưa được khởi tạo!");
            yield break;
        }

        manager.OnCreatedPlantEvent += HandlePlantCreated;
        sunManager.OnSunMoneyChanged += HandleSunMoneyChanged;

        try
        {
            // Chờ click chọn cây lần 2 và trồng đủ 2 Peashooter
            yield return new WaitUntil(
                () => plantSunCount >= 3
            );
        }
        finally
        {
            manager.OnCreatedPlantEvent -= HandlePlantCreated;
            //sunManager.OnSunMoneyChanged -= HandleSunMoneyChanged;
        }
    }
    private void HandlePlantCreated()
    {
        plantSunCount++;

        switch (plantSunCount)
        {
            case 1:
                OnPlantedFirstSun();
                break;

            case 2:
                OnPlantedSecondSun();
                break;

            case 3:
                OnPlantedThirdSun();
                break;

            default:
                OnPlantedAdditionalplantSunCount();
                break;
        }
    }
    private void OnPlantedFirstSun()
    {
        arrayText[0].SetActive(false);
        arrayText[1].SetActive(true);
        sunGUI.SetActive(true);
    }

    private void OnPlantedSecondSun()
    {
        arrayText[1].SetActive(false);
        arrayText[2].SetActive(true);
        arrayText[3].SetActive(true);
    }

    private void OnPlantedThirdSun()
    {
        arrayText[2].SetActive(false);
        arrayText[3].SetActive(false);
        imageBgText.SetActive(false);
        buttonSelectPeashooer.SetIsLockedPlant(false);
        CheckSpawnZombieWave();
    }

    private void OnPlantedAdditionalplantSunCount()
    {

    }

    private void HandleSunMoneyChanged(int sunMoney)
    {
        CheckSpawnZombieWave();
    }
    private void CheckSpawnZombieWave()
    {
        if (isStartGame)
            return;
        if (plantSunCount >= 3 &&
            SunMoneyManager.Instance.SunMoney >= 100)
        {
            isStartGame = true;
            SunMoneyManager.Instance.OnSunMoneyChanged -= HandleSunMoneyChanged;
            Debug.Log("Spawn Zombie Wave!");

            spawnWaveZombie.gameObject.SetActive(true);
            spawnWaveZombie.GetComponent<CampaignWaveSpawner>().StartSpawning();
            loaderbarZombieGUI.SetActive(true);
        }
    }
}
