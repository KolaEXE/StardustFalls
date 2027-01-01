using StardustFalls.Controls;
using StardustFalls.Player;
using UnityEngine;

namespace StardustFalls.Items
{
    /// <summary>
    /// Barre d'objets et fenêtre d'inventaire (avec un coffre ouvert si besoin).
    /// Interface provisoire en OnGUI : elle lit l'inventaire et envoie les clics du joueur,
    /// rien de plus, ce qui permettra de la remplacer sans toucher à la logique.
    /// Les clics de souris dans la fenêtre sont fixes : gauche = prendre/poser, droit = moitié/un seul,
    /// Maj + gauche = envoyer dans l'autre inventaire.
    /// </summary>
    public sealed class InventoryUI : MonoBehaviour
    {
        private const float Slot = 52f, Gap = 4f, Pad = 12f, Header = 26f;
        private const int Columns = 9;
        private const int CachedNumbers = 129;

        [SerializeField] private InputService input;
        [SerializeField] private PauseMenu pause;
        [SerializeField] private float reach = 4f;

        private PlayerInventory playerInventory; // celui du joueur local, donné par SetLocalPlayer
        private Transform player;
        private bool open;
        private StorageContainer storage; // le coffre ouvert, ou null
        private bool opensStorage;        // vrai si la fenêtre a été ouverte sur un coffre
        private ItemStack hoverStack;
        private bool hovering;
        private GUIStyle countStyle, titleStyle;
        private readonly string[] numbers = new string[CachedNumbers]; // évite de recréer les textes à chaque frame

        public void SetLocalPlayer(Transform playerTransform, PlayerInventory inventory)
        {
            player = playerTransform;
            playerInventory = inventory;
        }

        private static float GridWidth => Columns * Slot + (Columns - 1) * Gap;

        private void Update()
        {
            if (playerInventory == null) return;

            // Le coffre ouvert a été détruit (par exemple cassé) : on ferme la fenêtre.
            if (open && opensStorage && storage == null) Close();

            if (input.Pressed(GameAction.Inventory))
            {
                if (open) Close();
                else if (!pause.IsMenuOpen) Open(null);
            }
            else if (!open && !pause.IsPaused && input.Pressed(GameAction.Interact)) TryOpenStorage();
        }

        // Lue ici, après PauseMenu.Update, pour fermer la fenêtre sans ouvrir le menu pause.
        private void LateUpdate()
        {
            if (open && input.Pressed(GameAction.Pause)) Close();
        }

        private void TryOpenStorage()
        {
            Camera cam = Camera.main;
            if (cam == null || player == null) return;

            Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f));
            if (!Physics.Raycast(ray, out RaycastHit hit, 20f)) return;

