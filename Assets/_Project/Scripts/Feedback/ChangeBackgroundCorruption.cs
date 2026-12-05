using System;
using UnityEngine;
using Erumperem.Combat;

/// <summary>
/// Liga os modelos do tier de corrupção atual e desliga os dos demais tiers.
/// Cada tier tem uma lista de modelos (um ou mais). Ouve o <see cref="CorruptionSlider"/>.
/// </summary>
public class ChangeBackgroundCorruption : MonoBehaviour
{
    [Serializable]
    private class TierModels
    {
        [Tooltip("Só para organização no Inspector.")]
        public string label;
        public GameObject[] models;
    }

    public CorruptionSlider corruptionSlider;

    [Tooltip("Índice = tier de corrupção (0 a 4). Cada tier pode ter um ou mais modelos.")]
    [SerializeField] private TierModels[] modelsByTier = new TierModels[5];

    private void OnEnable()
    {
        if (corruptionSlider == null)
        {
            corruptionSlider = FindFirstObjectByType<CorruptionSlider>();
        }

        if (corruptionSlider == null)
        {
            Debug.LogWarning($"[ChangeBackgroundCorruption] {name}: sem CorruptionSlider.", this);
            return;
        }

        corruptionSlider.TierPresented += ApplyTier;

        // O slider pode já ter apresentado um tier antes deste script habilitar.
        if (corruptionSlider.PresentedCorruptionTier >= 0)
        {
            ApplyTier(corruptionSlider.PresentedCorruptionTier);
        }
    }

    private void OnDisable()
    {
        if (corruptionSlider != null)
        {
            corruptionSlider.TierPresented -= ApplyTier;
        }
    }

    private void ApplyTier(int tier)
    {
        if (modelsByTier == null || modelsByTier.Length == 0)
        {
            return;
        }

        int activeTier = Mathf.Clamp(tier, 0, modelsByTier.Length - 1);

        // Primeiro desliga os modelos de todos os outros tiers...
        for (int i = 0; i < modelsByTier.Length; i++)
        {
            if (i != activeTier)
            {
                SetModelsActive(modelsByTier[i], false);
            }
        }

        // ...depois liga os do tier atual (se um modelo estiver em mais de um tier, ele fica ligado).
        SetModelsActive(modelsByTier[activeTier], true);
    }

    private static void SetModelsActive(TierModels tierModels, bool active)
    {
        if (tierModels == null || tierModels.models == null)
        {
            return;
        }

        for (int i = 0; i < tierModels.models.Length; i++)
        {
            GameObject model = tierModels.models[i];
            if (model != null && model.activeSelf != active)
            {
                model.SetActive(active);
            }
        }
    }
}