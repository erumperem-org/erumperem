using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using UnityEngine.Video;

/// <summary>
/// Toca a cutscene de introdução (New Game) em tela cheia, com botão Skip e Esc.
/// Tudo é construído em runtime; ao terminar/pular carrega o Overworld pela transição existente.
/// </summary>
public class IntroCutscenePlayer : MonoBehaviour
{
    [SerializeField] private VideoClip clip;
    [SerializeField] private string nextSceneName = "Overworld";

    private bool _finishing;
    private VideoPlayer _player;

    private void Start()
    {
        Time.timeScale = 1f;
        if (Camera.main == null && FindFirstObjectByType<Camera>() == null)
        {
            var camGo = new GameObject("CutsceneCamera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
        }

        BuildUi();

        // Música do menu para; o áudio do vídeo usa o mesmo grupo de mixer (Music x Master).
        UnityEngine.Audio.AudioMixerGroup group = null;
        var am = AudioManager.instance;
        if (am != null)
        {
            if (am.bgmSource != null) group = am.bgmSource.outputAudioMixerGroup;
            am.StopBGM();
        }

        var audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        if (group != null) audioSource.outputAudioMixerGroup = group;

        var cameraTarget = Camera.main != null ? Camera.main : FindFirstObjectByType<Camera>();
        _player = gameObject.AddComponent<VideoPlayer>();
        _player.playOnAwake = false;
        _player.isLooping = false;
        _player.clip = clip;
        _player.renderMode = VideoRenderMode.CameraFarPlane;
        _player.targetCamera = cameraTarget;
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
        var kb = Keyboard.current;
        if (kb != null && kb.escapeKey.wasPressedThisFrame) Finish();
    }

    public void Finish()
    {
        if (_finishing) return;
        _finishing = true;
        if (_player != null) _player.Stop();

        if (ScenesManager.Instance != null)
        {
            ScenesManager.Instance.LoadSceneByName(nextSceneName);
        }
        else
        {
            UnityEngine.SceneManagement.SceneManager.LoadScene(nextSceneName);
        }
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

        var btnGo = new GameObject("SkipButton", typeof(RectTransform), typeof(Image), typeof(Button));
        btnGo.transform.SetParent(canvasGo.transform, false);
        var rt = (RectTransform)btnGo.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f);
        rt.anchoredPosition = new Vector2(-40f, -40f);
        rt.sizeDelta = new Vector2(220f, 70f);
        btnGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);
        btnGo.GetComponent<Button>().onClick.AddListener(Finish);

        var txtGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
        txtGo.transform.SetParent(btnGo.transform, false);
        var trt = (RectTransform)txtGo.transform;
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = trt.offsetMax = Vector2.zero;
        var text = txtGo.GetComponent<Text>();
        text.text = "Skip";
        text.alignment = TextAnchor.MiddleCenter;
        text.fontSize = 36;
        text.color = Color.white;
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }
}
