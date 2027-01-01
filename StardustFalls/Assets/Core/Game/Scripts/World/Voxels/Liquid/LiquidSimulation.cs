using System;
using System.Collections.Generic;
using UnityEngine;

namespace StardustFalls.Voxels
{
    /// <summary>
    /// La simulation de l'eau : un automate cellulaire qui ne calcule que les cellules « actives ».
    /// Une cellule dort tant que rien ne peut bouger autour d'elle : une grande étendue calme ne coûte rien.
    ///
    /// Règles, pour une cellule qui contient de l'eau :
    ///   1. L'eau tombe tant que la cellule du dessous a de la place.
    ///   2. Sur les côtés, elle s'égalise avec un voisin plus bas d'au moins 2 couches
    ///      (on compare les surfaces réelles, donc une dalle compte comme une marche).
    /// Une seule couche ne coule donc pas, deux se partagent, et plus il y en a, plus l'eau s'étale.
    /// Une source ne perd jamais d'eau.
    /// </summary>
    public sealed class LiquidSimulation : IDisposable
    {
        private readonly VoxelWorld world;
        private readonly Queue<Vector3Int> queue = new();
        private readonly HashSet<Vector3Int> queued = new();
        private readonly Vector3Int[] sides =
            { Vector3Int.right, new Vector3Int(0, 0, 1), Vector3Int.left, new Vector3Int(0, 0, -1) };
        private readonly Vector3Int[] around =
        {
            Vector3Int.right, Vector3Int.left, Vector3Int.up, Vector3Int.down,
            new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1)
        };
        private int rotation; // change l'ordre des côtés à chaque pas, pour que l'eau ne penche pas d'un côté

        public int QueueCount => queue.Count;

        public LiquidSimulation(VoxelWorld world)
        {
            this.world = world;
            world.LiquidChanged += Wake;
            world.CellChanged += Wake;
        }

        public void Dispose()
        {
            world.LiquidChanged -= Wake;
            world.CellChanged -= Wake;
        }

        /// <summary>Réveille toutes les cellules d'eau qui peuvent bouger (après un chargement).</summary>
        public void WakeAll()
        {
            Vector3Int size = world.SizeInCells;
            for (int y = 0; y < size.y; y++)
            for (int z = 0; z < size.z; z++)
            for (int x = 0; x < size.x; x++)
            {
                var c = new Vector3Int(x, y, z);
                if (Liquid.Level(world.Get(c).liquid) > 0 && Step(c, false)) Enqueue(c);
            }
        }

        /// <summary>Calcule au plus « budget » cellules. Renvoie le nombre de cellules traitées.</summary>
        public int Tick(int budget)
        {
            rotation = (rotation + 1) & 3;
            int count = Mathf.Min(budget, queue.Count);
            for (int i = 0; i < count; i++)
            {
                Vector3Int c = queue.Dequeue();
                queued.Remove(c);
                Step(c, true);
            }
            return count;
        }

        // Une cellule a changé : elle et ses voisines peuvent de nouveau bouger.
        private void Wake(Vector3Int c)
        {
            Enqueue(c);
            for (int i = 0; i < around.Length; i++) Enqueue(c + around[i]);
        }

        private void Enqueue(Vector3Int c)
        {
            if (!world.Contains(c) || Liquid.Level(world.Get(c).liquid) == 0) return;
            if (queued.Add(c)) queue.Enqueue(c);
        }

        // Applique les règles à une cellule. apply = false : dit seulement si quelque chose pourrait bouger.
        private bool Step(Vector3Int c, bool apply)
        {
            Voxel v = world.Get(c);
            int level = Liquid.Level(v.liquid);
            if (level == 0) return false;
            bool moved = false;

            // 1. Vers le bas.
            Vector3Int below = c + Vector3Int.down;
            if (world.Contains(below) && Liquid.BottomOpen(v))
            {
                Voxel b = world.Get(below);
                if (Liquid.TopOpen(b) && !Liquid.IsSource(b.liquid))
                {
                    int move = Mathf.Min(level, Liquid.Capacity(b) - Liquid.Level(b.liquid));
                    if (move > 0)
                    {
                        if (!apply) return true;
                        Move(c, v, below, b, move);
                        moved = true;
                        v = world.Get(c);
                        level = Liquid.Level(v.liquid);
                    }
                }
            }

            // 2. Sur les côtés.
            for (int i = 0; i < 4 && level > 0; i++)
            {
                Vector3Int dir = sides[(i + rotation) & 3];
                Vector3Int n = c + dir;
                if (!world.Contains(n)) continue;

                Voxel nv = world.Get(n);
                int axis = dir.x != 0 ? 0 : 2;
                int sign = dir.x != 0 ? dir.x : dir.z;
                if (!Liquid.SideOpen(v, axis, sign) || !Liquid.SideOpen(nv, axis, -sign)
                    || Liquid.IsSource(nv.liquid)) continue;

                int room = Liquid.Capacity(nv) - Liquid.Level(nv.liquid);
                int diff = Surface(c, v) - Surface(n, nv);
                if (room <= 0 || diff < 2) continue;

                if (!apply) return true;
                Move(c, v, n, nv, Mathf.Min(diff / 2, level, room));
                moved = true;
                v = world.Get(c);
                level = Liquid.Level(v.liquid);
            }
            return moved;
        }

        // La hauteur de la surface de l'eau (ou du sol s'il n'y en a pas), en huitièmes de mètre.
        private static int Surface(Vector3Int c, Voxel v)
        {
            Liquid.FreeSpace(v, out int floor, out _);
            return c.y * Liquid.Layers + floor + Liquid.Level(v.liquid);
        }

        private void Move(Vector3Int from, Voxel fromVoxel, Vector3Int to, Voxel toVoxel, int amount)
        {
            if (!Liquid.IsSource(fromVoxel.liquid))
                world.SetLiquid(from, Liquid.Make(Liquid.Level(fromVoxel.liquid) - amount, false));
            world.SetLiquid(to, Liquid.Make(Liquid.Level(toVoxel.liquid) + amount, false));
        }
    }
}
