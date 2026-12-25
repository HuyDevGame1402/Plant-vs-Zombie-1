using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class LogicSetupLevelNormal : MonoBehaviour
{
    [Header("Intro Camera & Environment")]
    [SerializeField] private CameraIntroController cameraIntroController;
    [SerializeField] private LevelSodRollAnimation grassAnimation;
    [SerializeField] private GameObject sprite3Lane;
    [SerializeField] private GameObject sprite5Lane;

    [SerializeField] private GameObject spawnWaveZombie;
    public IEnumerator PlayIntro()
    {
        spawnWaveZombie.GetComponent<CampaignWaveSpawner>().debugSkipInitialCountdown = false;
        sprite3Lane?.SetActive(false);
        sprite5Lane.SetActive(true);

        yield return StartCoroutine(
            cameraIntroController.PlayCameraIntro()
        );

    }
}
