#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using Erumperem.Input;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Erumperem.Editor.Panels
{
    /// <summary>
    /// Inspector dedicado do ActivateObjectByInput. Mostra cada painel como um cartão
    /// e permite compor a animação com grupos de DOTween (fundo, conteúdo, etc.).
    /// </summary>
    [CustomEditor(typeof(ActivateObjectByInput))]
    public sealed class ActivateObjectByInputEditor : UnityEditor.Editor
    {
        private const float MiniButtonWidth = 22f;
        private const float MiniButtonSpacing = 2f;

        private readonly Dictionary<string, bool> _foldouts = new();

        private SerializedProperty _panelBindings;
        private SerializedProperty _closeAnimationDuration;

        private void OnEnable()
        {
            _panelBindings = serializedObject.FindProperty("_panelBindings");
            _closeAnimationDuration = serializedObject.FindProperty("_closeAnimationDuration");
        }

        public override void OnInspectorGUI()
        {
            if (targets.Length > 1)
            {
                DrawDefaultInspector();
                return;
            }

            serializedObject.Update();

            EditorGUILayout.HelpBox(
                "Cada item associa uma tecla opcional a um painel. Desative a escuta de tecla para registrar o painel apenas para botões e rotas estáticas. No modo DOTween, use grupos para compor animações: " +
                "por exemplo, um grupo para o fundo com fade e outro para o conteúdo com slide/escala.",
                MessageType.Info);

            if (_closeAnimationDuration != null)
            {
                EditorGUILayout.PropertyField(
                    _closeAnimationDuration,
                    new GUIContent("Duração do fechamento (Animator)"));
            }

            EditorGUILayout.Space(6f);
            DrawBindings();

            serializedObject.ApplyModifiedProperties();
        }

        private void DrawBindings()
        {
            EditorGUILayout.LabelField("Painéis", EditorStyles.boldLabel);

            if (_panelBindings == null)
            {
                EditorGUILayout.HelpBox("Campo _panelBindings não encontrado.", MessageType.Error);
                return;
            }

            if (_panelBindings.arraySize == 0)
            {
                EditorGUILayout.HelpBox(
                    "Nenhum painel configurado. Adicione um painel abaixo.",
                    MessageType.None);
            }

            for (int i = 0; i < _panelBindings.arraySize; i++)
            {
                SerializedProperty binding = _panelBindings.GetArrayElementAtIndex(i);
                if (DrawBinding(binding, i))
                {
                    break;
                }
            }

            EditorGUILayout.Space(4f);
            if (GUILayout.Button("+ Adicionar painel", GUILayout.Height(24f)))
            {
                AddBinding();
            }
        }

        private void AddBinding()
        {
            int index = _panelBindings.arraySize;
            _panelBindings.arraySize++;
            SerializedProperty binding = _panelBindings.GetArrayElementAtIndex(index);
            binding.isExpanded = true;

            SerializedProperty key = binding.FindPropertyRelative("activationKey");
            if (key != null)
            {
                key.intValue = (int)Key.E;
            }

            SerializedProperty listenForInput = binding.FindPropertyRelative("listenForInput");
            if (listenForInput != null)
            {
                listenForInput.boolValue = true;
            }

            SerializedProperty closeOtherPanels = binding.FindPropertyRelative("closeOtherPanelsOnOpen");
            if (closeOtherPanels != null)
            {
                closeOtherPanels.boolValue = true;
            }

            serializedObject.ApplyModifiedProperties();
            GUIUtility.ExitGUI();
        }

        private bool DrawBinding(SerializedProperty binding, int index)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            Rect header = EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight);
            float x = header.xMax;
            Rect removeRect = NextButtonRect(ref x, header);
            Rect downRect = NextButtonRect(ref x, header);
            Rect upRect = NextButtonRect(ref x, header);
            Rect foldoutRect = new(header.x, header.y, upRect.x - header.x - 4f, header.height);

            binding.isExpanded = EditorGUI.Foldout(
                foldoutRect,
                binding.isExpanded,
                GetBindingLabel(binding),
                true);

            using (new EditorGUI.DisabledScope(index <= 0))
            {
                if (GUI.Button(upRect, "▲"))
                {
                    _panelBindings.MoveArrayElement(index, index - 1);
                    serializedObject.ApplyModifiedProperties();
                    GUIUtility.ExitGUI();
                }
            }

            using (new EditorGUI.DisabledScope(index >= _panelBindings.arraySize - 1))
            {
                if (GUI.Button(downRect, "▼"))
                {
                    _panelBindings.MoveArrayElement(index, index + 1);
                    serializedObject.ApplyModifiedProperties();
                    GUIUtility.ExitGUI();
                }
            }

            bool removed = false;
            if (GUI.Button(removeRect, "X"))
            {
                _panelBindings.DeleteArrayElementAtIndex(index);
                serializedObject.ApplyModifiedProperties();
                removed = true;
            }

            if (!removed && binding.isExpanded)
            {
                EditorGUI.indentLevel++;
                DrawBindingBody(binding);
                EditorGUI.indentLevel--;
            }

            EditorGUILayout.EndVertical();

            if (removed)
            {
                GUIUtility.ExitGUI();
            }

            return removed;
        }

        private static Rect NextButtonRect(ref float x, Rect header)
        {
            x -= MiniButtonWidth;
            Rect rect = new(x, header.y, MiniButtonWidth, header.height);
            x -= MiniButtonSpacing;
            return rect;
        }

        private void DrawBindingBody(SerializedProperty binding)
        {
            EditorGUILayout.PropertyField(
                binding.FindPropertyRelative("activationKey"),
                new GUIContent("Tecla de ativação"));

            EditorGUILayout.PropertyField(
                binding.FindPropertyRelative("listenForInput"),
                new GUIContent("Ouvir tecla de ativação"));

            EditorGUILayout.PropertyField(
                binding.FindPropertyRelative("panelObject"),
                new GUIContent("Painel"));

            EditorGUILayout.PropertyField(
                binding.FindPropertyRelative("closeOtherPanelsOnOpen"),
                new GUIContent("Fechar outros painéis ao abrir"));

            EditorGUILayout.Space(4f);
            PanelDotweenSectionGUI.DrawFoldoutSection(_foldouts, binding.propertyPath + "/animator", "Animator", () =>
            {
                EditorGUILayout.PropertyField(
                    binding.FindPropertyRelative("animator"),
                    new GUIContent("Animator principal"));

                EditorGUILayout.PropertyField(
                    binding.FindPropertyRelative("openTrigger"),
                    new GUIContent("Trigger de abertura"));

                EditorGUILayout.PropertyField(
                    binding.FindPropertyRelative("closeTrigger"),
                    new GUIContent("Trigger de fechamento"));

                EditorGUILayout.PropertyField(
                    binding.FindPropertyRelative("additionalAnimators"),
                    new GUIContent("Animators adicionais"),
                    true);
            });

            SerializedProperty modeProperty = binding.FindPropertyRelative("animationMode");
            EditorGUILayout.PropertyField(modeProperty, new GUIContent("Modo de animação"));

            var mode = (ActivateObjectByInput.PanelAnimationMode)modeProperty.intValue;
            if (mode != ActivateObjectByInput.PanelAnimationMode.Animator)
            {
                PanelDotweenSectionGUI.Draw(
                    serializedObject,
                    binding.FindPropertyRelative,
                    binding.propertyPath,
                    _foldouts);
            }

            EditorGUILayout.Space(4f);
            EditorGUILayout.PropertyField(
                binding.FindPropertyRelative("panelsToDisable"),
                new GUIContent("Painéis a fechar junto"),
                true);
        }

        private static string GetBindingLabel(SerializedProperty binding)
        {
            SerializedProperty key = binding.FindPropertyRelative("activationKey");
            SerializedProperty panel = binding.FindPropertyRelative("panelObject");

            string keyLabel = key != null ? ((Key)key.intValue).ToString() : "?";
            string panelLabel = panel?.objectReferenceValue != null
                ? panel.objectReferenceValue.name
                : "Sem painel";

            return $"{keyLabel}  →  {panelLabel}";
        }
    }

    /// <summary>
    /// Mostra apenas os campos relevantes para o estilo escolhido. Isso deixa o DOTween
    /// bem mais compacto no inspetor (slide, escala, rotação e alpha aparecem só quando usados).
    /// </summary>
    [CustomPropertyDrawer(typeof(ActivateObjectByInput.DotweenAnimationSettings))]
    public sealed class DotweenAnimationSettingsDrawer : PropertyDrawer
    {
        private static readonly string[] AlwaysFields =
        {
            "style",
            "duration",
            "delay",
            "ease"
        };

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            if (!property.isExpanded)
            {
                return EditorGUIUtility.singleLineHeight;
            }

            float height = EditorGUIUtility.singleLineHeight
                + EditorGUIUtility.standardVerticalSpacing;

            foreach (SerializedProperty child in GetVisibleFields(property))
            {
                height += EditorGUI.GetPropertyHeight(child, true)
                    + EditorGUIUtility.standardVerticalSpacing;
            }

            return height;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);

            Rect foldoutRect = new(
                position.x,
                position.y,
                position.width,
                EditorGUIUtility.singleLineHeight);

            property.isExpanded = EditorGUI.Foldout(
                foldoutRect,
                property.isExpanded,
                label,
                true);

            if (property.isExpanded)
            {
                var fields = new List<SerializedProperty>(GetVisibleFields(property));

                EditorGUI.indentLevel++;
                float y = foldoutRect.yMax + EditorGUIUtility.standardVerticalSpacing;

                foreach (SerializedProperty child in fields)
                {
                    float height = EditorGUI.GetPropertyHeight(child, true);
                    EditorGUI.PropertyField(
                        new Rect(position.x, y, position.width, height),
                        child,
                        true);

                    y += height + EditorGUIUtility.standardVerticalSpacing;
                }

                EditorGUI.indentLevel--;
            }

            EditorGUI.EndProperty();
        }

        private static IEnumerable<SerializedProperty> GetVisibleFields(SerializedProperty property)
        {
            foreach (string fieldName in AlwaysFields)
            {
                SerializedProperty field = property.FindPropertyRelative(fieldName);
                if (field != null)
                {
                    yield return field;
                }
            }

            SerializedProperty styleProperty = property.FindPropertyRelative("style");
            var style = (ActivateObjectByInput.DotweenAnimationStyle)styleProperty.intValue;

            if (IncludesSlide(style))
            {
                yield return property.FindPropertyRelative("slideDirection");
                yield return property.FindPropertyRelative("slideDistance");
            }

            if (IncludesScale(style))
            {
                yield return property.FindPropertyRelative("scaleMultiplier");
            }

            if (IncludesRotation(style))
            {
                yield return property.FindPropertyRelative("rotationDegrees");
                yield return property.FindPropertyRelative("rotationDirection");
            }

            SerializedProperty animateAlpha = property.FindPropertyRelative("animateAlpha");
            bool isFadeStyle = style == ActivateObjectByInput.DotweenAnimationStyle.Fade;
            bool alphaEnabled = isFadeStyle || animateAlpha.boolValue;

            if (!isFadeStyle)
            {
                yield return animateAlpha;
            }

            if (alphaEnabled)
            {
                yield return property.FindPropertyRelative("hiddenAlpha");
            }
        }

        private static bool IncludesSlide(ActivateObjectByInput.DotweenAnimationStyle style)
        {
            return style == ActivateObjectByInput.DotweenAnimationStyle.Slide
                || style == ActivateObjectByInput.DotweenAnimationStyle.SlideAndScale
                || style == ActivateObjectByInput.DotweenAnimationStyle.SlideAndRotate
                || style == ActivateObjectByInput.DotweenAnimationStyle.SlideScaleAndRotate;
        }

        private static bool IncludesScale(ActivateObjectByInput.DotweenAnimationStyle style)
        {
            return style == ActivateObjectByInput.DotweenAnimationStyle.Scale
                || style == ActivateObjectByInput.DotweenAnimationStyle.SlideAndScale
                || style == ActivateObjectByInput.DotweenAnimationStyle.ScaleAndRotate
                || style == ActivateObjectByInput.DotweenAnimationStyle.SlideScaleAndRotate;
        }

        private static bool IncludesRotation(ActivateObjectByInput.DotweenAnimationStyle style)
        {
            return style == ActivateObjectByInput.DotweenAnimationStyle.Rotate
                || style == ActivateObjectByInput.DotweenAnimationStyle.SlideAndRotate
                || style == ActivateObjectByInput.DotweenAnimationStyle.ScaleAndRotate
                || style == ActivateObjectByInput.DotweenAnimationStyle.SlideScaleAndRotate;
        }
    }
}
#endif
