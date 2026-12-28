using System.Collections.Generic;
using StardustFalls.Controls;
using StardustFalls.Player;
using StardustFalls.Voxels;
using UnityEngine;

namespace StardustFalls.Map
{
    /// <summary>
    /// Minimap ronde en haut à droite et carte plein écran (déplacement et zoom).
    /// Interface provisoire en OnGUI : elle ne fait que lire le monde.
    /// </summary>
    public sealed class MapUI : MonoBehaviour
    {
        private const float MinimapSize = 260f, Margin = 24f, MinScale = 3f, MaxScale = 40f;
        private const float PanSpeed = 600f; // pixels d'écran par seconde
        private static readonly int ViewId = Shader.PropertyToID("_View");
        private static readonly int CenterId = Shader.PropertyToID("_Center");
        private static readonly int RotationId = Shader.PropertyToID("_Rotation");
        private static readonly int RoundId = Shader.PropertyToID("_Round");
        private static readonly float[] MinimapSpans = { 24f, 48f, 96f }; // cellules visibles

        [SerializeField] private InputService input;
        [SerializeField] private PauseMenu pause;
        [SerializeField] private VoxelWorldBehaviour world;
        [SerializeField] private BlockDatabase database;
        [SerializeField] private Transform view;      // la caméra
        [SerializeField] private Shader mapShader;    // Map.shader
        [SerializeField] private bool rotateMinimap = true;

        private readonly List<Transform> others = new(); // les autres joueurs
        private WorldMap map;
        private Material material;
        private Texture2D arrow;
        private Transform player;
        private bool open;
        private int zoom = 1;
        private float scale = 12f; // carte plein écran : pixels par cellule
        private Vector2 center;    // carte plein écran : cellule au centre
        private Vector3Int labelCell = new(int.MinValue, 0, 0);
        private string coordinates = "";
        private GUIStyle textStyle;

        public void SetLocalPlayer(Transform playerTransform) => player = playerTransform;
        public void AddMarker(Transform other) => others.Add(other);
        public void RemoveMarker(Transform other) => others.Remove(other);

        private void Start()
        {
            bool ok = Require(input != null, "Input") & Require(pause != null, "Pause")
                    & Require(world != null && world.World != null, "World")
                    & Require(database != null, "Database") & Require(view != null, "View")
                    & Require(mapShader != null, "Map Shader");
            if (!ok)
            {
                enabled = false;
                return;
            }

            material = new Material(mapShader);
            arrow = CreateArrow();
            map = new WorldMap(world.World, database.All);
            world.Rebuilt += map.RefreshAll;
        }

        private bool Require(bool present, string field)
        {
            if (!present) Debug.LogError($"MapUI : le champ {field} est vide ou invalide.", this);
            return present;
        }

        private void Update()
        {
            if (player == null) return;

            if (input.Pressed(GameAction.Map))
            {
                if (open) Close();
                else if (!pause.IsPaused) Open();
            }

            if (!open)
            {
                if (!pause.IsPaused && input.Pressed(GameAction.MapZoom))
                    zoom = (zoom + 1) % MinimapSpans.Length;
                return;
            }

            center += input.Move * (PanSpeed / scale * Time.unscaledDeltaTime);
            int step = input.HotbarStep(); // molette ou croix de la manette
            if (step != 0) scale = Mathf.Clamp(scale * (step < 0 ? 1.25f : 0.8f), MinScale, MaxScale);
            if (input.Pressed(GameAction.Jump)) center = CellOf(player);
        }

        // Après PauseMenu.Update, pour fermer la carte sans ouvrir le menu pause.
        private void LateUpdate()
        {
            if (open && input.Pressed(GameAction.Pause)) Close();
            map.Upload();
        }

        private void Open()
        {
            open = true;
            center = CellOf(player);
            pause.OpenUi();
        }

        private void Close()
        {
            open = false;
            pause.CloseUi();
        }

        private Vector2 CellOf(Transform t)
        {
            Vector3 p = world.transform.InverseTransformPoint(t.position);
            return new Vector2(p.x, p.z);
        }

        // ------------------------------------------------------------ dessin

        private void OnGUI()
        {
            if (player == null || (!open && pause.IsPaused)) return;
            GUI.depth = open ? -10 : 0; // la grande carte passe devant le reste de l'interface

            float s = Screen.height / 1080f;
            GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
            var screen = new Vector2(Screen.width / s, 1080f);
            textStyle ??= new GUIStyle(GUI.skin.label)
                { alignment = TextAnchor.MiddleCenter, fontSize = 17, fontStyle = FontStyle.Bold };

            Event e = Event.current;
            if (open && e.type == EventType.MouseDrag)
            {
                center += new Vector2(-e.delta.x, e.delta.y) / scale;
                e.Use();
            }
            if (e.type != EventType.Repaint) return;

            if (open) DrawFullMap(screen);
            else DrawMinimap(screen);
        }

