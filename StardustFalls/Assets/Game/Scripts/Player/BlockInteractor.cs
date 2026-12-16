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
        [SerializeField] private Transform player;
        [SerializeField] private float reach = 4f;

        private Camera cam;
        private ushort selected = BlockId.Dirt;
        private LineRenderer outline;
        private Material outlineMaterial;

        // Parcours des arêtes d'un cube.
        private static readonly int[] Path = { 0,1,2,3,0,4,5,1,5,6,2,6,7,3,7,4 };

        private void Awake()
        {
            cam = GetComponent<Camera>();
            outline = new GameObject("BlockOutline").AddComponent<LineRenderer>();
            outlineMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { color = Color.black };
            outline.sharedMaterial = outlineMaterial;
            outline.widthMultiplier = 0.015f;
            outline.positionCount = Path.Length;
        }

        private void Update()
        {
            SelectBlock();

            Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f));
            Vector3 chest = player.position + Vector3.up;

            bool found = Physics.Raycast(ray, out RaycastHit hit, 20f)
                         && Vector3.Distance(chest, hit.point) <= reach;
            outline.enabled = found;
            if (!found) return;

            Vector3Int target = ToCell(hit.point - hit.normal * 0.1f);
            DrawOutline(target);

            if (Cursor.lockState != CursorLockMode.Locked) return;
            Mouse mouse = Mouse.current;
            Gamepad pad = Gamepad.current;
            bool remove = (mouse?.leftButton.wasPressedThisFrame ?? false)
                          || (pad?.rightTrigger.wasPressedThisFrame ?? false);
            bool place = (mouse?.rightButton.wasPressedThisFrame ?? false)
                         || (pad?.leftTrigger.wasPressedThisFrame ?? false);

            if (remove)
                world.World.TryApply(new EditRequest(target, BlockId.Air));
            else if (place)
            {
                Vector3Int cell = ToCell(hit.point + hit.normal * 0.1f);
                // Interdit de poser un bloc dans le joueur.
                if (!Physics.CheckBox(CellCenter(cell), VoxelWorld.CellSize * 0.48f, Quaternion.identity, 1 << 2))
                    world.World.TryApply(new EditRequest(cell, selected));
            }
        }

        // Touches 1 à 9 : choisit le bloc à poser (numéro = identifiant).
        private void SelectBlock()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            for (int i = 0; i < 9; i++)
                if (kb[(Key)((int)Key.Digit1 + i)].wasPressedThisFrame)
                    selected = (ushort)(i + 1);
        }

        private Vector3Int ToCell(Vector3 point) =>
            Vector3Int.FloorToInt(Vector3.Scale(world.transform.InverseTransformPoint(point), InverseCellSize));

        private static Vector3 InverseCellSize => new(
            1f / VoxelWorld.CellSize.x, 1f / VoxelWorld.CellSize.y, 1f / VoxelWorld.CellSize.z);

        private Vector3 CellCenter(Vector3Int cell) =>
            world.transform.TransformPoint(Vector3.Scale((Vector3)cell + Vector3.one * 0.5f, VoxelWorld.CellSize));

        private void DrawOutline(Vector3Int cell)
        {
            Vector3 c = CellCenter(cell);
            Vector3 h = VoxelWorld.CellSize * 0.505f;
            for (int i = 0; i < Path.Length; i++)
            {
                int k = Path[i];
                float x = (k == 1 || k == 2 || k == 5 || k == 6) ? h.x : -h.x;
                float y = k >= 4 ? h.y : -h.y;
                float z = (k == 2 || k == 3 || k == 6 || k == 7) ? h.z : -h.z;
                outline.SetPosition(i, c + new Vector3(x, y, z));
            }
        }

        private void OnGUI() =>
            GUI.Label(new Rect(Screen.width / 2f - 4, Screen.height / 2f - 11, 20, 20), "+");

        private void OnDestroy()
        {
            Destroy(outlineMaterial);
            if (outline != null) Destroy(outline.gameObject);
        }
    }
}
