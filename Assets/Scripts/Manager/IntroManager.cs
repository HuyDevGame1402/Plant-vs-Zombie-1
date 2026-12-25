using System.Collections;
using UnityEngine;

public class IntroManager : MonoBehaviour
{
    [SerializeField] private Level1Intro level1Intro;
    [SerializeField] private Level2Intro level2Intro;
    [SerializeField] private Level3IntroOnwards level3IntroOnwards;
    [SerializeField] private Level4Intro level4Intro;

    [SerializeField] private GameObject mapEmpty;
    [SerializeField] private GameObject mapFull;
    [SerializeField] private GameObject map3Lane;
    [SerializeField] private GameObject map3Cut;

    [Header("Collider2d")]
    [SerializeField] private GameObject colliderLv1;
    [SerializeField] private GameObject colliderLv23;
    [SerializeField] private GameObject collider5Lane;

    public void SetupMapBase(int level)
    {
        if (level == 1)
        {
            mapEmpty.SetActive(true);
            mapFull.SetActive(false);
            map3Lane.SetActive(false);
            map3Cut.SetActive(false);
            colliderLv23.SetActive(false);
            colliderLv1.SetActive(true);
            collider5Lane.SetActive(false);
            CreatePlantManager.Instance.RegisterCells(colliderLv1);
        }
        else if (level == 2)
        {
            mapEmpty.SetActive(true);
            mapFull.SetActive(false);
            map3Lane.SetActive(false);
            map3Cut.SetActive(false);
            colliderLv23.SetActive(true);
            colliderLv1.SetActive(false);
            collider5Lane.SetActive(false);
            CreatePlantManager.Instance.RegisterCells(colliderLv23);
        }

        else if (level == 3)
        {
            mapEmpty.SetActive(true);
            mapFull.SetActive(false);
            map3Lane.SetActive(true);
            map3Cut.SetActive(false);
            colliderLv23.SetActive(true);
            colliderLv1.SetActive(false);
            collider5Lane.SetActive(false);
            CreatePlantManager.Instance.RegisterCells(colliderLv23);
        }
        else if (level == 4)
        {
            mapEmpty.SetActive(true);
            mapFull.SetActive(false);
            map3Lane.SetActive(true);
            map3Cut.SetActive(true);
            colliderLv23.SetActive(false);
            colliderLv1.SetActive(false);
            collider5Lane.SetActive(true);
            CreatePlantManager.Instance.RegisterCells(collider5Lane);
        }
        else if ((level > 4 && level < 10) || level > 10)
        {
            mapEmpty.SetActive(false);
            mapFull.SetActive(true);
            map3Lane.SetActive(false);
            map3Cut.SetActive(false);
            colliderLv23.SetActive(false);
            colliderLv1.SetActive(false);
            collider5Lane.SetActive(true);
            CreatePlantManager.Instance.RegisterCells(collider5Lane);
        }
    }

    public IEnumerator PlayIntro(int level)
    {
        ILevelIntro intro = level switch
        {
            1 => level1Intro,
            2 => level2Intro,
            3 => level3IntroOnwards,
            4 => level4Intro,
            5 => level3IntroOnwards,
            6 => level3IntroOnwards,
            7 => level3IntroOnwards,
            8 => level3IntroOnwards,
            _ => null
        };

        if (intro != null)
            yield return intro.PlayIntro();
    }
}