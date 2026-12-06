using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using Core.CharacterStats;
using Erumperem.Characters;
using Erumperem.Progression;
using InteractionSystem.Concrete;

/// <summary>
/// Controlador central do sistema de múltiplos personagens jogáveis. Guarda
/// o roster fixo de PlayableCharacters da cena, é a única fonte de verdade
/// de quem está Em Jogo e quem é Companheiro (todo o resto é Resting),
/// expõe os eventos de troca de papel, executa as operações de troca
/// centralizadas e dispara o carregamento inicial do save.
/// </summary>
public class PlayableCharacterController : MonoBehaviour
{
    [Header("Roster (sempre existem todos os personagens na cena)")]
    [SerializeField] private List<PlayableCharacters> characters = new List<PlayableCharacters>();

    [Header("Papéis iniciais (usados apenas se não houver arquivo de save)")]
    [SerializeField] private AllyCharacterStatDefinition initialInGameCharacterInfo;
    [SerializeField] private AllyCharacterStatDefinition initialInCompanionCharacterInfo;

    public string InGameCharacterId { get; private set; }
    public string CompanionCharacterId { get; private set; }
    public string RestingCharacterId { get; private set; }

    public PlayableCharacters InGameCharacter => GetCharacter(InGameCharacterId);
    public PlayableCharacters CompanionCharacter => GetCharacter(CompanionCharacterId);
    public PlayableCharacters RestingCharacter => GetCharacter(RestingCharacterId);
    public IReadOnlyList<PlayableCharacters> Roster => characters;

    public event Action<PlayableCharacters> OnCharacterEnteredInGame;
    public event Action<PlayableCharacters> OnCharacterEnteredCompanion;
    public event Action<PlayableCharacters> OnCharacterEnteredResting;
    public event Action OnStateRestored;
    public bool IsLoadingState { get; private set; } = true;

    private PlayerProgressionService progressionService;

    private void Start()
    {
        progressionService = PlayerProgressionService.Instance;
        if (progressionService != null)
        {
            progressionService.OnUnlockedNodesChanged += HandleProgressionChanged;
        }

        // Ponto de entrada do carregamento automático do save. async void é
        // intencional: este é um entry point de ciclo de vida do Unity, não
        // algo aguardado por outro código. Um wrapper futuro de save-game
        // (ex: um menu de "Continuar") pode chamar este mesmo método em vez
        // de depender do Start automático.
        LoadAndApplyCharactersAsync();
    }

    private void OnDestroy()
    {
        if (progressionService != null)
        {
            progressionService.OnUnlockedNodesChanged -= HandleProgressionChanged;
        }
    }

    /// <summary>O HP máximo depende do nível: ao subir de nível, aumenta a barra e concede o HP ganho.</summary>
    private void HandleProgressionChanged(string _)
    {
        if (IsLoadingState)
        {
            return;
        }

        foreach (var character in characters)
        {
            if (character == null || character.info == null || character.HealthBar?.Model == null)
            {
                continue;
            }

            var model = character.HealthBar.Model;
            float newMax = CharacterStatsRepository.GetEffectiveStat(character.info, StatType.Health);
            float gained = Mathf.Max(0f, newMax - model.Max);
            character.HealthBar.LoadState(newMax, model.Current + gained);
        }
    }

    public PlayableCharacters GetCharacter(string id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        return characters.FirstOrDefault(c => c.CharacterId == id);
    }

    /// <summary>Único ponto de execução de trocas de papel. Nenhum outro código deve chamar PlayableCharacters.SetState diretamente.</summary>
    public void ExecuteOperation(ICharacterSwitchOperation operation)
    {
        operation.Execute(this);
    }

    // ------------------------------------------------------------------
    // API interna para as operações (Operations/*.cs)
    // ------------------------------------------------------------------

    internal void AssignInGame(PlayableCharacters character)
    {
        InGameCharacterId = character.CharacterId;
        character.SetState(CharacterState.InGame);
        OnCharacterEnteredInGame?.Invoke(character);
        character.gameObject.GetComponent<PlayableNpcInteractable>().enabled = false;
    }