            var found = hit.collider.GetComponentInParent<StorageContainer>();
            if (found == null || found.Inventory == null
                || Vector3.Distance(player.position + Vector3.up, hit.point) > reach) return;
            Open(found);
        }

        private void Open(StorageContainer container)
        {
            open = true;
            storage = container;
            opensStorage = container != null;
            pause.OpenUi();
        }

        private void Close()
        {
            open = false;
            storage = null;
            opensStorage = false;
            pause.CloseUi();
            // La pile tenue le reste : rien n'est jamais perdu.
        }

        // ------------------------------------------------------------ dessin

        private void OnGUI()
        {
            if (playerInventory == null || playerInventory.Inventory == null) return;

            // On ne dessine que sur Repaint, et on ne traite les clics que sur MouseDown.
            EventType type = Event.current.type;
            if (type != EventType.Repaint && type != EventType.MouseDown) return;
            EnsureStyles();

            // Dessin sur une grille de 1080 px de haut, mise à l'échelle de l'écran.
            float s = Screen.height / 1080f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            float w = Screen.width / s, h = Screen.height / s;
            hovering = false;

            if (open) DrawWindow(w, h);
            else DrawSlots(playerInventory.Inventory, false, 0, Columns, (w - GridWidth) / 2f, h - Slot - 20f,
                           highlight: true, interactive: false);

            if (type != EventType.Repaint) return;
            ItemStack held = playerInventory.Held;
            if (open && !held.IsEmpty)
            {
                Vector2 m = Event.current.mousePosition;
                DrawStack(new Rect(m.x - Slot / 2f, m.y - Slot / 2f, Slot, Slot), held, true);
            }
            DrawTooltip();
        }

        // La fenêtre : coffre (si ouvert) en haut, sac au milieu, barre en bas, catalogue à droite.
        private void DrawWindow(float w, float h)
        {
            Inventory inv = playerInventory.Inventory;
            float rowH = Slot + Gap;
            int storageRows = storage != null ? storage.Inventory.Size / Columns : 0;

            float height = Pad * 2 + Header + 3 * rowH + Gap * 3 + rowH
                         + (storageRows > 0 ? Header + storageRows * rowH + Gap * 3 : 0f);
            float x0 = (w - GridWidth) / 2f, y0 = (h - height) / 2f;

            Fill(new Rect(x0 - Pad, y0, GridWidth + Pad * 2, height), new Color(0f, 0f, 0f, 0.65f));
            float y = y0 + Pad;

            if (storageRows > 0)
            {
                Label(storage.Title, x0, y);
                y += Header;
                DrawSlots(storage.Inventory, true, 0, storage.Inventory.Size, x0, y, false, true);
                y += storageRows * rowH + Gap * 3;
            }

            Label("Inventaire", x0, y);
            y += Header;
            DrawSlots(inv, false, Columns, 27, x0, y, false, true);   // le sac
            y += 3 * rowH + Gap * 3;
            DrawSlots(inv, false, 0, Columns, x0, y, true, true);     // la barre

            if (playerInventory.Creative) DrawCatalog(x0 + GridWidth + Pad * 3, y0);
        }

        // Dessine une grille de cases, et envoie les clics si interactive.
        // onStorage : la grille est celle du coffre ouvert.
        private void DrawSlots(Inventory inv, bool onStorage, int first, int count, float x, float y,
                               bool highlight, bool interactive)
        {
            Event e = Event.current;
            for (int i = 0; i < count; i++)
            {
                int slot = first + i;
                var rect = new Rect(x + (i % Columns) * (Slot + Gap), y + (i / Columns) * (Slot + Gap), Slot, Slot);
                bool selected = highlight && slot == playerInventory.Selected;

                Fill(rect, selected ? new Color(1f, 1f, 1f, 0.35f) : new Color(1f, 1f, 1f, 0.12f));
                if (selected) Frame(rect, 3f, Color.white);

                ItemStack stack = inv.Get(slot);
                DrawStack(rect, stack, true);

                if (!interactive || !rect.Contains(e.mousePosition)) continue;
                hovering = !stack.IsEmpty;
                hoverStack = stack;

                if (e.type != EventType.MouseDown) continue;
                playerInventory.RequestClick(storage, onStorage, slot, e.button == 1, e.shift);
                e.Use();
            }
        }

        // Créatif : tous les objets, pour en prendre une pile. Cliquer avec une pile tenue la jette.
        private void DrawCatalog(float x, float y)
        {
            var items = playerInventory.Database.All;
            const int cols = 6;
            int rows = (items.Count + cols - 1) / cols;
            float width = cols * Slot + (cols - 1) * Gap;

            Fill(new Rect(x - Pad, y, width + Pad * 2, Pad * 2 + Header + rows * (Slot + Gap)),
                 new Color(0f, 0f, 0f, 0.65f));
            Label("Catalogue (créatif)", x, y + Pad);

            Event e = Event.current;
            for (int i = 0; i < items.Count; i++)
            {
                if (items[i] == null) continue;
                var rect = new Rect(x + (i % cols) * (Slot + Gap), y + Pad + Header + (i / cols) * (Slot + Gap), Slot, Slot);
                Fill(rect, new Color(1f, 1f, 1f, 0.12f));

                var stack = new ItemStack(items[i].id, 1);
                DrawStack(rect, stack, false);
                if (!rect.Contains(e.mousePosition)) continue;

                hovering = true;
                hoverStack = stack;
                if (e.type != EventType.MouseDown) continue;
                playerInventory.RequestCatalog(items[i].Key, e.button == 1);
                e.Use();
            }
        }

        private void DrawStack(Rect rect, ItemStack stack, bool showCount)
        {
            if (stack.IsEmpty || !playerInventory.Database.TryGet(stack.itemId, out ItemData item)) return;

            var inner = new Rect(rect.x + 6f, rect.y + 6f, rect.width - 12f, rect.height - 12f);
            Texture2D icon = item.Icon;
            if (icon != null) GUI.DrawTexture(inner, icon, ScaleMode.ScaleToFit);
            else Fill(inner, item.PlaceholderColor);

            if (item.capacity > 0) DrawFill(rect, stack.state, item.capacity);

            if (!showCount || stack.count <= 1) return;
            string text = CountText(stack.count);
            GUI.color = Color.black; // ombre portée pour que le chiffre reste lisible
            GUI.Label(new Rect(rect.x + 1f, rect.y + 1f, rect.width - 4f, rect.height - 2f), text, countStyle);
            GUI.color = Color.white;
            GUI.Label(new Rect(rect.x, rect.y, rect.width - 4f, rect.height - 3f), text, countStyle);
        }

        // Une petite jauge sous l'icône : le contenu d'un seau.
        private static void DrawFill(Rect rect, int state, int capacity)
        {
            var bar = new Rect(rect.x + 6f, rect.yMax - 9f, rect.width - 12f, 4f);
            Fill(bar, new Color(0f, 0f, 0f, 0.7f));
            float fraction = Mathf.Clamp01(state / (float)capacity);
            Fill(new Rect(bar.x, bar.y, bar.width * fraction, bar.height), new Color(0.3f, 0.6f, 1f));
        }

        // Les petits nombres sont mis en cache : pas de texte recréé à chaque frame.
        private string CountText(int count)
        {
            if (count >= CachedNumbers) return count.ToString();
            return numbers[count] ??= count.ToString();
        }

        private void DrawTooltip()
        {
            if (!hovering || !playerInventory.Database.TryGet(hoverStack.itemId, out ItemData item)) return;

            string label = item.capacity > 0 ? $"{item.displayName} ({hoverStack.state}/{item.capacity})" : item.displayName;
            var content = new GUIContent(label);
            Vector2 size = titleStyle.CalcSize(content);
            Vector2 m = Event.current.mousePosition;
            var rect = new Rect(m.x + 16f, m.y + 16f, size.x + 14f, size.y + 6f);
            Fill(rect, new Color(0f, 0f, 0f, 0.85f));
            GUI.Label(new Rect(rect.x + 7f, rect.y + 3f, size.x, size.y), content, titleStyle);
        }

        private void Label(string text, float x, float y) =>
            GUI.Label(new Rect(x, y, 400f, Header), text, titleStyle);

        private static void Fill(Rect rect, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        private static void Frame(Rect r, float t, Color color)
        {
            Fill(new Rect(r.x, r.y, r.width, t), color);
            Fill(new Rect(r.x, r.yMax - t, r.width, t), color);
            Fill(new Rect(r.x, r.y, t, r.height), color);
            Fill(new Rect(r.xMax - t, r.y, t, r.height), color);
        }

        private void EnsureStyles()
        {
            if (countStyle != null) return;
            countStyle = new GUIStyle(GUI.skin.label)
                { alignment = TextAnchor.LowerRight, fontSize = 15, fontStyle = FontStyle.Bold };
            countStyle.normal.textColor = Color.white;
            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 16 };
            titleStyle.normal.textColor = Color.white;
        }
    }
}
