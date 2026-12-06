using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// Toca a cutscene de introdução (New Game) em tela cheia, com botão Skip e Esc.
/// O botão Skip vem de skipButtonPrefab (se atribuído) ou é construído em runtime; ao terminar/pular carrega o Overworld pela transição existente.
/// </summary>
public class IntroCutscenePlayer : MonoBehaviour
{
    [SerializeField] private VideoClip clip;
    [SerializeField] private string nextSceneName = ExplorationSceneNames.LegacyOverworld;

    [Tooltip("Prefab do botão Skip (precisa de um Button na raiz). Vazio = cria o botão padrão por código.")]
    [SerializeField] private Button skipButtonPrefab;

    private bool _finishing;
    private VideoPlayer _player;

    private void Start()
    {
        Time.timeScale = 1f;
        var targetCamera = Camera.main != null ? Camera.main : FindFirstObjectByType<Camera>();
        if (targetCamera == null)
        {
            var cameraObject = new GameObject("CutsceneCamera", typeof(Camera), typeof(AudioListener));
            cameraObject.tag = "MainCamera";
            targetCamera = cameraObject.GetComponent<Camera>();
            targetCamera.clearFlags = CameraClearFlags.SolidColor;
            targetCamera.backgroundColor = Color.black;
        }

        BuildUi();

        // Música do menu para; o áudio do vídeo usa o mesmo grupo de mixer (Music x Master).
        UnityEngine.Audio.AudioMixerGroup group = null;
        var audioManager = AudioManager.instance;
        if (audioManager != null)
        {
            if (audioManager.bgmSource != null) group = audioManager.bgmSource.outputAudioMixerGroup;
            audioManager.StopBGM();
        }

        var audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        if (group != null) audioSource.outputAudioMixerGroup = group;

        _player = gameObject.AddComponent<VideoPlayer>();
        _player.playOnAwake = false;
        _player.isLooping = false;
        _player.clip = clip;
        _player.renderMode = VideoRenderMode.CameraFarPlane;
        _player.targetCamera = targetCamera;
        _player.aspectRatio = VideoAspectRatio.FitInside;
        _player.audioOutputMode = VideoAudioOutputMode.AudioSource;
        _player.EnableAudioTrack(0, true);
        _player.SetTargetAudioSource(0, audioSource);
        _player.loopPointReached += _ => Finish();
        _player.errorReceived += (_, msg) =>
        {
            Debug.LogError("[IntroCutscene] " + msg);
            Finish();
        };

        if (clip == null) { Finish(); return; }
        _player.Play();
    }

    private void Update()
    {
        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) Finish();
    }

    public void Finish()
    {
        if (_finishing) return;
        _finishing = true;
        if (_player != null) _player.Stop();

        SceneTransitionHandler.LoadScene(nextSceneName);
    }

    private void BuildUi()
    {
        if (FindFirstObjectByType<EventSystem>() == null)
        {
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        }

        var canvasGo = new GameObject("CutsceneCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);

        if (skipButtonPrefab != null)
        {
            var skipButton = Instantiate(skipButtonPrefab, canvasGo.transform, false);
            skipButton.onClick.AddListener(Finish);
            return;
        }

        var skipButtonObject = new GameObject("SkipButton", typeof(RectTransform), typeof(Image), typeof(Button));
        skipButtonObject.transform.SetParent(canvasGo.transform, false);
        var buttonRect = (RectTransform)skipButtonObject.transform;
        buttonRect.anchorMin = buttonRect.anchorMax = buttonRect.pivot = new Vector2(1f, 1f);
        buttonRect.anchoredPosition = new Vector2(-40f, -40f);
        buttonRect.sizeDelta = new Vector2(220f, 70f);
        skipButtonObject.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);
        skipButtonObject.GetComponent<Button>().onClick.AddListener(Finish);

        var labelObject = new GameObject("Label", typeof(RectTransform), typeof(Text));
        labelObject.transform.SetParent(skipButtonObject.transform, false);
        var labelRect = (RectTransform)labelObject.transform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = labelRect.offsetMax = Vector2.zero;
        var text = labelObject.GetComponent<Text>();
        text.text = "Skip";
        text.alignment = TextAnchor.MiddleCenter;
        text.fontSize = 36;
        text.color = Color.white;
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }
}
