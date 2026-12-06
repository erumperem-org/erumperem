using Core.CharacterStats;
using Erumperem.Characters;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Mostra os stats do personagem Em Jogo / Companheiro / Resting.
///
/// Vida, Defesa e Crítico mostram o valor REAL: base (AllyCharacterStatDefinition) + modificação
/// salva pelos itens (character_stats.json do slot atual), calculado pelo
/// <see cref="CharacterStatResolver"/>. A cor indica a diferença para o valor padrão:
/// verde = acima, vermelho = abaixo, branco = igual.
///
/// Velocidade não é modificável por itens (não existe em <see cref="StatType"/>),
/// então mostra sempre o valor base, em cor normal.
/// </summary>
public class CharacterStatusShower : MonoBehaviour
{
    private const float Epsilon = 1e-4f;

    public PlayableCharacterController controller;

    public Image icon;
    public TMP_Text displayName, lifeText, speedText, defenseText, criticalText;

    [Header("Cores (comparadas com o valor padrão)")]
    [SerializeField] private Color increasedColor = Color.green;
    [SerializeField] private Color decreasedColor = Color.red;
    [SerializeField] private Color normalColor = Color.white;

    [Header("Formato")]
    [Tooltip("Formato numérico dos stats modificáveis. '0.##' mostra até duas casas só quando há fração.")]
    [SerializeField] private string valueFormat = "0.##";

    // Último estado exibido, para Refresh() repintar depois de usar um item.
    private CharacterState? shownState;

    // Último herói visto (identidade, não papel). Só em memória, durante a sessão.
    private static PlayableCharacters lastSeenCharacter;

    private void OnEnable()
    {
        if (controller == null) controller = FindFirstObjectByType<PlayableCharacterController>();
        if (controller == null) return;
        CharacterState state = CharacterState.InGame;
        if (lastSeenCharacter != null)
        {
            if (controller.InGameCharacter == lastSeenCharacter) state = CharacterState.InGame;
            else if (controller.CompanionCharacter == lastSeenCharacter) state = CharacterState.Companion;
            else if (controller.RestingCharacter == lastSeenCharacter) state = CharacterState.Resting;
        }
        RenderInfo(state);
    }

    public void RenderInfo(CharacterState playableStateToShow)
    {
        PlayableCharacters character = GetCharacter(playableStateToShow);
        if (character == null || character.info == null)
        {
            Debug.LogWarning($"[CharacterStatusShower] Sem personagem/info para o estado {playableStateToShow}.", this);
            return;
        }

        shownState = playableStateToShow;
        lastSeenCharacter = character;

        var info = character.info;

        // Uma única leitura do arquivo por render (as modificações salvas do personagem).
        CharacterStatsData saved = CharacterStatsRepository.GetStatsForCharacter(info.CharacterId);

        icon.sprite = info.Icon;
        displayName.text = info.DisplayName;

        ShowStat(lifeText, info, saved, StatType.Health);
        ShowStat(defenseText, info, saved, StatType.Defense);
        ShowStat(criticalText, info, saved, StatType.Critical);

        // Velocidade: sem modificador de item, mostra o valor base.
        speedText.text = info.Speed.ToString();
        speedText.color = normalColor;
    }

    /// <summary>Repinta o último personagem exibido (chame depois de usar um item).</summary>
    public void Refresh()
    {
        if (shownState.HasValue)
        {
            RenderInfo(shownState.Value);
        }
    }

    public void ShowInGame()
    {
        RenderInfo(CharacterState.InGame);
    }

    public void ShowCompanion()
    {
        RenderInfo(CharacterState.Companion);
    }

    public void ShowResting()
    {
        RenderInfo(CharacterState.Resting);
    }

    private PlayableCharacters GetCharacter(CharacterState state)
    {
        if (controller == null)
        {
            return null;
        }

        switch (state)
        {
            case CharacterState.InGame:    return controller.InGameCharacter;
            case CharacterState.Companion: return controller.CompanionCharacter;
            case CharacterState.Resting:   return controller.RestingCharacter;
            default:                       return null;
        }
    }

    /// <summary>Escreve o valor real (base + itens) e colore pela diferença para o valor base.</summary>
    private void ShowStat(TMP_Text text, AllyCharacterStatDefinition info, CharacterStatsData saved, StatType stat)
    {
        float baseValue = CharacterStatResolver.GetBase(info, stat);
        float effective = CharacterStatResolver.GetEffective(info, saved, stat);

        // A defesa sobe 0,005 por nível: com duas casas, metade dos níveis não mudaria o número.
        text.text = effective.ToString(stat == StatType.Defense ? "0.###" : valueFormat);

        if (effective > baseValue + Epsilon)
        {
            text.color = increasedColor;
        }
        else if (effective < baseValue - Epsilon)
        {
            text.color = decreasedColor;
        }
        else
        {
            text.color = normalColor;
        }
    }
}