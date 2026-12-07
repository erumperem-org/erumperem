using System.IO;
using UnityEngine;

/// <summary>
/// Single entry point for "choosing a save slot".
///
/// Responsibilities:
/// 1) Translate a slot number (0, 1, 2, ...) into a physical path in the
///    format "Application.persistentDataPath/Slot 000";
/// 2) Ensure that slot's folder exists on disk;
/// 3) Write the result into <see cref="CurrentSlotData"/> (ScriptableObject),
///    which is the reference the rest of the game should consult.
///
/// This component is the ONLY writer of CurrentSlotData. Any other system
/// (slot selection UI, save/load system, etc.) should call SelectSlot(int)
/// and then read the result through CurrentSlotData.
/// </summary>
public class SaveSlotManager : MonoBehaviour
{
    [Header("Reference")]
    [Tooltip("ScriptableObject that stores the current session's slot. " +
             "Must be the SAME asset referenced by all other save systems.")]
    [SerializeField]
    private CurrentSlotData currentSlotData;

    [Header("Configuration")]
    [Tooltip("Prefix used to name each slot's folder. " +
             "Final result: <persistentDataPath>/<prefix><N in 000 format> (e.g. \"Slot 000\", \"Slot 001\"...)")]
    [SerializeField]
    private string slotFolderPrefix = "Slot ";

    [Tooltip("If checked, Awake re-selects the slot already chosen in this session, or the default slot if none was chosen yet.")]
    [SerializeField]
    private bool selectSlotOnAwake = false;

    [Tooltip("Slot used by 'Select slot on Awake' when no slot was chosen yet in this session.")]
    [SerializeField]
    private int defaultSlotIndex = 0;

    private const int NoSlot = -1;

    // Static because every scene has its own SaveSlotManager: the player's choice must outlive scene loads.
    // CurrentSlotData can't be used for this check, since its asset may carry a stale serialized slot.
    private static int sessionSlotIndex = NoSlot;

    // Domain Reload is disabled in this project, so statics must be reset by hand on each run.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetSession() => sessionSlotIndex = NoSlot;

    /// <summary>Root path where all slots are stored on this platform.</summary>
    public string SlotsRootPath => Application.persistentDataPath;

    private void Awake()
    {
        if (currentSlotData == null)
        {
            Debug.LogError($"[{nameof(SaveSlotManager)}] No CurrentSlotData assigned in the Inspector.", this);
            return;
        }

        if (selectSlotOnAwake)
        {
            SelectSlot(sessionSlotIndex != NoSlot ? sessionSlotIndex : defaultSlotIndex);
        }

#if UNITY_EDITOR
        lastValidatedDefaultSlotIndex = defaultSlotIndex;
#endif
    }

#if UNITY_EDITOR
    private int? lastValidatedDefaultSlotIndex;

    // Editing "Default Slot Index" in Play Mode switches the slot for real, so it survives the next scene reload
    // (Inspector edits on scene objects are discarded when the scene reloads).
    private void OnValidate()
    {
        if (!Application.isPlaying || lastValidatedDefaultSlotIndex == null || lastValidatedDefaultSlotIndex == defaultSlotIndex)
        {
            return;
        }

        lastValidatedDefaultSlotIndex = defaultSlotIndex;
        SelectSlot(defaultSlotIndex);
    }
#endif

    /// <summary>
    /// Selects the session's active slot: builds the path
    /// "Application.persistentDataPath/Slot 000", creates the folder if it
    /// doesn't exist yet, and updates CurrentSlotData with the index and directory.
    /// </summary>
    /// <param name="slotIndex">Slot number (0, 1, 2, ...).</param>
    public void SelectSlot(int slotIndex)
    {
        if (slotIndex < 0)
        {
            Debug.LogError($"[{nameof(SaveSlotManager)}] Invalid slot index: {slotIndex}. Must be >= 0.");
            return;
        }

        if (currentSlotData == null)
        {
            Debug.LogError($"[{nameof(SaveSlotManager)}] CurrentSlotData not assigned in the Inspector.", this);
            return;
        }

        string fullPath = GetSlotPath(slotIndex);
        EnsureDirectoryExists(fullPath);

        sessionSlotIndex = slotIndex;
        currentSlotData.SetSlot(slotIndex, fullPath);

        Debug.Log($"[{nameof(SaveSlotManager)}] Slot {slotIndex} selected. Directory: {fullPath}");
    }

