using UnityEngine;
using UnityEngine.UI;

public class OnClickStartLevel : MonoBehaviour
{
    public int level;

    private void Awake()
    {
        GetComponent<Button>().onClick.AddListener(OnClickStartLevelButton);
    }

    private void OnClickStartLevelButton()
    {
        LevelSceneManager.Instance.LoadLevel(level);
    }
}
