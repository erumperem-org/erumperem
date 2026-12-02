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

        private static readonly string[] SettingsFieldNames =
        {
            "style",
            "duration",
            "delay",
            "ease",
            "slideDirection",
            "slideDistance",
            "scaleMultiplier",
            "rotationDegrees",
            "rotationDirection",
            "animateAlpha",
            "hiddenAlpha"
        };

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
            DrawFoldoutSection(binding, "animator", "Animator", () =>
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
                DrawDotweenSection(binding);
            }

            EditorGUILayout.Space(4f);
            EditorGUILayout.PropertyField(
                binding.FindPropertyRelative("panelsToDisable"),
                new GUIContent("Painéis a fechar junto"),
                true);
        }

        private void DrawDotweenSection(SerializedProperty binding)
        {
            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("DOTween", EditorStyles.boldLabel);

            EditorGUILayout.PropertyField(
                binding.FindPropertyRelative("tweenTarget"),
                new GUIContent(
                    "Alvo padrão",
                    "Usado quando um grupo não define um alvo próprio."));

            EditorGUILayout.PropertyField(
                binding.FindPropertyRelative("canvasGroup"),
                new GUIContent(
                    "CanvasGroup padrão",
                    "Usado pelas animações de fade quando o alvo não possui um CanvasGroup."));

            EditorGUILayout.PropertyField(
                binding.FindPropertyRelative("useScaledTime"),
                new GUIContent(
                    "Usar tempo escalado",
                    "Desmarcado (padrão): anima mesmo com o jogo pausado (Time.timeScale = 0)."));

            SerializedProperty groups = binding.FindPropertyRelative("animationGroups");
            bool hasGroups = groups != null && groups.arraySize > 0;

            if (!hasGroups)
            {
                EditorGUILayout.HelpBox(
                    "Modo simples: uma única animação para o painel. Para separar fundo e conteúdo, crie grupos.",
                    MessageType.None);

                DrawSettings(binding, "openTween", "Entrada");
                DrawSettings(binding, "closeTween", "Saída");

                if (GUILayout.Button("Criar grupo a partir desta configuração"))
                {
                    CreateGroupFromLegacy(binding);
                    serializedObject.ApplyModifiedProperties();
                    GUIUtility.ExitGUI();
                }

                return;
            }

            EditorGUILayout.HelpBox(
                "Os grupos abaixo substituem a animação simples. Use o atraso (delay) de cada grupo para encadear a entrada.",
                MessageType.None);

            for (int i = 0; i < groups.arraySize; i++)
            {
                SerializedProperty group = groups.GetArrayElementAtIndex(i);
                if (DrawGroup(group, i, groups))
                {
                    return;
                }
            }

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("+ Adicionar grupo"))
            {
                AddGroup(binding);
            }

            if (GUILayout.Button("Remover todos"))
            {
                groups.arraySize = 0;
                serializedObject.ApplyModifiedProperties();
                GUIUtility.ExitGUI();
            }

            EditorGUILayout.EndHorizontal();

            DrawFoldoutSection(
                binding,
                "legacyTween",
                "Animação simples (ignorada enquanto houver grupos)",
                () =>
                {
                    DrawSettings(binding, "openTween", "Entrada");
                    DrawSettings(binding, "closeTween", "Saída");
                });
        }

        private bool DrawGroup(SerializedProperty group, int index, SerializedProperty groups)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            Rect header = EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight);
            float x = header.xMax;
            Rect removeRect = NextButtonRect(ref x, header);
            Rect duplicateRect = NextButtonRect(ref x, header);
            Rect downRect = NextButtonRect(ref x, header);
            Rect upRect = NextButtonRect(ref x, header);
            Rect foldoutRect = new(header.x, header.y, upRect.x - header.x - 4f, header.height);

            group.isExpanded = EditorGUI.Foldout(
                foldoutRect,
                group.isExpanded,
                GetGroupLabel(group, index),
                true);

            using (new EditorGUI.DisabledScope(index <= 0))
            {
                if (GUI.Button(upRect, "▲"))
                {
                    groups.MoveArrayElement(index, index - 1);
                    serializedObject.ApplyModifiedProperties();
                    GUIUtility.ExitGUI();
                }
            }

            using (new EditorGUI.DisabledScope(index >= groups.arraySize - 1))
            {
                if (GUI.Button(downRect, "▼"))
                {
                    groups.MoveArrayElement(index, index + 1);
                    serializedObject.ApplyModifiedProperties();
                    GUIUtility.ExitGUI();
                }
            }

            if (GUI.Button(duplicateRect, "⧉"))
            {
                groups.InsertArrayElementAtIndex(index + 1);

                SerializedProperty duplicate = groups.GetArrayElementAtIndex(index + 1);
                duplicate.isExpanded = true;

                SerializedProperty nameProperty = duplicate.FindPropertyRelative("name");
                if (nameProperty != null)
                {
                    nameProperty.stringValue += " (cópia)";
                }

                serializedObject.ApplyModifiedProperties();
                GUIUtility.ExitGUI();
            }

            bool removed = false;
            if (GUI.Button(removeRect, "X"))
            {
                groups.DeleteArrayElementAtIndex(index);
                serializedObject.ApplyModifiedProperties();
                removed = true;
            }

            if (!removed && group.isExpanded)
            {
                EditorGUI.indentLevel++;
                DrawGroupBody(group);
                EditorGUI.indentLevel--;
            }

            EditorGUILayout.EndVertical();

            if (removed)
            {
                GUIUtility.ExitGUI();
            }

            return removed;
        }

        private static void DrawGroupBody(SerializedProperty group)
        {
            EditorGUILayout.PropertyField(
                group.FindPropertyRelative("name"),
                new GUIContent("Nome"));

            EditorGUILayout.PropertyField(
                group.FindPropertyRelative("enabled"),
                new GUIContent("Ativo"));

            EditorGUILayout.PropertyField(
                group.FindPropertyRelative("target"),
                new GUIContent("Alvo (vazio = alvo padrão)"));

            SerializedProperty staggerChildren = group.FindPropertyRelative("staggerChildren");
            EditorGUILayout.PropertyField(
                staggerChildren,
                new GUIContent(
                    "Animar filhos em sequência",
                    "Anima cada filho direto do alvo, um após o outro."));

            if (staggerChildren.boolValue)
            {
                EditorGUILayout.PropertyField(
                    group.FindPropertyRelative("staggerDelay"),
                    new GUIContent("Intervalo entre filhos"));
            }

            EditorGUILayout.Space(2f);
            DrawSettings(group, "openTween", "Entrada");

            SerializedProperty mirror = group.FindPropertyRelative("mirrorCloseFromOpen");
            EditorGUILayout.PropertyField(
                mirror,
                new GUIContent("Espelhar saída da entrada"));

            if (mirror.boolValue)
            {
                EditorGUILayout.HelpBox(
                    "A saída reutiliza a entrada invertendo a direção do slide.",
                    MessageType.None);
            }
            else
            {
                DrawSettings(group, "closeTween", "Saída");
            }
        }

        private void AddGroup(SerializedProperty binding)
        {
            SerializedProperty groups = binding.FindPropertyRelative("animationGroups");
            int index = groups.arraySize;

            groups.arraySize++;
            SerializedProperty group = groups.GetArrayElementAtIndex(index);
            group.isExpanded = true;

            group.FindPropertyRelative("name").stringValue = $"Grupo {index + 1}";

            SerializedProperty target = group.FindPropertyRelative("target");
            SerializedProperty defaultTarget = binding.FindPropertyRelative("tweenTarget");
            if (target != null && defaultTarget != null)
            {
                target.objectReferenceValue = defaultTarget.objectReferenceValue;
            }

            SerializedProperty openTween = group.FindPropertyRelative("openTween");
            if (openTween != null)
            {
                openTween.isExpanded = true;
            }

            serializedObject.ApplyModifiedProperties();
            GUIUtility.ExitGUI();
        }

        private void CreateGroupFromLegacy(SerializedProperty binding)
        {
            SerializedProperty groups = binding.FindPropertyRelative("animationGroups");
            int index = groups.arraySize;

            groups.arraySize++;
            SerializedProperty group = groups.GetArrayElementAtIndex(index);
            group.isExpanded = true;

            group.FindPropertyRelative("name").stringValue = "Grupo 1";
            group.FindPropertyRelative("mirrorCloseFromOpen").boolValue = false;

            SerializedProperty target = group.FindPropertyRelative("target");
            SerializedProperty defaultTarget = binding.FindPropertyRelative("tweenTarget");
            if (target != null && defaultTarget != null)
            {
                target.objectReferenceValue = defaultTarget.objectReferenceValue;
            }

            CopySettings(
                binding.FindPropertyRelative("openTween"),
                group.FindPropertyRelative("openTween"));

            CopySettings(
                binding.FindPropertyRelative("closeTween"),
                group.FindPropertyRelative("closeTween"));

            SerializedProperty openTween = group.FindPropertyRelative("openTween");
            if (openTween != null)
            {
                openTween.isExpanded = true;
            }
        }

        private void DrawFoldoutSection(
            SerializedProperty binding,
            string key,
            string label,
            Action drawContents)
        {
            string foldoutKey = binding.propertyPath + "/" + key;
            _foldouts.TryGetValue(foldoutKey, out bool expanded);

            expanded = EditorGUILayout.Foldout(expanded, label, true);
            _foldouts[foldoutKey] = expanded;

            if (!expanded)
            {
                return;
            }

            EditorGUI.indentLevel++;
            drawContents();
            EditorGUI.indentLevel--;
        }

        private static void DrawSettings(
            SerializedProperty parent,
            string propertyName,
            string label)
        {
            SerializedProperty settings = parent.FindPropertyRelative(propertyName);
            if (settings == null)
            {
                return;
            }

            EditorGUILayout.PropertyField(settings, new GUIContent(label), true);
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

        private static string GetGroupLabel(SerializedProperty group, int index)
        {
            string name = group.FindPropertyRelative("name").stringValue;
            UnityEngine.Object target = group.FindPropertyRelative("target").objectReferenceValue;

            if (string.IsNullOrWhiteSpace(name))
            {
                name = target != null ? target.name : $"Grupo {index + 1}";
            }

            bool enabled = group.FindPropertyRelative("enabled").boolValue;
            return enabled ? name : $"{name} (desativado)";
        }

        private static void CopySettings(
            SerializedProperty source,
            SerializedProperty destination)
        {
            if (source == null || destination == null)
            {
                return;
            }

            foreach (string fieldName in SettingsFieldNames)
            {
                CopyValue(
                    source.FindPropertyRelative(fieldName),
                    destination.FindPropertyRelative(fieldName));
            }
        }

        private static void CopyValue(
            SerializedProperty source,
            SerializedProperty destination)
        {
            if (source == null || destination == null)
            {
                return;
            }

            switch (source.propertyType)
            {
                case SerializedPropertyType.Integer:
                case SerializedPropertyType.LayerMask:
                case SerializedPropertyType.Enum:
                    destination.intValue = source.intValue;
                    break;

                case SerializedPropertyType.Boolean:
                    destination.boolValue = source.boolValue;
                    break;

                case SerializedPropertyType.Float:
                    destination.floatValue = source.floatValue;
                    break;

                case SerializedPropertyType.String:
                    destination.stringValue = source.stringValue;
                    break;

                case SerializedPropertyType.Vector2:
                    destination.vector2Value = source.vector2Value;
                    break;

                case SerializedPropertyType.Vector3:
                    destination.vector3Value = source.vector3Value;
                    break;

                case SerializedPropertyType.Color:
                    destination.colorValue = source.colorValue;
                    break;

                case SerializedPropertyType.ObjectReference:
                    destination.objectReferenceValue = source.objectReferenceValue;
                    break;
            }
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
