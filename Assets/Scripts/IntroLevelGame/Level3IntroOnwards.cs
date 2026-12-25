using System.Collections;
using UnityEngine;

public class Level3IntroOnwards : MonoBehaviour, ILevelIntro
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

    [SerializeField] private GameObject lawn1, lawn2, lawn3;

    public IEnumerator PlayIntro()
    {
        spawnWaveZombie.GetComponent<CampaignWaveSpawner>().debugSkipInitialCountdown = false;
        sprite3Lane.SetActive(true);
        sprite5Lane.SetActive(false);
        grassAnimation.gameObject.SetActive(false);

        yield return StartCoroutine(
            cameraIntroController.PlayCameraIntro()
        );
        ListPlantSelectManager.Instance.SetIsSelecting(false);
        plantSelect.SetActive(false);
        moneyGUISelect.SetActive(true);
        guiGameSelect.SetActive(true);

        lawn1.SetActive(true);
        lawn2.SetActive(true);
        lawn3.SetActive(true);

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
