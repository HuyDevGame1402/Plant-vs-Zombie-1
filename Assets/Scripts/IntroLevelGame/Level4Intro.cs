using UnityEngine;
using System.Collections;

public class Level4Intro : MonoBehaviour, ILevelIntro
{

    [Header("Intro Camera & Environment")]
    [SerializeField] private CameraIntroController cameraIntroController;
    [SerializeField] private LevelSodRollAnimation grassAnimation;
    [SerializeField] private GameObject sprite3Lane;
    [SerializeField] private GameObject sprite5Lane;

    [Header("Ready Set Plant Animation")]
    [SerializeField] private ReadySetPlantAnimation readySetPlantAnimation;

    [Header("UI")]
    [SerializeField] private GameObject guiGameSelect;
    [SerializeField] private GameObject moneyGUISelect;
    [SerializeField] private GameObject plantSelect;
    [SerializeField] private GameObject settingGUI;

    [Header("Zombie wave Start")]
    [SerializeField] private GameObject spawnWaveZombie;
    [SerializeField] private GameObject loaderbarZombieGUI;

    [SerializeField] private GameObject lawn1, lawn2, lawn3, lawn0, lawn4;

    [SerializeField] private LevelSodRollMover sodRollMoverLane0;
    [SerializeField] private LevelSodRollMover sodRollMoverLane4;

    public IEnumerator PlayIntro()
    {
        spawnWaveZombie.GetComponent<CampaignWaveSpawner>().debugSkipInitialCountdown = false;
        sprite3Lane.SetActive(true);
        sprite5Lane.SetActive(false);

        grassAnimation.grassType =
            LevelSodRollAnimation.GrassType.Sod5Row;
        ListPlantSelectManager.Instance.SetIsSelecting(false);
        grassAnimation.BuildSprites();
        grassAnimation.BuildStatic();
        grassAnimation.Apply(0f);
        sprite5Lane.SetActive(true);

        yield return StartCoroutine(
            cameraIntroController.PlayCameraIntro()
        );

        if (sodRollMoverLane0 != null &&
            sodRollMoverLane4 != null)
        {
            sodRollMoverLane0.Play();
            sodRollMoverLane4.Play();

            yield return new WaitUntil(
                () => sodRollMoverLane0.IsFinished &&
                      sodRollMoverLane4.IsFinished
            );
        }
        plantSelect.SetActive(false);
        moneyGUISelect.SetActive(true);
        guiGameSelect.SetActive(true);

        lawn1.SetActive(true);
        lawn2.SetActive(true);
        lawn3.SetActive(true);
        lawn0.SetActive(true);
        lawn4.SetActive(true);

        // Chờ READY -> SET -> PLANT chạy xong hoàn toàn
        yield return StartCoroutine(
            readySetPlantAnimation.PlayAnimation()
        );

        // Những logic tiếp theo chỉ chạy sau khi PLANT đã biến mất
        plantSelect.SetActive(true);
        settingGUI.SetActive(true);
        spawnWaveZombie.gameObject.SetActive(true);
        spawnWaveZombie.GetComponent<CampaignWaveSpawner>().StartSpawning();
        loaderbarZombieGUI.SetActive(true);
    }
}
