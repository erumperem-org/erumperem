using UnityEngine;
using System;
using System.Collections.Generic;
using Erumperem.Characters;
public class EndGamePanel : MonoBehaviour
{
    [Serializable]
    public struct PanelCharacter
    {
        public GameObject panel;
        public AllyCharacterStatDefinition ID;
    }

    [SerializeField]
    public PlayableCharacterController playableCharacterController;
    public List<PanelCharacter> panels = new List<PanelCharacter>();

    void OnEnable()
    {
        if(playableCharacterController == null)
        {
            Debug.LogError($"[{nameof(EndGamePanel)}] 'playableCharacterController' não atribuído em '{name}'.", this);
            FindAnyObjectByType<PlayableCharacterController>(FindObjectsInactive.Include);
        }

        string characterID = playableCharacterController.InGameCharacter.CharacterId;

        foreach (var panelCharacter in panels)
        {
            bool isActive = panelCharacter.ID.CharacterId == characterID;
            panelCharacter.panel.SetActive(isActive);
        }
    }
}
