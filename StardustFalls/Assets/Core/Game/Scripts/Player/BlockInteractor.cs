using StardustFalls.Controls;
using StardustFalls.Items;
using StardustFalls.Networking;
using StardustFalls.Voxels;
using UnityEngine;

namespace StardustFalls.Player
{
    /// <summary>
    /// Vise au centre de l'écran, puis casse ou pose des blocs.
    /// Affiche le contour du bloc visé et une préversion de la dalle à poser. À mettre sur la caméra.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class BlockInteractor : MonoBehaviour
    {
        [SerializeField] private InputService input;
        [SerializeField] private VoxelWorldBehaviour world;
        [SerializeField] private WorldNetwork worldNet;
        [SerializeField] private PauseMenu pause;
        [SerializeField] private float reach = 4f;
        [SerializeField] private Texture2D crosshair; // vide = un simple +
        [SerializeField] private float crosshairSize = 24f;
        [SerializeField] private Shader previewShader; // BlockPreview.shader

        private const int IgnoreRaycastLayer = 2;

        // Les formes que la touche "forme" fait défiler.
        private readonly (string name, CellShape shape, int part)[] modes =
        {
            ("bloc entier", CellShape.Full, 0),
            ("dalle en bas", CellShape.SplitY, 0),
            ("dalle en haut", CellShape.SplitY, 1),
            ("dalle verticale +Z", CellShape.SplitZ, 1),
            ("dalle verticale +X", CellShape.SplitX, 1),
            ("dalle verticale -Z", CellShape.SplitZ, 0),
            ("dalle verticale -X", CellShape.SplitX, 0),
        };

        // Ordre des 8 coins pour tracer les 12 arêtes d'une boîte d'un seul trait.
        private static readonly int[] OutlinePath = { 0,1,2,3,0,4,5,1,5,6,2,6,7,3,7,4 };

        private PlayerInventory inventory; // celui du joueur local, donné par SetLocalPlayer
        private Transform player;
        private Camera cam;
        private int mode;
        private Transform preview;
        private Material previewMaterial;
        private LineRenderer outline;
        private Material outlineMaterial;
        private string label = "";
        private int labelMode = -1, labelVersion = -1;

        public void SetLocalPlayer(Transform playerTransform, PlayerInventory playerInventory)
        {
            player = playerTransform;
            inventory = playerInventory;
        }

        private void Awake()
        {
            bool ok = Require(input != null, "Input") & Require(world != null, "World")
                    & Require(worldNet != null, "World Net")
                    & Require(pause != null, "Pause") & Require(previewShader != null, "Preview Shader");
            if (!ok)
            {
                enabled = false;
                return;
            }

            cam = GetComponent<Camera>();

            outline = new GameObject("BlockOutline").AddComponent<LineRenderer>();
            outlineMaterial = new Material(previewShader) { color = Color.black };
            outline.sharedMaterial = outlineMaterial;
            outline.widthMultiplier = 0.015f;
            outline.positionCount = OutlinePath.Length;

            // La préversion est un cube transparent, sans collider pour ne pas gêner la visée.
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = "BlockPreview";
            cube.layer = IgnoreRaycastLayer;
            DestroyImmediate(cube.GetComponent<Collider>());
            previewMaterial = new Material(previewShader);
            cube.GetComponent<MeshRenderer>().sharedMaterial = previewMaterial;
            preview = cube.transform;
        }

        private bool Require(bool present, string field)
        {
            if (!present) Debug.LogError($"BlockInteractor : le champ {field} est vide.", this);
            return present;
        }

        private void Update()
        {
            if (player == null || inventory == null || pause.IsPaused)
            {
                outline.enabled = false;
                preview.gameObject.SetActive(false);
                return;
            }

            if (input.Pressed(GameAction.CycleShape)) mode = (mode + 1) % modes.Length;

            // Avec un seau en main, on verse ou on reprend de l'eau au lieu de poser et casser des blocs.
            if (inventory.SelectedIsLiquidContainer)
            {
                outline.enabled = false;
                preview.gameObject.SetActive(false);
                UpdateBucket();
                return;
            }

            // On ne vise que le terrain : un coffre ou un joueur ne se casse pas.
            Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f));
            bool found = Physics.Raycast(ray, out RaycastHit hit, 20f)
                         && hit.collider.TryGetComponent(out ChunkView _)
                         && Vector3.Distance(player.position + Vector3.up, hit.point) <= reach;
            outline.enabled = found;
            preview.gameObject.SetActive(false);
            if (!found) return;

