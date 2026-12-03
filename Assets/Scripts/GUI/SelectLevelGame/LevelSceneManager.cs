using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class LevelSceneManager : MonoBehaviour
{
    public static LevelSceneManager Instance { get; private set; }

    [Header("Scene Settings")]
    [SerializeField] private string gameplayScenePrefix = "Level_";

    private bool isLoading;

    [Header("UI")]
    [SerializeField] private GameObject guiGame;
    [SerializeField] private GameObject cover;
    [SerializeField] private GameObject selectLevelGui;

    public int levelSelect;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    /// <summary>
    /// Load level bằng Real Level.
    /// Ví dụ: realLevel = 15 -> Level_15
    /// </summary>
    public void LoadLevel(int realLevel)
    {
        if (isLoading)
            return;
        levelSelect = realLevel;
        guiGame.SetActive(false);
        cover.SetActive(false);
        string sceneName = gameplayScenePrefix;

        StartCoroutine(LoadSceneCoroutine(sceneName));
    }

    private IEnumerator LoadSceneCoroutine(string sceneName)
    {
        isLoading = true;

        // Load scene mới theo chế độ Additive.
        // Scene hiện tại vẫn được giữ nguyên.
        AsyncOperation operation = SceneManager.LoadSceneAsync(
            sceneName,
            LoadSceneMode.Additive
        );

        if (operation == null)
        {
            Debug.LogError($"Cannot load scene: {sceneName}");
            isLoading = false;
            yield break;
        }

        // Chờ cho đến khi scene mới load hoàn tất.
        yield return operation;

        // ==========================================
        // SCENE ĐÃ LOAD XONG TẠI ĐÂY
        // Có thể bắt đầu khởi tạo gameplay,
        // lấy GameObject trong scene mới hoặc xử lý UI.
        // ==========================================
        selectLevelGui.SetActive(false);

        Scene loadedScene = SceneManager.GetSceneByName(sceneName);

        if (loadedScene.IsValid() && loadedScene.isLoaded)
        {
            // Đặt scene gameplay mới thành Active Scene.
            SceneManager.SetActiveScene(loadedScene);

            Debug.Log($"Scene loaded successfully: {sceneName}");
        }

        isLoading = false;
    }
}
