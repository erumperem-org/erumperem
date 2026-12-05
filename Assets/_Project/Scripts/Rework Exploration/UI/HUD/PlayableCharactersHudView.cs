using System;
using TMPro;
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

    private const string NameChildObjectName = "CharacterName";
    private const string IconChildObjectName = "Portrait";

    public PlayableCharactersHudViewElements playableCharactersHudViewElements;
    public PlayableCharacterController playableCharacterController;
    public CharacterState desiredCharacterRole;

    private PlayableCharacters _shownCharacter;

    void Awake()
    {
        // Cards do painel (ChracterInfo) têm filhos "CharacterName"/"Portrait": usa-os quando existirem,
        // para não depender de referências serializadas que podem apontar para outro card.
        var ownName = FindChild<TMP_Text>(NameChildObjectName);
        if (ownName != null) playableCharactersHudViewElements.name = ownName;
        var ownIcon = FindChild<Image>(IconChildObjectName);
        if (ownIcon != null) playableCharactersHudViewElements.icon = ownIcon;
    }

    void OnEnable()
    {
        _shownCharacter = null;
        RefreshFromController();
    }

    // O papel de cada herói muda por eventos que podem disparar com o painel inativo (ou antes do
    // carregamento terminar). Comparar com o estado atual a cada frame é barato e sempre correto.
    void LateUpdate() => RefreshFromController();

    private void RefreshFromController()
    {
        if (playableCharacterController == null)
        {
            playableCharacterController = FindFirstObjectByType<PlayableCharacterController>();
            if (playableCharacterController == null) return;
        }

        PlayableCharacters current = desiredCharacterRole switch
        {
            CharacterState.InGame => playableCharacterController.InGameCharacter,
            CharacterState.Companion => playableCharacterController.CompanionCharacter,
            CharacterState.Resting => playableCharacterController.RestingCharacter,
            _ => null
        };

        if (current == null || current == _shownCharacter || current.info == null) return;

        _shownCharacter = current;
        UpdateView(current);
    }

    void UpdateView(PlayableCharacters playable)
    {
        if (playableCharactersHudViewElements.icon != null)
            playableCharactersHudViewElements.icon.sprite = playable.info.Icon;
        if (playableCharactersHudViewElements.name != null)
            playableCharactersHudViewElements.name.text = playable.info.DisplayName;
    }

    private T FindChild<T>(string childName) where T : Component
    {
        // Só aceita se houver exatamente um filho com esse nome (evita pegar o card de outro herói
        // caso este componente esteja num objeto pai de vários cards).
        T match = null;
        foreach (var component in GetComponentsInChildren<T>(true))
        {
            if (component.gameObject.name != childName) continue;
            if (match != null) return null;
            match = component;
        }

        return match;
    }
}
