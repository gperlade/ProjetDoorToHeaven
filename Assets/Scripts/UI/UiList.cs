using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Listes de l'interface construites depuis des modèles (fenêtres PERSONNEL et PRÉPARATION DE L'ÉQUIPE) :
    /// ajoute des lignes (texte et boutons, ou texte seul) et les efface avant une mise à jour.
    /// </summary>
    public static class UiList
    {
        /// <summary>Ajoute une ligne copiée du modèle. Un bouton sans action (null) est caché.</summary>
        public static PersonnelRow AddRow(List<GameObject> lines, PersonnelRow template, RectTransform parent, string text,
            UnityAction primary, UnityAction secondary, UnityAction tertiary = null, UnityAction fourth = null)
        {
            if (template == null || parent == null)
            {
                return null;
            }
            PersonnelRow row = Object.Instantiate(template, parent);
            row.gameObject.SetActive(true);
            if (row.Label != null)
            {
                RuntimeUi.ShrinkToFit(row.Label, 14); // trois lignes de texte dans une ligne de la liste (étape 158)
                row.Label.text = text;
            }
            SetupButton(row.PrimaryButton, primary);
            SetupButton(row.SecondaryButton, secondary);
            SetupButton(row.TertiaryButton, tertiary);
            SetupButton(row.FourthButton, fourth);
            if (primary == null && secondary == null && row.Label != null)
            {
                // Ligne sans bouton : le texte prend toute la largeur.
                Vector2 offset = row.Label.rectTransform.offsetMax;
                row.Label.rectTransform.offsetMax = new Vector2(-16f, offset.y);
            }
            else if (tertiary == null && row.TertiaryButton != null)
            {
                UseFreePlace(row); // étape 168 : PROMOTION absent, le nom du soldat tient sur une ligne
            }
            lines.Add(row.gameObject);
            return row;
        }

        /// <summary>Ajoute une ligne de texte copiée du modèle.</summary>
        public static Text AddLine(List<GameObject> lines, Text template, RectTransform parent, string text)
        {
            if (template == null || parent == null)
            {
                return null;
            }
            Text line = Object.Instantiate(template, parent);
            line.gameObject.SetActive(true);
            line.text = text;
            lines.Add(line.gameObject);
            return line;
        }

        /// <summary>Efface les lignes ajoutées.</summary>
        public static void Clear(List<GameObject> lines)
        {
            foreach (GameObject line in lines)
            {
                if (line != null)
                {
                    // Détaché tout de suite : la mise en page ne le compte plus (Destroy n'agit qu'en fin d'image).
                    line.SetActive(false);
                    line.transform.SetParent(null, false);
                    Object.Destroy(line);
                }
            }
            lines.Clear();
        }

                /// <summary>Le texte va jusqu'au premier bouton visible : la place d'un bouton caché ne reste pas vide.</summary>
        private static void UseFreePlace(PersonnelRow row)
        {
            if (row.Label == null)
            {
                return;
            }
            float left = 0f;
            foreach (Button button in new[] { row.PrimaryButton, row.SecondaryButton, row.FourthButton })
            {
                if (button != null && button.gameObject.activeSelf)
                {
                    var rect = (RectTransform)button.transform;
                    left = Mathf.Min(left, rect.anchoredPosition.x - rect.pivot.x * rect.sizeDelta.x);
                }
            }
            RectTransform label = row.Label.rectTransform;
            label.offsetMax = new Vector2(Mathf.Max(label.offsetMax.x, left - 10f), label.offsetMax.y);
        }

private static void SetupButton(Button button, UnityAction action)
        {
            if (button == null)
            {
                return;
            }
            button.gameObject.SetActive(action != null);
            button.interactable = true;
            if (action != null)
            {
                button.onClick.AddListener(action);
            }
        }
    }
}