        private void DrawMinimap(Vector2 screen)
        {
            var rect = new Rect(screen.x - MinimapSize - Margin, Margin, MinimapSize, MinimapSize);
            float span = MinimapSpans[zoom];
            float yaw = rotateMinimap ? view.eulerAngles.y : 0f;

            DrawMap(rect, CellOf(player), new Vector2(span, span), yaw, true);
            DrawMarkers(rect, CellOf(player), rect.width / span, yaw, true);

            Vector2 north = rect.center + ToScreen(Vector2.up, yaw) * (rect.width / 2f - 14f);
            Text(new Rect(north.x - 12f, north.y - 12f, 24f, 24f), "N");
            Text(new Rect(rect.x, rect.yMax + 4f, rect.width, 24f), Coordinates());
        }

        private void DrawFullMap(Vector2 screen)
        {
            var rect = new Rect(60f, 60f, screen.x - 120f, screen.y - 120f);
            DrawMap(rect, center, rect.size / scale, 0f, false);
            DrawMarkers(rect, center, scale, 0f, false);

            Vector2 offset = (Event.current.mousePosition - rect.center) / scale;
            Vector2 cursor = center + new Vector2(offset.x, -offset.y);
            string info = rect.Contains(Event.current.mousePosition)
                ? $"Curseur : X {Mathf.FloorToInt(cursor.x)}  Z {Mathf.FloorToInt(cursor.y)}     " : "";
            Text(new Rect(rect.x, rect.yMax + 8f, rect.width, 26f), info + Coordinates());
            Text(new Rect(rect.x, rect.y - 36f, rect.width, 26f), "Carte  (N en haut)");
        }

        private void DrawMap(Rect rect, Vector2 mapCenter, Vector2 span, float yaw, bool round)
        {
            Vector3Int size = world.World.SizeInCells;
            float rad = yaw * Mathf.Deg2Rad;
            material.SetVector(ViewId, new Vector4(span.x, span.y, size.x, size.z));
            material.SetVector(CenterId, mapCenter);
            material.SetVector(RotationId, new Vector4(Mathf.Cos(rad), Mathf.Sin(rad)));
            material.SetFloat(RoundId, round ? 1f : 0f);
            Graphics.DrawTexture(rect, map.Texture, material);
        }

        // Décalage sur la carte (x = est, y = nord) vers l'écran (y vers le bas).
        private static Vector2 ToScreen(Vector2 offset, float yaw)
        {
            float rad = yaw * Mathf.Deg2Rad, c = Mathf.Cos(rad), s = Mathf.Sin(rad);
            return new Vector2(c * offset.x - s * offset.y, -(s * offset.x + c * offset.y));
        }

        private void DrawMarkers(Rect rect, Vector2 mapCenter, float pixelsPerCell, float yaw, bool round)
        {
            foreach (Transform other in others)
                if (other != null)
                    DrawMarker(rect, mapCenter, pixelsPerCell, yaw, round, other,
                               other.eulerAngles.y, new Color(1f, 0.75f, 0.2f));

            DrawMarker(rect, mapCenter, pixelsPerCell, yaw, round, player, view.eulerAngles.y, Color.white);
        }

        private void DrawMarker(Rect rect, Vector2 mapCenter, float pixelsPerCell, float mapYaw, bool round,
                                Transform target, float targetYaw, Color color)
        {
            Vector2 offset = ToScreen(CellOf(target) - mapCenter, mapYaw) * pixelsPerCell;

            // Sur la minimap, un joueur éloigné reste au bord ; sur la carte, il sort du cadre.
            if (round) offset = Vector2.ClampMagnitude(offset, rect.width / 2f - 10f);
            Vector2 position = rect.center + offset;
            if (!rect.Contains(position)) return;

            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = previous * Matrix4x4.TRS(position, Quaternion.Euler(0f, 0f, targetYaw - mapYaw), Vector3.one);
            GUI.color = Color.black; // contour
            GUI.DrawTexture(new Rect(-14f, -14f, 28f, 28f), arrow);
            GUI.color = color;
            GUI.DrawTexture(new Rect(-10f, -10f, 20f, 20f), arrow);
            GUI.color = Color.white;
            GUI.matrix = previous;
        }

        // Le texte n'est recréé que quand le joueur change de cellule.
        private string Coordinates()
        {
            Vector3Int cell = Vector3Int.FloorToInt(world.transform.InverseTransformPoint(player.position));
            if (cell == labelCell) return coordinates;
            labelCell = cell;
            return coordinates = $"X {cell.x}  Y {cell.y}  Z {cell.z}";
        }

        private void Text(Rect rect, string text)
        {
            GUI.color = Color.black;
            GUI.Label(new Rect(rect.x + 1f, rect.y + 1f, rect.width, rect.height), text, textStyle);
            GUI.color = Color.white;
            GUI.Label(rect, text, textStyle);
        }

        // Une flèche pointant vers le haut, générée pour ne dépendre d'aucune image.
        private static Texture2D CreateArrow()
        {
            const int size = 32;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Abs(x - 15.5f);
                bool inside = dx <= (31 - y) * 0.4f && y >= (12f - dx) * 0.6f;
                pixels[y * size + x] = inside ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }

        private void OnDestroy()
        {
            if (map != null)
            {
                if (world != null) world.Rebuilt -= map.RefreshAll;
                map.Dispose();
            }
            Destroy(material);
            Destroy(arrow);
        }
    }
}