    internal void AssignCompanion(PlayableCharacters character)
    {
        CompanionCharacterId = character.CharacterId;
        character.SetState(CharacterState.Companion);
        character.SetFollowTarget(InGameCharacter != null ? InGameCharacter.transform : null);
        OnCharacterEnteredCompanion?.Invoke(character);
        character.gameObject.GetComponent<PlayableNpcInteractable>().enabled = true;

    }

    internal void AssignResting(PlayableCharacters character)
    {
        character.SetState(CharacterState.Resting);
        RestingCharacterId = character.CharacterId;
        OnCharacterEnteredResting?.Invoke(character);
        character.gameObject.GetComponent<PlayableNpcInteractable>().enabled = true;

    }

    /// <summary>Atualiza o alvo de seguimento do Companheiro atual sem trocar de papel - usado quando o Em Jogo muda mas o Companheiro continua o mesmo.</summary>
    internal void RefreshCompanionFollowTarget()
    {
        var companion = CompanionCharacter;

        if (companion != null)
        {
            companion.SetFollowTarget(InGameCharacter != null ? InGameCharacter.transform : null);
        }
    }

    // ------------------------------------------------------------------
    // Save / Load
    // ------------------------------------------------------------------

    private async void LoadAndApplyCharactersAsync()
    {
        IsLoadingState = true;
        try
        {
            CharacterSaveData data = await CharacterPersistenceService.LoadAsync();
            CharacterVitalsSaveData vitalsData = await CharacterVitalsPersistenceService.LoadAsync();
            if (this == null) return;

            if (data == null)
            {
                ApplyInitialRolesWithoutSave();
                ApplyInitialPositionsWithoutSave();
            }
            else
            {
                ApplyLoadedData(data);
            }

            ApplyHealthForAllCharacters(vitalsData);
            OnStateRestored?.Invoke();
        }
        finally
        {
            IsLoadingState = false;
        }
    }

    /// <summary>
    /// Aplica a vida de cada personagem do roster: combina o stat efetivo
    /// (base + nível + modificadores de item, via CharacterStatsRepository) com
    /// a porcentagem salva de vitalidade. Roda independente de ApplyLoadedData/
    /// ApplyInitialRolesWithoutSave, porque a vitalidade vive num arquivo
    /// separado do de posição/papel.
    /// </summary>
    private void ApplyHealthForAllCharacters(CharacterVitalsSaveData vitalsData)
    {
        foreach (var character in characters)
        {
            if (character.HealthBar == null || character.info == null)
            {
                continue;
            }

            float effectiveMax = CharacterStatsRepository.GetEffectiveStat(character.info, StatType.Health);

            CharacterVitalsRecord record = vitalsData != null
                ? CharacterVitalsPersistenceService.GetRecordForCharacter(vitalsData, character.CharacterId)
                : null;

            // Sem registro salvo (primeira sessão, ou personagem novo no
            // roster): assume 100% de vida. Sinalizando como decisão, não como
            // certeza - me avise se preferir outro padrão de fallback aqui.
            float normalized = record?.HealthNormalized ?? 1f;

            character.HealthBar.LoadState(effectiveMax, effectiveMax * normalized);
        }
    }



    private void ApplyInitialRolesWithoutSave()
    {
        foreach (var character in characters)
        {
            if (character.CharacterId == initialInGameCharacterInfo.CharacterId)
            {
                AssignInGame(character);
            }
            else if (character.CharacterId == initialInCompanionCharacterInfo.CharacterId)
            {
                AssignCompanion(character);
            }
            else
            {
                AssignResting(character);
            }
        }
    }

    private void ApplyInitialPositionsWithoutSave()
    {
        foreach (var character in characters)
        {
            character.transform.position = character.RestingPoint.position;
        }
    }

    private void ApplyLoadedData(CharacterSaveData data)
    {
        var recordsById = data.Records.ToDictionary(r => r.Id, r => r);

        foreach (var character in characters)
        {
            if (recordsById.TryGetValue(character.CharacterId, out var record))
            {
                character.Teleport(record.Position, record.Rotation);
            }
            else if (character.RestingPoint != null)
            {
                // Sem posição salva (ex.: derrota em combate): começa na vila, no mesmo ponto do Give Up.
                character.Teleport(character.RestingPoint.position, character.transform.rotation);
            }

            if (character.CharacterId == data.InGameCharacterId)
            {
                AssignInGame(character);
            }
            else if (character.CharacterId == data.CompanionCharacterId)
            {
                AssignCompanion(character);
            }
            else
            {
                AssignResting(character);
            }
        }
    }

