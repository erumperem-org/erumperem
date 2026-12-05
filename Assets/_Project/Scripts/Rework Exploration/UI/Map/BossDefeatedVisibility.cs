using UnityEngine;

/// <summary>
/// Alterna entre dois ícones conforme o estado do <see cref="BossInteractable"/> referenciado:
/// o ícone de "derrotado" fica visível se o boss foi derrotado, e o ícone de "não derrotado"
/// fica visível se ainda não foi (o outro é sempre ocultado). Lê o estado salvo do slot atual
/// e também reage ao evento <see cref="BossInteractable.Defeated"/> durante o jogo.
///
/// Não coloque este script em um dos ícones controlados: ao ocultá-lo, o script
/// seria desativado junto e deixaria de atualizar.
/// </summary>
public class BossDefeatedVisibility : MonoBehaviour
{
    [Tooltip("Boss cujo estado (derrotado ou não) será lido.")]
    [SerializeField] private BossInteractable boss;

    [Tooltip("Ícone exibido quando o boss foi derrotado.")]
    [SerializeField] private GameObject defeatedIcon;

    [Tooltip("Ícone exibido enquanto o boss ainda não foi derrotado.")]
    [SerializeField] private GameObject notDefeatedIcon;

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
        if (defeatedIcon == null || notDefeatedIcon == null)
        {
            Debug.LogError($"[{nameof(BossDefeatedVisibility)}] Atribua os dois ícones (derrotado e não derrotado) em '{name}'.", this);
        }

        SetIconActive(defeatedIcon, defeated);
        SetIconActive(notDefeatedIcon, !defeated);
    }

    private void SetIconActive(GameObject icon, bool active)
    {
        if (icon == null)
        {
            return;
        }

        if (icon == gameObject)
        {
            Debug.LogWarning($"[{nameof(BossDefeatedVisibility)}] Um dos ícones é o próprio objeto deste script; " +
                             "mova o script para outro GameObject.", this);
        }

        if (icon.activeSelf != active)
        {
            icon.SetActive(active);
        }
    }
}