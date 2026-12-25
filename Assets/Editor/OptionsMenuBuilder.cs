using System;
using DoorToHeaven.UI;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.EditorTools
{
    /// <summary>
    /// Outil d'éditeur (étape 44) : dessine le menu des options (OptionsPanel), utilisé par le menu principal, la base et la mission.
    /// Les réglages eux-mêmes sont dans OptionCatalog : en ajouter un ne demande pas de reconstruire les scènes.
    /// </summary>
    internal static class OptionsMenuBuilder
    {
        internal static OptionsPanel Build(Transform root, int uiLayer, Font font)
        {
            RectTransform panel = SaveMenusBuilder.CreateFullScreen("OptionsPanel", root, uiLayer, new Color(0.02f, 0.03f, 0.04f));
            Text title = CombatTestSceneBuilder.CreateUiText("Title", panel, uiLayer, font, 48, FontStyle.Bold, TextAnchor.MiddleCenter, "OPTIONS");
            SaveMenusBuilder.Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(1400f, 70f));

            // Haut : un bouton par onglet.
            int count = Enum.GetValues(typeof(OptionTab)).Length;
            var tabs = new Button[count];
            for (int i = 0; i < count; i++)
            {
                tabs[i] = CombatTestSceneBuilder.CreateUiButton("Tab_" + (OptionTab)i, panel, uiLayer, font, new Vector2(0.5f, 1f),
                    new Vector2((i - (count - 1) / 2f) * 270f, -140f), new Vector2(256f, 64f), SaveMenusBuilder.SecondaryButtonColor,
                    OptionCatalog.GetTabName((OptionTab)i), out _, 24);
            }

            // Milieu : les lignes de l'onglet, les unes sous les autres.
            RectTransform list = SaveMenusBuilder.CreateGroup("Rows", panel, uiLayer);
            CombatTestSceneBuilder.StretchInParent(list, new Vector2(320f, 150f), new Vector2(-320f, -240f));
            var layout = list.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 12f;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            OptionRow row = CreateRowTemplate(list, uiLayer, font);

            // Onglet COMMANDES : deux colonnes (action, touche).
            RectTransform controls = SaveMenusBuilder.CreateGroup("Controls", panel, uiLayer);
            CombatTestSceneBuilder.StretchInParent(controls, new Vector2(220f, 150f), new Vector2(-220f, -240f));
            controls.gameObject.AddComponent<Image>().color = SaveMenusBuilder.RowColor;
            var labels = new Text[2];
            var keys = new Text[2];
            for (int column = 0; column < 2; column++)
            {
                labels[column] = CreateColumn("Labels_" + (column + 1), controls, uiLayer, font, column * 0.5f, 0.30f, Color.white, FontStyle.Normal);
                keys[column] = CreateColumn("Keys_" + (column + 1), controls, uiLayer, font, column * 0.5f + 0.30f, 0.20f,
                    SaveMenusBuilder.MessageColor, FontStyle.Bold);
            }
            controls.gameObject.SetActive(false);

            HelpPage help = TipsBuilder.BuildHelpPage(panel, uiLayer, font); // étape 60

            // Bas : valeurs de départ et retour.
            Button back = CombatTestSceneBuilder.CreateUiButton("BackButton", panel, uiLayer, font, new Vector2(0f, 0f),
                new Vector2(100f, 40f), new Vector2(320f, 76f), SaveMenusBuilder.SecondaryButtonColor, "RETOUR", out _, 26);
            Button reset = CombatTestSceneBuilder.CreateUiButton("ResetButton", panel, uiLayer, font, new Vector2(1f, 0f),
                new Vector2(-100f, 40f), new Vector2(420f, 76f), SaveMenusBuilder.SecondaryButtonColor, "VALEURS DE DÉPART", out _, 26);
            panel.gameObject.SetActive(false);

            OptionsPanel component = root.gameObject.AddComponent<OptionsPanel>();
            component.Configure(panel.gameObject, tabs, list, row, controls.gameObject, labels, keys, help, reset, back);
            return component;
        }

        private static OptionRow CreateRowTemplate(Transform list, int uiLayer, Font font)
        {
            RectTransform row = SaveMenusBuilder.CreateGroup("OptionRowTemplate", list, uiLayer);
            row.gameObject.AddComponent<Image>().color = SaveMenusBuilder.RowColor;
            row.gameObject.AddComponent<LayoutElement>().preferredHeight = 96f;

            Text label = CombatTestSceneBuilder.CreateUiText("Label", row, uiLayer, font, 27, FontStyle.Bold, TextAnchor.UpperLeft, "—");
            CombatTestSceneBuilder.StretchInParent(label.rectTransform, new Vector2(28f, 0f), new Vector2(-500f, -16f));
            Text help = CombatTestSceneBuilder.CreateUiText("Help", row, uiLayer, font, 20, FontStyle.Normal, TextAnchor.LowerLeft, "—");
            help.color = CombatTestSceneBuilder.HintTextColor;
            CombatTestSceneBuilder.StretchInParent(help.rectTransform, new Vector2(28f, 14f), new Vector2(-500f, 0f));

            Button previous = CombatTestSceneBuilder.CreateUiButton("PreviousButton", row, uiLayer, font, new Vector2(1f, 0.5f),
                new Vector2(-400f, 0f), new Vector2(64f, 64f), SaveMenusBuilder.MenuButtonColor, "◄", out _, 28);
            Text value = CombatTestSceneBuilder.CreateUiText("Value", row, uiLayer, font, 27, FontStyle.Bold, TextAnchor.MiddleCenter, "—");
            SaveMenusBuilder.Place(value.rectTransform, new Vector2(1f, 0.5f), new Vector2(-96f, 0f), new Vector2(296f, 64f));
            Button next = CombatTestSceneBuilder.CreateUiButton("NextButton", row, uiLayer, font, new Vector2(1f, 0.5f),
                new Vector2(-24f, 0f), new Vector2(64f, 64f), SaveMenusBuilder.MenuButtonColor, "►", out _, 28);

            OptionRow component = row.gameObject.AddComponent<OptionRow>();
            component.Configure(label, help, value, previous, next);
            row.gameObject.SetActive(false);
            return component;
        }

        private static Text CreateColumn(string name, Transform parent, int uiLayer, Font font, float start, float width, Color color, FontStyle style)
        {
            Text text = CombatTestSceneBuilder.CreateUiText(name, parent, uiLayer, font, 25, style, TextAnchor.UpperLeft, string.Empty);
            text.color = color;
            text.lineSpacing = 1.75f;
            text.rectTransform.anchorMin = new Vector2(start, 0f);
            text.rectTransform.anchorMax = new Vector2(start + width, 1f);
            text.rectTransform.offsetMin = new Vector2(30f, 10f);
            text.rectTransform.offsetMax = new Vector2(0f, -24f);
            return text;
        }
    }
}
