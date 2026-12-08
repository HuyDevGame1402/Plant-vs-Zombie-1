using UnityEngine;
using UnityEngine.UI;
using System.Collections;

public class OnClickShovelGUI : MonoBehaviour
{
    [SerializeField] private GameObject textInstructionShovel1, textInstructionShovel2;
    [SerializeField] private GameObject arrowShovel;

    [SerializeField] private UIImageBlinkEffect shovelBlinkEffect;  

    [SerializeField] private bool isInstructionShovelActive = false;
    [SerializeField] private int onClickCount = 0;

    [SerializeField] private GridShovelManager gridShovelManager;
    [SerializeField] private bool isReadyUseShovel;

    private void Awake()
    {
        GetComponent<Button>().onClick.AddListener(OnClickShovel);
    }

    private void Start()
    {
        gridShovelManager.transform.GetChild(0).gameObject.SetActive(false);
        gridShovelManager.gameObject.SetActive(true);
        StartCoroutine(CoroutineSetupGridShovelManager());
    }

    private IEnumerator CoroutineSetupGridShovelManager()
    {
        yield return new WaitForSeconds(1f);
        gridShovelManager.gameObject.SetActive(false);
        isReadyUseShovel = true;
    }

    private void OnClickShovel()
    {
        Debug.Log("OnClickShovel");
        if (isReadyUseShovel == false) return;
        if (isInstructionShovelActive && onClickCount == 0)
        {
            textInstructionShovel1.SetActive(false);
            textInstructionShovel2.SetActive(true);
            onClickCount++;
            arrowShovel.SetActive(false);
        }
        shovelBlinkEffect.PlayWhite();
        gridShovelManager.gameObject.SetActive(true);
        gridShovelManager.transform.GetChild(0).gameObject.SetActive(true);
    }

    public void SetIsInStructionShovelActive(bool active)
    {
        isInstructionShovelActive = active;
    }
}
