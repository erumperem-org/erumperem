using UnityEngine;

/// <summary>
/// Fica na raiz do CharactersPanel (ativada ao abrir com C). O sub-painel de stats vem desativado
/// na cena, então o <see cref="CharacterStatusShower"/> nunca receberia OnEnable: aqui ativamos o
/// sub-painel para que ele renderize o último herói visto (ou o líder).
/// </summary>
public sealed class CharactersPanelStatsActivator : MonoBehaviour
{
    private void OnEnable()
    {
        var shower = GetComponentInChildren<CharacterStatusShower>(true);
        if (shower == null) return;

        if (shower.controller == null)
        {
            shower.controller = FindFirstObjectByType<PlayableCharacterController>();
        }

        // Ativa a cadeia até a raiz deste painel; o OnEnable do shower faz o render.
        for (Transform t = shower.transform; t != null && t != transform; t = t.parent)
        {
            t.gameObject.SetActive(true);
        }

        if (shower.isActiveAndEnabled) shower.Refresh();
    }
}
