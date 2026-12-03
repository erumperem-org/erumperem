#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using Erumperem.Input;
using UnityEditor;
using UnityEngine;

namespace Erumperem.Editor.Panels
{
    /// <summary>
    /// Seção "DOTween" (alvo padrão, grupos, animação simples) compartilhada pelo inspetor do
    /// <see cref="ActivateObjectByInput"/> e do <see cref="PanelAnimationConfig"/>.
    /// Os campos são lidos por nome através de <c>find</c>, então funciona tanto para um
    /// PanelBinding dentro de uma lista quanto para os campos de raiz de um componente.
    /// </summary>
    internal static class PanelDotweenSectionGUI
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

        public static void Draw(
            SerializedObject serializedObject,
            Func<string, SerializedProperty> find,
            string foldoutKeyPrefix,
            Dictionary<string, bool> foldouts)
        {
            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("DOTween", EditorStyles.boldLabel);

            EditorGUILayout.PropertyField(
                find("tweenTarget"),
                new GUIContent(
                    "Alvo padrão",
                    "Usado quando um grupo não define um alvo próprio."));

            EditorGUILayout.PropertyField(
                find("canvasGroup"),
                new GUIContent(
                    "CanvasGroup padrão",
                    "Usado pelas animações de fade quando o alvo não possui um CanvasGroup."));

            EditorGUILayout.PropertyField(
                find("useScaledTime"),
                new GUIContent(
                    "Usar tempo escalado",
                    "Desmarcado (padrão): anima mesmo com o jogo pausado (Time.timeScale = 0)."));

            SerializedProperty groups = find("animationGroups");
            bool hasGroups = groups != null && groups.arraySize > 0;

            if (!hasGroups)
            {
                EditorGUILayout.HelpBox(
                    "Modo simples: uma única animação para o painel. Para separar fundo e conteúdo, crie grupos.",
                    MessageType.None);

                DrawSettings(find("openTween"), "Entrada");
                DrawSettings(find("closeTween"), "Saída");

                if (GUILayout.Button("Criar grupo a partir desta configuração"))
                {
                    CreateGroupFromLegacy(find);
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
                if (DrawGroup(serializedObject, group, i, groups))
                {
                    return;
                }
            }

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("+ Adicionar grupo"))
            {
                AddGroup(serializedObject, find);
            }

            if (GUILayout.Button("Remover todos"))
            {
                groups.arraySize = 0;
                serializedObject.ApplyModifiedProperties();
                GUIUtility.ExitGUI();
            }

            EditorGUILayout.EndHorizontal();

            DrawFoldoutSection(
                foldouts,
                foldoutKeyPrefix + "/legacyTween",
                "Animação simples (ignorada enquanto houver grupos)",
                () =>
                {
                    DrawSettings(find("openTween"), "Entrada");
                    DrawSettings(find("closeTween"), "Saída");
                });
        }

        public static Rect NextButtonRect(ref float x, Rect header)
        {
            x -= MiniButtonWidth;
            Rect rect = new(x, header.y, MiniButtonWidth, header.height);
            x -= MiniButtonSpacing;
            return rect;
        }

        public static void DrawFoldoutSection(
            Dictionary<string, bool> foldouts,
            string foldoutKey,
            string label,
            Action drawContents)
        {
            foldouts.TryGetValue(foldoutKey, out bool expanded);

            expanded = EditorGUILayout.Foldout(expanded, label, true);
            foldouts[foldoutKey] = expanded;

            if (!expanded)
            {
                return;
            }

            EditorGUI.indentLevel++;
            drawContents();
            EditorGUI.indentLevel--;
        }

        private static bool DrawGroup(
            SerializedObject serializedObject,
            SerializedProperty group,
            int index,
            SerializedProperty groups)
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

                EditorGUILayout.PropertyField(
                    group.FindPropertyRelative("excludedChildren"),
                    new GUIContent(
                        "Filhos fora da sequência",
                        "Filhos diretos do alvo que não entram na sequência, por exemplo um filho com grupo próprio."),
                    true);
            }

            EditorGUILayout.Space(2f);
            DrawSettings(group.FindPropertyRelative("openTween"), "Entrada");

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
                DrawSettings(group.FindPropertyRelative("closeTween"), "Saída");
            }
        }

        private static void AddGroup(
            SerializedObject serializedObject,
            Func<string, SerializedProperty> find)
        {
            SerializedProperty groups = find("animationGroups");
            int index = groups.arraySize;

            groups.arraySize++;
            SerializedProperty group = groups.GetArrayElementAtIndex(index);
            group.isExpanded = true;

            group.FindPropertyRelative("name").stringValue = $"Grupo {index + 1}";

            SerializedProperty target = group.FindPropertyRelative("target");
            SerializedProperty defaultTarget = find("tweenTarget");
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

        private static void CreateGroupFromLegacy(Func<string, SerializedProperty> find)
        {
            SerializedProperty groups = find("animationGroups");
            int index = groups.arraySize;

            groups.arraySize++;
            SerializedProperty group = groups.GetArrayElementAtIndex(index);
            group.isExpanded = true;

            group.FindPropertyRelative("name").stringValue = "Grupo 1";
            group.FindPropertyRelative("mirrorCloseFromOpen").boolValue = false;

            SerializedProperty target = group.FindPropertyRelative("target");
            SerializedProperty defaultTarget = find("tweenTarget");
            if (target != null && defaultTarget != null)
            {
                target.objectReferenceValue = defaultTarget.objectReferenceValue;
            }

            CopySettings(find("openTween"), group.FindPropertyRelative("openTween"));
            CopySettings(find("closeTween"), group.FindPropertyRelative("closeTween"));

            SerializedProperty openTween = group.FindPropertyRelative("openTween");
            if (openTween != null)
            {
                openTween.isExpanded = true;
            }
        }

        private static void DrawSettings(SerializedProperty settings, string label)
        {
            if (settings == null)
            {
                return;
            }

            EditorGUILayout.PropertyField(settings, new GUIContent(label), true);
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
}
#endif
