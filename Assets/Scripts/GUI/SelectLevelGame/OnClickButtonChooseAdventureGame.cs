using UnityEngine;
using UnityEngine.UI;

public class OnClickButtonChooseAdventureGame : MonoBehaviour
{
    [SerializeField] private LevelEnvironmentType levelEnvironment;

    [SerializeField] private LoadSelectLevelGame loadSelectLevelGame;

    private void Awake()
    {
        transform.GetComponent<Button>().onClick.AddListener(OnClickButton);
    }

    private void OnClickButton()
    {
        // Đi lên -> load danh sách -> về Level 1 -> đi xuống
        loadSelectLevelGame.ChangeEnvironment(levelEnvironment);
    }
}