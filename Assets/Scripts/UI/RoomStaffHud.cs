using DoorToHeaven.BaseManagement;
using DoorToHeaven.Campaign;
using UnityEngine;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Bouton de la fiche d'une salle qui affecte, engage ou retire un spécialiste civil (étape 108, CampaignStaff). Créé au lancement par
    /// RoomDetailsHud, au-dessus de ses autres boutons ; la fiche s'agrandit pour lui faire de la place.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RoomStaffHud : MonoBehaviour
    {
        private const float ButtonStep = 62f;
        private const float BottomMargin = 14f;
        private const float FontSize = 20f;
        private static readonly Color AssignColor = new Color(0.12f, 0.34f, 0.24f, 0.95f);
        private static readonly Color RemoveColor = new Color(0.22f, 0.24f, 0.27f, 0.95f);

        private CampaignSettings settings;
        private BaseConstructionController construction;
        private BaseRoomSelection selection;
        private RectTransform panel;
        private Button button;
        private Text label;
        private float panelHeight;
        private BaseRoomRecord room;

        internal Button Button => button;
        internal string ButtonText => label.text;

        /// <summary>Crée le bouton. model : un bouton de la fiche, copié.</summary>
        internal static RoomStaffHud Create(GameObject owner, GameObject panelRoot, Button model, CampaignSettings campaignSettings,
            BaseConstructionController constructionController, BaseRoomSelection roomSelection)
        {
            if (panelRoot == null || model == null || campaignSettings == null || constructionController == null || roomSelection == null)
            {
                return null;
            }
            var hud = owner.AddComponent<RoomStaffHud>();
            hud.settings = campaignSettings;
            hud.construction = constructionController;
            hud.selection = roomSelection;
            hud.panel = (RectTransform)panelRoot.transform;
            hud.panelHeight = hud.panel.sizeDelta.y;
            hud.button = RuntimeUi.CloneButton(model, hud.panel, "RoomStaffButton", string.Empty);
            hud.button.onClick.AddListener(hud.OnClicked);
            hud.label = hud.button.GetComponentInChildren<Text>(true);
            hud.label.fontSize = (int)FontSize;
            hud.button.gameObject.SetActive(false);
            return hud;
        }

        /// <summary>Montre le bouton pour cette salle, au-dessus des buttonsBelow boutons déjà affichés.</summary>
        internal void Show(BaseRoomRecord shownRoom, int buttonsBelow)
        {
            room = shownRoom != null && CampaignStaff.CanWork(shownRoom.type) && CampaignSession.Current != null ? shownRoom : null;
            button.gameObject.SetActive(room != null);
            panel.sizeDelta = new Vector2(panel.sizeDelta.x, panelHeight + (room != null ? ButtonStep : 0f));
            if (room != null)
            {
                ((RectTransform)button.transform).anchoredPosition = new Vector2(0f, BottomMargin + buttonsBelow * ButtonStep);
                Refresh();
            }
        }

        /// <summary>Texte et couleur du bouton (le budget change avec le temps).</summary>
        internal void Refresh()
        {
            if (room == null)
            {
                return;
            }
            label.text = CampaignStaff.FormatButton(CampaignSession.Current, room, settings.StaffRules, out bool usable);
            button.interactable = usable;
            button.image.color = room.specialist ? RemoveColor : AssignColor;
        }

        private void OnClicked()
        {
            CampaignState state = CampaignSession.Current;
            if (state == null || room == null)
            {
                return;
            }
            TechnologyRules technology = settings.TechnologyRules;
            bool changed = CampaignStaff.Remove(state, room, technology) || CampaignStaff.Assign(state, room, technology);
            if (!changed && CampaignStaff.TryHire(state, settings.StaffRules) == StaffCheck.Ok)
            {
                changed = CampaignStaff.Assign(state, room, technology); // engagé pour cette salle
            }
            if (changed)
            {
                BaseRoomRecord kept = room;
                construction.ApplyRoomChange(); // la base est reconstruite : la fiche se ferme
                selection.Select(construction.FindRoom(kept));
            }
        }
    }
}
