using System;
using System.IO;
using UnityEngine;
using InteractionSystem;

/// <summary>
/// Boss interagível cujo estado (derrotado ou não) é salvo na pasta do slot atual.
///
/// Arquivo: {SlotDirectory}/Bosses/{bossId}.json
///   - Sem arquivo ........................ não derrotado  -> disponível (valor de startAvailable)
///   - Arquivo com defeated = false ....... não derrotado  -> disponível
///   - Arquivo com defeated = true ........ derrotado      -> indisponível e oculto
///
/// O bossId é gerado/validado pelo BossInteractableEditor (único na cena),
/// mas pode ser ajustado manualmente no Inspector.
///
/// O combate é iniciado pelo <see cref="CombatCaller"/> referenciado, que recebe o bossId
/// como id da instância (ver <see cref="StartCombat"/>).
///
/// O evento <see cref="Defeated"/> é disparado em <see cref="MarkAsDefeated"/>
/// (usado pelo BossProgressManager para atualizar a contagem de bosses derrotados).
/// </summary>
public class BossInteractable : InteractableBase
{
    private const string FolderName = "Bosses";

    [Header("Boss Save")]
    [Tooltip("ID único deste boss. Gerado pelo editor; pode ser ajustado manualmente, mas não pode se repetir.")]
    [SerializeField] private string bossId;

    [Header("Combate")]
    [Tooltip("CombatCaller que inicia o combate deste boss (o boss do combate é o configurado nele).")]
    [SerializeField] private CombatCaller combatCaller;

    [Serializable]
    private class BossSaveData
    {
        public bool defeated;
    }

    public string BossId => bossId;
    public bool IsDefeated { get; private set; }

    /// <summary>Disparado depois que o boss é marcado como derrotado (já salvo e indisponível).</summary>
    public event Action<BossInteractable> Defeated;

    // Start (e não Awake/OnEnable) para garantir que SaveSlotAccess já existe
    // e que sensores/UI já assinaram AvailabilityChanged.
    private void Start()
    {
        RefreshFromSave();
    }

    /// <summary>Lê o arquivo do slot atual e ajusta a disponibilidade.</summary>
    public void RefreshFromSave()
    {
        string path = GetFilePath();
        IsDefeated = false;

        if (path == null || !File.Exists(path))
            return; // sem arquivo = não derrotado, mantém disponibilidade padrão

        try
        {
            var data = JsonUtility.FromJson<BossSaveData>(File.ReadAllText(path));
            IsDefeated = data != null && data.defeated;
        }
        catch (Exception e)
        {
            Debug.LogError($"[{nameof(BossInteractable)}] Falha ao ler '{path}': {e.Message}", this);
        }

        // Há arquivo: derrotado = indisponível, não derrotado = disponível.
        SetAvailable(!IsDefeated);
        HideIfDefeated();
    }

    /// <summary>Chame quando o boss for vencido. Salva no slot e bloqueia a interação.</summary>
    public void MarkAsDefeated()
    {
        IsDefeated = true;
        WriteState(true);
        SetAvailable(false);
        Defeated?.Invoke(this);
        HideIfDefeated();
    }

    /// <summary>
    /// Boss derrotado some do overworld (modelo, colisor e sensor). O estado continua legível com o objeto
    /// inativo, então mapa e BossProgressManager não são afetados.
    /// </summary>
    private void HideIfDefeated()
    {
        if (IsDefeated)
        {
            gameObject.SetActive(false);
        }
    }

    protected override void OnInteractionStarted(IInteractionContext context)
    {
        base.OnInteractionStarted(context);

        // Registra o encontro (arquivo com defeated = false), se ainda não existir.
        string path = GetFilePath();
        if (path != null && !File.Exists(path))
            WriteState(false);

        StartCombat();
    }

    /// <summary>Inicia o combate contra este boss, usando o bossId como id da instância.</summary>
    public void StartCombat()
    {
        if (combatCaller == null)
        {
            Debug.LogError($"[{nameof(BossInteractable)}] CombatCaller não atribuído em '{name}'.", this);
            return;
        }

        combatCaller.BeginCombat();
    }

    /// <summary>
    /// Grava no slot atual que o boss foi derrotado, sem precisar do BossInteractable carregado
    /// (o combate acontece noutra cena; o overworld lê o arquivo ao recarregar).
    /// </summary>
    public static bool SaveDefeated(string bossId) => WriteState(bossId, true);

    private string GetFilePath() => GetFilePath(bossId);

    private static string GetFilePath(string bossId)
    {
        var slot = SaveSlotAccess.Data;
        if (slot == null || !slot.HasSlotSelected || string.IsNullOrWhiteSpace(bossId))
            return null;

        string safeId = bossId;
        foreach (char c in Path.GetInvalidFileNameChars())
            safeId = safeId.Replace(c, '_');

        return Path.Combine(slot.SlotDirectory, FolderName, safeId + ".json");
    }

    private void WriteState(bool defeated) => WriteState(bossId, defeated);

    private static bool WriteState(string bossId, bool defeated)
    {
        string path = GetFilePath(bossId);
        if (path == null)
        {
            Debug.LogWarning($"[{nameof(BossInteractable)}] Sem slot selecionado ou bossId vazio - estado não salvo.");
            return false;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, JsonUtility.ToJson(new BossSaveData { defeated = defeated }));
            return true;
        }
        catch (Exception e)
        {
            Debug.LogError($"[{nameof(BossInteractable)}] Falha ao salvar '{path}': {e.Message}");
            return false;
        }
    }
}