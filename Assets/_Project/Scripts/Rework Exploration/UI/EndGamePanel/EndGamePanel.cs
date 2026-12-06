using UnityEngine;
using System;
using System.Collections;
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
            playableCharacterController = FindAnyObjectByType<PlayableCharacterController>(FindObjectsInactive.Include);
            if (playableCharacterController == null) return;
        }

        StartCoroutine(ShowPanelWhenCharacterIsReady());
    }

    // O painel abre no Start do overworld, antes de o save assíncrono definir o personagem em jogo.
    private IEnumerator ShowPanelWhenCharacterIsReady()
    {
        foreach (var panelCharacter in panels)
        {
            panelCharacter.panel.SetActive(false);
        }

        while (playableCharacterController.IsLoadingState || playableCharacterController.InGameCharacter == null)
        {
            yield return null;
        }

        string characterID = playableCharacterController.InGameCharacter.CharacterId;

        foreach (var panelCharacter in panels)
        {
            bool isActive = panelCharacter.ID.CharacterId == characterID;
            panelCharacter.panel.SetActive(isActive);
        }
    }
}
