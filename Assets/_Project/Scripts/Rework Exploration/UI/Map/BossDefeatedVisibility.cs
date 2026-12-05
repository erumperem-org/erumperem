using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Alterna o sprite e a cor do <see cref="Image"/> deste GameObject conforme o estado do
/// <see cref="BossInteractable"/> referenciado: sprite e cor de "derrotado" se o boss foi derrotado,
/// e sprite e cor de "não derrotado" se ainda não foi. Lê o estado salvo do slot atual
/// e também reage ao evento <see cref="BossInteractable.Defeated"/> durante o jogo.
/// </summary>
[RequireComponent(typeof(Image))]
public class BossDefeatedVisibility : MonoBehaviour
{
    [Tooltip("Boss cujo estado (derrotado ou não) será lido.")]
    [SerializeField] private BossInteractable boss;

    [Tooltip("Sprite exibido quando o boss foi derrotado.")]
    [SerializeField] private Sprite defeatedSprite;

    [Tooltip("Sprite exibido enquanto o boss ainda não foi derrotado.")]
    [SerializeField] private Sprite notDefeatedSprite;

    [Header("Cores (tint aplicado ao Image)")]
    [Tooltip("Cor do Image quando o boss foi derrotado.")]
    [SerializeField] private Color defeatedColor = Color.white;

    [Tooltip("Cor do Image enquanto o boss ainda não foi derrotado.")]
    [SerializeField] private Color notDefeatedColor = Color.white;

    private Image image;

    private void Awake()
    {
        image = GetComponent<Image>();
    }

    private void OnEnable()
    {
        if (boss == null)
        {
            Debug.LogError($"[{nameof(BossDefeatedVisibility)}] BossInteractable não atribuído em '{name}'.", this);
            return;
        }

        boss.Defeated += HandleBossDefeated;
        Apply(boss.IsDefeated);
    }

    private void Start()
    {
        if (boss == null)
        {
            return;
        }

        // A ordem dos Start entre componentes não é garantida: relê o save para não
        // depender de o BossInteractable já ter rodado o dele (a leitura é idempotente).
        boss.RefreshFromSave();
        Apply(boss.IsDefeated);
    }

    private void OnDisable()
    {
        if (boss != null)
        {
            boss.Defeated -= HandleBossDefeated;
        }
    }

    private void HandleBossDefeated(BossInteractable defeatedBoss)
    {
        Apply(true);
    }

    private void Apply(bool defeated)
    {
        if (defeatedSprite == null || notDefeatedSprite == null)
        {
            Debug.LogError($"[{nameof(BossDefeatedVisibility)}] Atribua os dois sprites (derrotado e não derrotado) em '{name}'.", this);
        }

        if (image == null)
        {
            image = GetComponent<Image>();
        }

        image.sprite = defeated ? defeatedSprite : notDefeatedSprite;
        image.color = defeated ? defeatedColor : notDefeatedColor;
    }
}