            // Tout est calculé dans le repère du monde voxel.
            Vector3 point = world.transform.InverseTransformPoint(hit.point);
            Vector3 normal = world.transform.InverseTransformDirection(hit.normal);

            // Le bloc visé : on entre un peu dans la surface touchée.
            Vector3 inside = point - normal * 0.01f;
            Vector3Int target = Vector3Int.FloorToInt(inside);
            Voxel voxel = world.World.Get(target);
            int targetPart = voxel.shape == CellShape.Full
                ? 0 : (inside[(int)voxel.shape - 1] - target[(int)voxel.shape - 1] >= 0.5f ? 1 : 0);
            DrawOutline(target, voxel.shape, targetPart);

            bool breakPressed = input.Pressed(GameAction.BreakBlock);
            bool placePressed = input.Pressed(GameAction.PlaceBlock);

            // Le calcul de pose (avec un test physique) n'est fait que s'il sert : préversion ou clic.
            bool hasBlock = inventory.TryGetBlockToPlace(out ushort blockId);
            EditRequest placement = default;
            bool canPlace = false;
            if (hasBlock && (mode != 0 || placePressed))
                canPlace = TryGetPlacement(point, normal, blockId, out placement);
            if (hasBlock && mode != 0) ShowPreview(placement, canPlace);