    /// <summary>
    /// Returns the path a given slot would have on disk, WITHOUT selecting
    /// it and WITHOUT creating the folder. Useful for "choose a slot"
    /// screens that need to check if a save already exists before the
    /// player confirms.
    /// </summary>
    public string GetSlotPath(int slotIndex)
    {
        string folderName = $"{slotFolderPrefix} {slotIndex:000}";
        return Path.Combine(Application.persistentDataPath, folderName);
    }

    /// <summary>Checks whether a folder already exists on disk for the given slot.</summary>
    public bool SlotExistsOnDisk(int slotIndex)
    {
        return Directory.Exists(GetSlotPath(slotIndex));
    }

    /// <summary>
    /// Permanently deletes the folder and all contents of a slot.
    /// If the deleted slot is the currently active one, CurrentSlotData is
    /// also cleared (back to "no slot selected").
    /// </summary>
    public void DeleteSlot(int slotIndex)
    {
        string path = GetSlotPath(slotIndex);

        if (Directory.Exists(path))
        {
            Directory.Delete(path, recursive: true);
            Debug.Log($"[{nameof(SaveSlotManager)}] Slot {slotIndex} deleted ({path}).");
        }

        // sessionSlotIndex is kept on purpose: deleting wipes the slot's contents, not the player's choice,
        // so the next scene's Awake re-selects (and recreates) this same slot instead of the default one.

        if (currentSlotData != null && currentSlotData.SlotIndex == slotIndex)
        {
            currentSlotData.ClearSlot();
        }
    }
    /// <summary>
    /// Deletes ALL contents (files and subfolders) of the currently selected slot,
    /// keeping the slot's folder itself and keeping the slot selected in CurrentSlotData.
    /// Use DeleteSlot(int) if you want to remove the folder and clear the selection.
    /// </summary>
    /// <returns>True if the contents were cleared; false if there is no slot selected or an error occurred.</returns>
    public bool ClearCurrentSlotContents()
    {
        if (currentSlotData == null)
        {
            Debug.LogError($"[{nameof(SaveSlotManager)}] CurrentSlotData not assigned in the Inspector.", this);
            return false;
        }

        int slotIndex = currentSlotData.SlotIndex;
        if (slotIndex < 0)
        {
            Debug.LogWarning($"[{nameof(SaveSlotManager)}] No slot selected; nothing to clear.");
            return false;
        }

        string path = GetSlotPath(slotIndex);

        // Folder missing: just recreate it so the slot stays in a valid, empty state.
        if (!Directory.Exists(path))
        {
            EnsureDirectoryExists(path);
            return true;
        }

        try
        {
            var directory = new DirectoryInfo(path);

            foreach (FileInfo file in directory.GetFiles())
            {
                file.Delete();
            }

            foreach (DirectoryInfo subDirectory in directory.GetDirectories())
            {
                subDirectory.Delete(recursive: true);
            }
        }
        catch (IOException e)
        {
            Debug.LogError($"[{nameof(SaveSlotManager)}] Failed to clear slot {slotIndex} ({path}): {e.Message}", this);
            return false;
        }
        catch (System.UnauthorizedAccessException e)
        {
            Debug.LogError($"[{nameof(SaveSlotManager)}] No permission to clear slot {slotIndex} ({path}): {e.Message}", this);
            return false;
        }

        Debug.Log($"[{nameof(SaveSlotManager)}] Contents of slot {slotIndex} cleared ({path}).");
        return true;
    }

    /// <summary>
    /// Void wrapper of ClearCurrentSlotContents() so it can be hooked to a UI Button's OnClick in the Inspector.
    /// </summary>
    public void ClearCurrentSlotContentsButton()
    {
        ClearCurrentSlotContents();
    }
    
    private void EnsureDirectoryExists(string path)
    {
        if (!Directory.Exists(path))
        {
            Directory.CreateDirectory(path);
        }
    }
}