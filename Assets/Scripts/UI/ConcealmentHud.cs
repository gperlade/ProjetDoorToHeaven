using DoorToHeaven.AI;
using DoorToHeaven.Core;
using DoorToHeaven.Units;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DoorToHeaven.UI
{
    /// <summary>
    /// Approche discrète à l'écran (étape 79) : mention sous le numéro du tour tant que l'ennemi ne sait rien, annonce quand il l'apprend,
    /// et avertissement au-dessus de la souris quand le trajet proposé passe sur une case surveillée. Créé par ObjectiveHud.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ConcealmentHud : MonoBehaviour
    {
        public const string ConcealedText = "<color=#8FD0FF>APPROCHE DISCRÈTE</color>";
        public const string AmbushText = "<color=#FFD060>EMBUSCADE !</color>";
        public const string SpottedText = "<color=#FF6A55>VOUS ÊTES REPÉRÉS</color>";
        public const string WarningText = "<color=#FF6A55>VOUS SEREZ REPÉRÉ</color>";
        private const int BannerSize = 22;
        private const int WarningSize = 18;
        private const float BannerTop = 106f; // sous le panneau du tour
        private const float PointerGap = 34f;
        private const float AnnouncementDuration = 3.5f;

        private SquadConcealment concealment;
        private DetectionZoneView zone;
        private UnitMoveController moves;
        private TurnManager turns;
        private Text banner;
        private Text warning;
        private float announcementEnd;

        /// <summary>Crée les textes, copies d'un repère existant (même police, même contour).</summary>
        public static ConcealmentHud Create(Text model, SquadConcealment squadConcealment, UnitMoveController moveController, TurnManager turnManager)
        {
            Text text = Copy(model, "ConcealmentBanner", BannerSize);
            var hud = text.gameObject.AddComponent<ConcealmentHud>();
            hud.banner = text;
            hud.warning = Copy(model, "ConcealmentWarning", WarningSize);
            hud.concealment = squadConcealment;
            hud.moves = moveController;
            hud.turns = turnManager;
            RectTransform rect = text.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(0f, -BannerTop);
            var cells = FindAnyObjectByType<MovementRangeView>();
            if (cells != null && cells.TryGetComponent(out MeshRenderer renderer) && renderer.sharedMaterial != null)
            {
                hud.zone = DetectionZoneView.Create(squadConcealment, renderer.sharedMaterial);
            }
            squadConcealment.Broken += hud.OnBroken;
            hud.Refresh();
            return hud;
        }

        private static Text Copy(Text model, string name, int size)
        {
            Text text = Instantiate(model, model.transform.parent);
            text.name = name;
            text.transform.SetSiblingIndex(model.transform.GetSiblingIndex()); // sous les panneaux
            text.fontSize = size;
            text.color = Color.white;
            text.raycastTarget = false;
            text.gameObject.SetActive(true);
            text.enabled = false;
            return text;
        }

        private void OnDestroy()
        {
            if (concealment != null)
            {
                concealment.Broken -= OnBroken;
            }
        }

        private void OnBroken(bool byAttack)
        {
            banner.text = byAttack ? AmbushText : SpottedText;
            announcementEnd = Time.unscaledTime + AnnouncementDuration;
        }

        private void LateUpdate() => Refresh();

        private void Refresh()
        {
            bool concealed = concealment.IsConcealed && (turns == null || !turns.IsDeployment);
            if (concealed && banner.text != ConcealedText)
            {
                banner.text = ConcealedText;
            }
            SetEnabled(banner, concealed || Time.unscaledTime < announcementEnd);

            bool noticed = concealed && zone != null && moves != null && Mouse.current != null && moves.PreviewPath.Count > 1
                && zone.IsNoticedOn(moves.PreviewPath);
            SetEnabled(warning, noticed);
            if (noticed)
            {
                if (warning.text != WarningText)
                {
                    warning.text = WarningText;
                }
                Vector2 pointer = Mouse.current.position.ReadValue();
                warning.transform.position = new Vector3(pointer.x, pointer.y + PointerGap, 0f);
            }
        }

        private static void SetEnabled(Text text, bool value)
        {
            if (text.enabled != value)
            {
                text.enabled = value;
            }
        }
    }
}
