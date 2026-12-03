using UnityEngine;

namespace Systems.Audio
{
    /// <summary>
    /// Acople este script na raiz do GameObject do seu Menu (ex: Painel de Pausa, Inventário).
    /// O som tocará automaticamente baseando-se no ciclo de vida do objeto, ignorando
    /// se ele foi aberto por um clique, pela tecla ESC ou pela tecla I.
    /// </summary>
    public class UIMenuAudio : MonoBehaviour
    {
        [Header("Menu Sounds (Nomes no AudioManager)")]
        [Tooltip("Som a tocar quando o GameObject for ativado (Menu Abrir)")]
        public string onOpenSound = "MenuOpen";
        
        [Tooltip("Som a tocar quando o GameObject for desativado (Menu Fechar)")]
        public string onCloseSound = "MenuClose";

        private bool _isQuitting = false;
        private bool _closeSoundPlayed;
        private PanelTransition _paperTransition;

        private void Awake()
        {
            _paperTransition = GetComponentInChildren<PanelTransition>(true);
        }

        private void OnApplicationQuit()
        {
            _isQuitting = true;
        }

        private void OnEnable()
        {
            _closeSoundPlayed = false;
            // Toca o som global de UI através do AudioManager
            if (AudioManager.instance != null && !string.IsNullOrEmpty(onOpenSound))
            {
                AudioManager.instance.PlayUISFX(onOpenSound);
            }
        }

        private void Update()
        {
            // Painéis com animação de saída: toca ao começar a fechar, não ao desativar.
            if (!_closeSoundPlayed && ((_paperTransition != null && _paperTransition.IsClosing)
                || Erumperem.Input.ActivateObjectByInput.IsPanelClosing(gameObject)))
            {
                PlayCloseSound();
            }
        }

        private void OnDisable()
        {
            // Evita tocar o som de fechar menu quando a cena inteira está a ser destruída/fechada
            if (_isQuitting) return;

            // Fechamento sem animação (SetActive direto): ainda não tocou.
            PlayCloseSound();
        }

        private void PlayCloseSound()
        {
            if (_closeSoundPlayed) return;
            _closeSoundPlayed = true;
            if (AudioManager.instance != null && !string.IsNullOrEmpty(onCloseSound))
            {
                AudioManager.instance.PlayUISFX(onCloseSound);
            }
        }
    }
}