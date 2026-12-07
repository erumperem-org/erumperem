using System.IO;
using UnityEngine;

/// <summary>
/// Deletes everything inside the currently selected save slot's folder.
/// Keeps the folder itself and keeps the slot selected in CurrentSlotData.
///
/// Hook <see cref="ClearSlot"/> to a UI Button's OnClick in the Inspector.
/// Does NOT write to CurrentSlotData (SaveSlotManager remains its only writer).
/// </summary>
public class SlotCleaner : MonoBehaviour
{
    /// <summary>
    /// Deletes all files and subfolders inside the current slot's directory.
    /// Void, so it can be used directly in a Button's OnClick.
    /// </summary>
    public void OnEnable()
    {
        GameSaveResetService.ResetSave();
    }
}