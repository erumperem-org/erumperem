using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class ChangeSceneFKeysCheat : MonoBehaviour
{
    public static ChangeSceneFKeysCheat Instance { get; private set; }

    // Mapeado por nome (não por build index) para que cenas novas no Build Settings, como a
    // IntroCutscene, não desloquem os atalhos. A cutscene propositalmente não tem atalho.
    private const string F1SceneName = "_MainMenu";
    private const string F2SceneName = "Overworld";
    private const string F3SceneName = "CombatScene";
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

    private void OnEnable()
    {
        if (InputManager.Instance != null)
        {
            InputManager.Instance.OnSceneCheatPressed += HandleSceneCheatPressed;
        }
    }

    private void OnDisable()
    {
        if (InputManager.Instance != null)
        {
            InputManager.Instance.OnSceneCheatPressed -= HandleSceneCheatPressed;
        }
    }

    private void HandleSceneCheatPressed(int sceneSlotIndex)
    {
        if (!GameplaySettingsService.SceneChangeCheatEnabled)
            return;

        switch (sceneSlotIndex)
        {
            case 0:
                TryLoadSceneByName(F1SceneName);
                break;
            case 1:
                TryLoadSceneByName(F2SceneName);
                break;
            case 2:
                TryLoadSceneByName(F3SceneName);
                break;
        }
    }

    private static void TryLoadSceneByName(string sceneName)
    {
        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            Debug.LogWarning($"ChangeSceneFKeysCheat: cena '{sceneName}' nao existe no Build Settings.");
            return;
        }

        Time.timeScale = 1f;
        SceneManager.LoadScene(sceneName);
    }
}
