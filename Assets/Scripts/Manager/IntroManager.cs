using System.Collections;
using UnityEngine;

public class IntroManager : MonoBehaviour
{
    [SerializeField] private Level1Intro level1Intro;
    [SerializeField] private Level2Intro level2Intro;
    [SerializeField] private Level3IntroOnwards level3IntroOnwards;

    [SerializeField] private GameObject mapEmpty;
    [SerializeField] private GameObject mapFull;
    [SerializeField] private GameObject map3Lane;
    [SerializeField] private GameObject map3Cut;

    public void SetupMapBase(int level)
    {
        if(level == 1)
        {
            mapEmpty.SetActive(true);
            mapFull.SetActive(false);
            map3Lane.SetActive(false);
            map3Cut.SetActive(false);
        }
        else if(level == 2)
        {
            mapEmpty.SetActive(true);
            mapFull.SetActive(false);
            map3Lane.SetActive(false);
            map3Cut.SetActive(false);
        }

        else if(level == 3)
        {
            mapEmpty.SetActive(true);
            mapFull.SetActive(false);
            map3Lane.SetActive(true);
            map3Cut.SetActive(false);
        }
        else if(level == 4)
        {
            mapEmpty.SetActive(true);
            mapFull.SetActive(false);
            map3Lane.SetActive(true);
            map3Cut.SetActive(true);
        }
        else if(level > 4 && level < 10)
        {
            mapEmpty.SetActive(false);
            mapFull.SetActive(true);
            map3Lane.SetActive(false);
            map3Cut.SetActive(false);
        }
    }

    public IEnumerator PlayIntro(int level)
    {
        ILevelIntro intro = level switch
        {
            1 => level1Intro,
            2 => level2Intro,
            3 => level3IntroOnwards,
            4 => level3IntroOnwards,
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