using UnityEngine;

namespace Erumperem.Input
{
    /// <summary>
    /// Added at runtime by <see cref="ActivateObjectByInput"/> to automatically animated panels.
    /// Routes direct SetActive(true) calls (UnityEvents, legacy scripts) through the panel's open animation.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PanelActivationWatcher : MonoBehaviour
    {
        private bool _armed;

        internal void Arm()
        {
            _armed = true;
        }

        private void OnEnable()
        {
            if (_armed)
            {
                ActivateObjectByInput.NotifyPanelEnabledExternally(gameObject);
            }
        }

        private void OnDisable()
        {
            if (_armed)
            {
                ActivateObjectByInput.NotifyPanelDisabledExternally(gameObject);
            }
        }
    }
}