            if (breakPressed)
            {
                // L'objet du bloc cassé est donné par l'hôte.
                worldNet.Request(new EditRequest(target, BlockId.Air, voxel.shape, targetPart), inventory);
            }
            else if (placePressed && canPlace)
                worldNet.Request(placement, inventory); // l'objet posé est retiré par l'hôte
        }

        // Clic droit : verse une couche devant la surface visée (au-dessus si la cellule est pleine).
        // Clic gauche : reprend une couche de l'eau visée. L'eau n'a pas de collision, on suit le rayon dans les données.
        private void UpdateBucket()
        {
            bool pour = input.Pressed(GameAction.PlaceBlock);
            bool scoop = input.Pressed(GameAction.BreakBlock);
            if (!pour && !scoop) return;

            Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f));
            Vector3Int cell;

            if (pour)
            {
                if (!Physics.Raycast(ray, out RaycastHit hit, 20f) || !hit.collider.TryGetComponent(out ChunkView _)) return;

                Vector3 point = world.transform.InverseTransformPoint(hit.point);
                Vector3 normal = world.transform.InverseTransformDirection(hit.normal);
                cell = Vector3Int.FloorToInt(point + normal * 0.01f);

                Voxel voxel = world.World.Get(cell);
                if (Liquid.Level(voxel.liquid) >= Liquid.Capacity(voxel)) cell += Vector3Int.up;
            }
            else
            {
                Vector3 origin = world.transform.InverseTransformPoint(ray.origin);
                Vector3 direction = world.transform.InverseTransformDirection(ray.direction);
                if (!world.World.RaycastLiquid(origin, direction, 20f, out cell)) return;
            }

            // Hors de portée du joueur : rien ne se passe.
            Vector3 center = world.transform.TransformPoint((Vector3)cell + Vector3.one * 0.5f);
            if (Vector3.Distance(player.position + Vector3.up, center) > reach + 0.5f) return;

            worldNet.RequestLiquid(cell, pour, inventory);
        }

        // Où irait le bloc, et a-t-on le droit de l'y mettre ?
        private bool TryGetPlacement(Vector3 point, Vector3 normal, ushort blockId, out EditRequest request)
        {
            // La cellule devant la face visée.
            Vector3Int cell = Vector3Int.FloorToInt(point + normal * 0.01f);
            Voxel existing = world.World.Get(cell);
            (_, CellShape shape, int part) = modes[mode];

            // Cellule déjà à moitié remplie : une dalle prend la moitié libre.
            bool half = !existing.IsEmpty && existing.shape != CellShape.Full;
            if (mode != 0 && half)
            {
                shape = existing.shape;
                part = existing.blockA == BlockId.Air ? 0 : 1;
            }
            request = new EditRequest(cell, blockId, shape, part);

            bool free = existing.IsEmpty
                        || (half && existing.shape == shape && existing.Part(part) == BlockId.Air);
            if (!free || !world.World.Contains(cell)) return false;

            // Interdit de poser un bloc dans le joueur.
            Voxel.GetBox(shape, part, out Vector3 min, out Vector3 size);
            Vector3 center = world.transform.TransformPoint((Vector3)cell + min + size * 0.5f);
            return !Physics.CheckBox(center, size * 0.48f, world.transform.rotation,
                                     1 << IgnoreRaycastLayer, QueryTriggerInteraction.Ignore);
        }

        // Cube transparent : blanc si la pose est possible, rouge sinon.
        private void ShowPreview(in EditRequest request, bool valid)
        {
            Voxel.GetBox(request.Shape, request.Part, out Vector3 min, out Vector3 size);
            preview.SetPositionAndRotation(
                world.transform.TransformPoint((Vector3)request.Cell + min + size * 0.5f),
                world.transform.rotation);
            preview.localScale = size * 0.995f; // un peu plus petit pour éviter le scintillement
            previewMaterial.color = valid ? new Color(1f, 1f, 1f, 0.35f) : new Color(1f, 0.2f, 0.2f, 0.35f);
            preview.gameObject.SetActive(true);
        }

        private void DrawOutline(Vector3Int cell, CellShape shape, int part)
        {
            Voxel.GetBox(shape, part, out Vector3 min, out Vector3 size);
            for (int i = 0; i < OutlinePath.Length; i++)
            {
                int k = OutlinePath[i];
                var corner = new Vector3(
                    k == 1 || k == 2 || k == 5 || k == 6 ? 1.005f : -0.005f, // légèrement au-delà
                    k >= 4 ? 1.005f : -0.005f,
                    k == 2 || k == 3 || k == 6 || k == 7 ? 1.005f : -0.005f);
                outline.SetPosition(i, world.transform.TransformPoint(
                    (Vector3)cell + min + Vector3.Scale(corner, size)));
            }
        }

        private void OnGUI()
        {
            if (inventory == null || pause.IsPaused || Event.current.type != EventType.Repaint) return;

            float cx = Screen.width / 2f, cy = Screen.height / 2f, s = crosshairSize;
            if (crosshair != null)
                GUI.DrawTexture(new Rect(cx - s / 2f, cy - s / 2f, s, s), crosshair);
            else
                GUI.Label(new Rect(cx - 4, cy - 11, 20, 20), "+");

            // Le texte n'est recalculé que si la forme ou les touches ont changé.
            if (labelMode != mode || labelVersion != input.Version)
            {
                labelMode = mode;
                labelVersion = input.Version;
                label = $"{modes[mode].name}  [{input.Display(GameAction.CycleShape, InputService.KeyboardSlot)}]";
            }
            GUI.Label(new Rect(10, 10, 300, 20), label);
        }

        private void OnDestroy()
        {
            Destroy(outlineMaterial);
            Destroy(previewMaterial);
            if (preview != null) Destroy(preview.gameObject);
            if (outline != null) Destroy(outline.gameObject);
        }
    }
}
