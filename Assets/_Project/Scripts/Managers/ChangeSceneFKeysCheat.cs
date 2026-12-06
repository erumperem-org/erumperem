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

    // Cheats de boss (teclas 8, 9 e 0), na ordem dos slots do InputManager.OnBossCheatPressed.
    // Usam ids de instância próprios para que vencer pelo cheat não marque como derrotado
    // nenhum boss real do overworld.
    private static readonly BossArchetype[] CheatBossArchetypes =
    {
        BossArchetype.MutatedSteed, // 8 = Cavalo
        BossArchetype.Chimera,      // 9 = Chimera
        BossArchetype.AnkokuMatsuda // 0 = Ankoku
    };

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
            InputManager.Instance.OnBossCheatPressed += HandleBossCheatPressed;
        }
    }

    private void OnDisable()
    {
        if (InputManager.Instance != null)
        {
            InputManager.Instance.OnSceneCheatPressed -= HandleSceneCheatPressed;
            InputManager.Instance.OnBossCheatPressed -= HandleBossCheatPressed;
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

    private void HandleBossCheatPressed(int bossSlotIndex)
    {
        if (!GameplaySettingsService.SceneChangeCheatEnabled)
            return;

        if (bossSlotIndex < 0 || bossSlotIndex >= CheatBossArchetypes.Length)
            return;

        // Trocar de combate no meio de outro deixaria o retorno ao overworld inconsistente.
        if (SceneManager.GetActiveScene().name == F3SceneName)
        {
            Debug.Log("Cheat de boss ignorado: já está em combate.");
            return;
        }

        if (SceneTransitionHandler.IsTransitioning)
            return;

        BossArchetype archetype = CheatBossArchetypes[bossSlotIndex];
        Time.timeScale = 1f;
        if (CombatCaller.StartBossCombat("Cheat_boss_" + archetype, archetype, this))
            Debug.Log($"Cheat de boss: indo para o combate contra {archetype}.");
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