    /// <summary>
    /// Monta o CharacterSaveData atual e salva no disco. Sem gatilho
    /// automático - chame isso de onde fizer sentido no seu fluxo de jogo
    /// (checkpoint, saída de área segura, encerramento de sessão, etc.).
    /// </summary>
    public async Task SaveAsync()
    {
        var data = new CharacterSaveData
        {
            InGameCharacterId = InGameCharacterId,
            CompanionCharacterId = CompanionCharacterId
        };

        var vitalsData = new CharacterVitalsSaveData();

        foreach (var character in characters)
        {
            if (character == null || string.IsNullOrWhiteSpace(character.CharacterId))
            {
                continue;
            }

            data.Records.Add(new CharacterSaveRecord
            {
                Id = character.CharacterId,
                State = character.CurrentState.ToString(),
                Position = character.transform.position,
                Rotation = character.transform.rotation
            });

            if (character.HealthBar?.Model != null)
            {
                vitalsData.Records.Add(new CharacterVitalsRecord
                {
                    CharacterId = character.CharacterId,
                    HealthNormalized = character.HealthBar.Model.Normalized
                });
            }
        }

        await CharacterPersistenceService.SaveAsync(data);
        await CharacterVitalsPersistenceService.SaveAsync(vitalsData);
    }

    /// <summary>
    /// Entry point for UnityEvent callbacks.
    /// Starts the asynchronous save without requiring the UnityEvent
    /// to handle a Task-returning method.
    /// </summary>
    public void Save()
    {
        SaveAsync();
    }

    /// <summary>
    /// Restaura papéis, posição e HP a partir dos snapshots de exploração
    /// (retorno de combate via <see cref="ExplorationLoadContext"/>).
    /// </summary>
    public void ApplyExplorationSnapshots(
        IReadOnlyList<PlayableCharacterSnapshot> snapshots,
        Func<string, float> resolveMaxHealth)
    {
        if (snapshots == null || snapshots.Count == 0 || resolveMaxHealth == null)
        {
            return;
        }

        foreach (var playableCharacter in characters)
        {
            if (playableCharacter == null)
            {
                continue;
            }

            var snapshot = FindSnapshotForCharacter(playableCharacter.CharacterId, snapshots);
            if (snapshot == null)
            {
                continue;
            }

            playableCharacter.Teleport(snapshot.Position, snapshot.Rotation);

            if (playableCharacter.HealthBar != null)
            {
                var maxHealth = playableCharacter.info != null
                    ? CharacterStatsRepository.GetEffectiveStat(playableCharacter.info, StatType.Health)
                    : resolveMaxHealth(playableCharacter.CharacterId);
                playableCharacter.HealthBar.LoadState(
                    maxHealth,
                    Mathf.Clamp(snapshot.CurrentHealth, 0f, maxHealth));
            }

            if (snapshot.State == PlayableCharacterState.Main)
            {
                AssignInGame(playableCharacter);
            }
            else if (snapshot.State == PlayableCharacterState.Companion)
            {
                AssignCompanion(playableCharacter);
            }
            else
            {
                AssignResting(playableCharacter);
            }
        }

        RefreshCompanionFollowTarget();
    }

    private static PlayableCharacterSnapshot FindSnapshotForCharacter(
        string characterId,
        IReadOnlyList<PlayableCharacterSnapshot> snapshots)
    {
        for (var snapshotIndex = 0; snapshotIndex < snapshots.Count; snapshotIndex++)
        {
            var snapshot = snapshots[snapshotIndex];
            if (snapshot != null
                && string.Equals(snapshot.CharacterName, characterId, StringComparison.OrdinalIgnoreCase))
            {
                return snapshot;
            }
        }

        return null;
    }

#if UNITY_EDITOR
    /// <summary>Uso exclusivo do editor de testes - força um novo carregamento do save. Compilado apenas em Editor.</summary>
    public void Editor_ForceReload()
    {
        LoadAndApplyCharactersAsync();
    }
#endif
}
