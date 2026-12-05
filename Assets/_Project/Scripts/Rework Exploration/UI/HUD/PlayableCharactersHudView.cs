using System;
using System.Collections.Generic;
using BarSystem.Bars.Stamina;
using TMPro;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UI;

public class PlayableCharactersHudView : MonoBehaviour
{
    [Serializable]
    public struct PlayableCharactersHudViewElements
    {
        public Image icon;
        public TMP_Text name;
    }

    public PlayableCharactersHudViewElements playableCharactersHudViewElements;
    public PlayableCharacterController playableCharacterController;
    public CharacterState desiredCharacterRole;
    void Awake()
    {
        switch (desiredCharacterRole)
        {
            case CharacterState.InGame:
                playableCharacterController.OnCharacterEnteredInGame += UpdateView;
                break;
            case CharacterState.Companion:
                playableCharacterController.OnCharacterEnteredCompanion += UpdateView;

                break;
            case CharacterState.Resting:
                playableCharacterController.OnCharacterEnteredResting += UpdateView;
                break;
        }
    }

    void OnEnable()
    {
        if (playableCharacterController == null) return;
        PlayableCharacters current = null;
        switch (desiredCharacterRole)
        {
            case CharacterState.InGame: current = playableCharacterController.InGameCharacter; break;
            case CharacterState.Companion: current = playableCharacterController.CompanionCharacter; break;
            case CharacterState.Resting: current = playableCharacterController.RestingCharacter; break;
        }
        if (current != null && current.info != null) UpdateView(current);
    }

    void OnDestroy()
    {
        switch (desiredCharacterRole)
        {
            case CharacterState.InGame:
                playableCharacterController.OnCharacterEnteredInGame -= UpdateView;
                break;
            case CharacterState.Companion:
                playableCharacterController.OnCharacterEnteredCompanion -= UpdateView;

                break;
            case CharacterState.Resting:
                playableCharacterController.OnCharacterEnteredResting -= UpdateView;
                break;
        }
    }

    void UpdateView(PlayableCharacters playable)
    {
        playableCharactersHudViewElements.icon.sprite = playable.info.Icon;
        playableCharactersHudViewElements.name.text = playable.info.DisplayName;
    }
}
