#if UNITY_EDITOR
using System.Collections.Generic;
using Erumperem.Input;
using UnityEditor;
using UnityEngine;

namespace Erumperem.Editor.Panels
{
    /// <summary>
    /// Mesmo layout de um painel do <see cref="ActivateObjectByInput"/>, sem a parte de input.
    /// </summary>
    [CustomEditor(typeof(PanelAnimationConfig))]
    public sealed class PanelAnimationConfigEditor : UnityEditor.Editor
    {
        private readonly Dictionary<string, bool> _foldouts = new();

        public override void OnInspectorGUI()
        {
            if (targets.Length > 1)
            {
                DrawDefaultInspector();
                return;
            }

            serializedObject.Update();

            EditorGUILayout.HelpBox(
                "Animação deste painel para aberturas que não passam por uma tecla do ActivateObjectByInput " +
                "(botões, NPCs, SetActive direto). O ActivateObjectByInput da cena encontra este componente sozinho. " +
                "Se o painel também estiver na lista do ActivateObjectByInput, aquela configuração tem prioridade.",
                MessageType.Info);

            EditorGUILayout.PropertyField(
                serializedObject.FindProperty("closeOtherPanelsOnOpen"),
                new GUIContent("Fechar outros painéis ao abrir"));

            PanelDotweenSectionGUI.Draw(
                serializedObject,
                serializedObject.FindProperty,
                "config",
                _foldouts);

            EditorGUILayout.Space(4f);
            EditorGUILayout.PropertyField(
                serializedObject.FindProperty("panelsToDisable"),
                new GUIContent("Painéis a fechar junto"),
                true);

            serializedObject.ApplyModifiedProperties();
        }
    }
}
#endif
