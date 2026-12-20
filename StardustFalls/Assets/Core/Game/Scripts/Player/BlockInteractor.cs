using StardustFalls.Items;
using StardustFalls.Networking;
using StardustFalls.Voxels;
using UnityEngine;
using UnityEngine.InputSystem;

namespace StardustFalls.Player
{
    /// <summary>Vise au centre de l'écran, casse et pose. À mettre sur la caméra.</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class BlockInteractor : MonoBehaviour
    {
        [SerializeField] private VoxelWorldBehaviour world;
        [SerializeField] private WorldNetwork worldNet;
        [SerializeField] private PlayerInventory inventory;
        [SerializeField] private PauseMenu pause;
        [SerializeField] private Transform player; // branché par PlayerNetwork
        [SerializeField] private float reach = 4f;
        [SerializeField] private Texture2D crosshair; // vide = un simple +
        [SerializeField] private float crosshairSize = 24f;
        [SerializeField] private Shader previewShader; // BlockPreview.shader

        private Camera cam;
        private int mode; // 0 = bloc entier, 1 à 6 = orientations de dalle
        private Transform preview;
        private Material previewMaterial;
        private LineRenderer outline;
        private Material outlineMaterial;

        private readonly (string name, CellShape shape, int part)[] Modes =
        {
            ("bloc entier", CellShape.Full, 0),
            ("dalle en bas", CellShape.SplitY, 0),
            ("dalle en haut", CellShape.SplitY, 1),
            ("dalle verticale +Z", CellShape.SplitZ, 1),
            ("dalle verticale +X", CellShape.SplitX, 1),
            ("dalle verticale -Z", CellShape.SplitZ, 0),
            ("dalle verticale -X", CellShape.SplitX, 0),
        };

        // Parcours des arêtes d'une boîte.
        private static readonly int[] Path = { 0,1,2,3,0,4,5,1,5,6,2,6,7,3,7,4 };

        public void SetPlayer(Transform t) => player = t;

        private void Awake()
        {
            // On vérifie les champs de l'Inspector : un message clair vaut mieux qu'un plantage.
            bool ok = Require(world != null, "World") & Require(worldNet != null, "World Net")
                    & Require(inventory != null, "Inventory") & Require(pause != null, "Pause")
                    & Require(previewShader != null, "Preview Shader");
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
            outline.positionCount = Path.Length;

            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = "BlockPreview";
            cube.layer = 2;
            DestroyImmediate(cube.GetComponent<Collider>()); // la visée doit la traverser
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
            if (player == null || pause.IsPaused)
            {
                outline.enabled = false;
                preview.gameObject.SetActive(false);
                return;
            }

            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;
            Gamepad pad = Gamepad.current;
            if ((kb?.rKey.wasPressedThisFrame ?? false) || (pad?.buttonWest.wasPressedThisFrame ?? false))
                mode = (mode + 1) % Modes.Length;

            // On ne vise que le terrain : un coffre ou un autre objet ne se casse pas.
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

            Vector3 inside = point - normal * 0.01f;
            Vector3Int target = Vector3Int.FloorToInt(inside);
            Voxel voxel = world.World.Get(target);
            int targetPart = voxel.shape == CellShape.Full
                ? 0 : (inside[(int)voxel.shape - 1] - target[(int)voxel.shape - 1] >= 0.5f ? 1 : 0);
            DrawOutline(target, voxel.shape, targetPart);

            // Le bloc à poser dépend de la case choisie dans la barre.
            bool hasBlock = inventory.TryGetBlockToPlace(out ushort blockId);
            EditRequest placement = default;
            bool canPlace = hasBlock && GetPlacement(point, normal, blockId, out placement);
            if (hasBlock && mode != 0) ShowPreview(placement, canPlace);

            if (Cursor.lockState != CursorLockMode.Locked) return;

            if ((mouse?.leftButton.wasPressedThisFrame ?? false)
                || (pad?.rightTrigger.wasPressedThisFrame ?? false))
            {
                ushort brokenId = voxel.shape == CellShape.Full ? voxel.blockA : voxel.Part(targetPart);
                if (worldNet.Request(new EditRequest(target, BlockId.Air, voxel.shape, targetPart)))
                    inventory.OnBlockBroken(brokenId);
            }
            else if ((mouse?.rightButton.wasPressedThisFrame ?? false)
                     || (pad?.leftTrigger.wasPressedThisFrame ?? false))
            {
                if (canPlace && worldNet.Request(placement)) inventory.OnBlockPlaced();
            }
        }

        // La demande de pose : dans quelle cellule, avec quelle forme.
        private EditRequest BuildRequest(Vector3 point, Vector3 normal, ushort blockId)
        {
            Vector3Int cell = Vector3Int.FloorToInt(point + normal * 0.01f);
            Voxel existing = world.World.Get(cell);
            (_, CellShape shape, int part) = Modes[mode];

            // Cellule à moitié remplie : une dalle prend la moitié libre.
            bool half = !existing.IsEmpty && existing.shape != CellShape.Full;
            if (mode != 0 && half)
            {
                shape = existing.shape;
                part = existing.blockA == BlockId.Air ? 0 : 1;
            }
            return new EditRequest(cell, blockId, shape, part);
        }

        // A-t-on le droit de poser ici ?
        private bool GetPlacement(Vector3 point, Vector3 normal, ushort blockId, out EditRequest request)
        {
            request = BuildRequest(point, normal, blockId);
            Voxel existing = world.World.Get(request.Cell);
            bool half = !existing.IsEmpty && existing.shape != CellShape.Full;

            bool free = existing.IsEmpty
                        || (half && existing.shape == request.Shape && existing.Part(request.Part) == BlockId.Air);
            if (!free || !world.World.Contains(request.Cell)) return false;

            // Interdit de poser un bloc dans le joueur.
            Voxel.GetBox(request.Shape, request.Part, out Vector3 min, out Vector3 size);
            Vector3 center = world.transform.TransformPoint((Vector3)request.Cell + min + size * 0.5f);
            return !Physics.CheckBox(center, size * 0.48f, world.transform.rotation, 1 << 2,
                                     QueryTriggerInteraction.Ignore);
        }

        private void ShowPreview(in EditRequest request, bool valid)
        {
            Voxel.GetBox(request.Shape, request.Part, out Vector3 min, out Vector3 size);
            preview.SetPositionAndRotation(
                world.transform.TransformPoint((Vector3)request.Cell + min + size * 0.5f),
                world.transform.rotation);
            preview.localScale = size * 0.995f;
            previewMaterial.color = valid ? new Color(1f, 1f, 1f, 0.35f) : new Color(1f, 0.2f, 0.2f, 0.35f);
            preview.gameObject.SetActive(true);
        }

        private void DrawOutline(Vector3Int cell, CellShape shape, int part)
        {
            Voxel.GetBox(shape, part, out Vector3 min, out Vector3 size);
            for (int i = 0; i < Path.Length; i++)
            {
                int k = Path[i];
                var corner = new Vector3(
                    k == 1 || k == 2 || k == 5 || k == 6 ? 1.005f : -0.005f,
                    k >= 4 ? 1.005f : -0.005f,
                    k == 2 || k == 3 || k == 6 || k == 7 ? 1.005f : -0.005f);
                outline.SetPosition(i, world.transform.TransformPoint(
                    (Vector3)cell + min + Vector3.Scale(corner, size)));
            }
        }

        private void OnGUI()
        {
            if (pause.IsPaused) return;
            float cx = Screen.width / 2f, cy = Screen.height / 2f, s = crosshairSize;
            if (crosshair != null)
                GUI.DrawTexture(new Rect(cx - s / 2f, cy - s / 2f, s, s), crosshair);
            else
                GUI.Label(new Rect(cx - 4, cy - 11, 20, 20), "+");

            GUI.Label(new Rect(10, 10, 300, 20), $"{Modes[mode].name} (R)");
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
