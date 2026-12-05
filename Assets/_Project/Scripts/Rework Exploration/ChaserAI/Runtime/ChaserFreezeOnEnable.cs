using UnityEngine;

/// <summary>
/// Ao ser habilitado, congela todos os <see cref="ChaserAI"/> ativos da cena.
/// Coloque em um GameObject que é ativado quando se quer congelar (ex.: painel de pausa,
/// cutscene, diálogo). Par: <see cref="ChaserUnfreezeOnEnable"/>.
/// </summary>
public class ChaserFreezeOnEnable : MonoBehaviour
{
    private void OnEnable()
    {
        ChaserAI[] chasers = FindObjectsByType<ChaserAI>(FindObjectsSortMode.None);

        for (int i = 0; i < chasers.Length; i++)
        {
            chasers[i].Freeze();
        }
    }
}