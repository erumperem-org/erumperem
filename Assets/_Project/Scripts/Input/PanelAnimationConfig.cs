using System.Collections.Generic;
using UnityEngine;

namespace Erumperem.Input
{
    /// <summary>
    /// Animação DOTween de um painel que não está listado em nenhum <see cref="ActivateObjectByInput"/>.
    /// Coloque na raiz do painel: o <see cref="ActivateObjectByInput"/> da cena encontra este componente
    /// (mesmo com o painel inativo) e passa a animar o painel em qualquer abertura/fechamento,
    /// seja por <see cref="ActivateObjectByInput.TryOpenPanel"/>, por TryClosePanel ou por SetActive direto.
    /// Os campos seguem o mesmo layout de um painel do <see cref="ActivateObjectByInput"/>, sem a parte de input.
    /// Se o painel também estiver configurado no <see cref="ActivateObjectByInput"/>, aquela configuração tem prioridade.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PanelAnimationConfig : MonoBehaviour
    {
        [Header("Panel")]
        [Tooltip("Quando habilitado, abrir este painel fecha todos os outros painéis vinculados ao mesmo ActivateObjectByInput.")]
        public bool closeOtherPanelsOnOpen = true;

        [Tooltip("Painéis que serão fechados quando este abrir.")]
        public List<GameObject> panelsToDisable = new();

        [Header("DOTween target")]
        [Tooltip("RectTransform usado como alvo padrão. Se vazio, usa o RectTransform do próprio painel.")]
        public RectTransform tweenTarget;

        [Tooltip("CanvasGroup padrão usado pelas animações de alpha. Se vazio, tenta encontrar (ou cria) no painel.")]
        public CanvasGroup canvasGroup;

        [Tooltip("Quando desmarcado (padrão), a animação usa tempo não escalado e continua funcionando com o jogo pausado.")]
        public bool useScaledTime;

        [Tooltip("Configuração aplicada ao abrir quando nenhum grupo estiver configurado.")]
        public ActivateObjectByInput.DotweenAnimationSettings openTween = new()
        {
            style = ActivateObjectByInput.DotweenAnimationStyle.Fade
        };

        [Tooltip("Configuração aplicada ao fechar quando nenhum grupo estiver configurado.")]
        public ActivateObjectByInput.DotweenAnimationSettings closeTween = new()
        {
            style = ActivateObjectByInput.DotweenAnimationStyle.Fade
        };

        [Header("DOTween groups")]
        [Tooltip("Quando houver pelo menos um grupo, ele substitui a configuração única acima. Use grupos para compor animações diferentes, como fundo com fade e conteúdo com slide/escala.")]
        public List<ActivateObjectByInput.DotweenAnimationGroup> animationGroups = new();
    }
}
