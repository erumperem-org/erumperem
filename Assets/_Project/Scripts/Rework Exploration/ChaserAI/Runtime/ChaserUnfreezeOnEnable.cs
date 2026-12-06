using UnityEngine;

/// <summary>
/// Ao ser habilitado, descongela todos os <see cref="ChaserAI"/> ativos da cena.
/// Par: <see cref="ChaserFreezeOnEnable"/>.
/// </summary>
public class ChaserUnfreezeOnEnable : MonoBehaviour
{
    private void OnEnable()
    {
        ChaserAI[] chasers = FindObjectsByType<ChaserAI>(FindObjectsSortMode.None);

        for (int i = 0; i < chasers.Length; i++)
        {
            chasers[i].Unfreeze();
        }
    }
}