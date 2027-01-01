using System;
using System.Collections.Generic;
using UnityEngine;

namespace StardustFalls.Voxels
{
    /// <summary>
    /// Fait tourner la simulation de l'eau quelques fois par seconde. Seul l'hôte la lance :
    /// les clients reçoivent les changements par le réseau (voir WorldNetwork).
    /// </summary>
    public sealed class LiquidSimulator : MonoBehaviour
    {
        [SerializeField] private VoxelWorldBehaviour worldBehaviour;
        [SerializeField, Range(2f, 20f)] private float ticksPerSecond = 10f;
        [Tooltip("Plafond de cellules calculées par pas : une inondation énorme ne ralentit jamais le jeu.")]
        [SerializeField, Min(100)] private int maxCellsPerTick = 2000;

        private readonly List<LiquidChange> buffer = new();
        private LiquidSimulation simulation;
        private float timer;

        /// <summary>Déclenché après chaque pas, avec les changements à envoyer. La liste est réutilisée.</summary>
        public event Action<List<LiquidChange>> Changed;

        public bool IsRunning => simulation != null;

        public void StartSimulation()
        {
            if (simulation != null) return;
            if (worldBehaviour == null || worldBehaviour.World == null)
            {
                Debug.LogError("LiquidSimulator : le champ World Behaviour est vide.", this);
                return;
            }

            worldBehaviour.World.RecordLiquidChanges = true;
            simulation = new LiquidSimulation(worldBehaviour.World);
            simulation.WakeAll();
            worldBehaviour.Reloaded += OnReloaded;
        }

        public void StopSimulation()
        {
            if (simulation == null) return;
            worldBehaviour.Reloaded -= OnReloaded;
            worldBehaviour.World.RecordLiquidChanges = false;
            simulation.Dispose();
            simulation = null;
        }

        private void OnReloaded() => simulation?.WakeAll();

        private void Update()
        {
            if (simulation == null) return;

            timer += Time.deltaTime;
            float interval = 1f / ticksPerSecond;
            if (timer < interval) return;
            timer = Mathf.Min(timer - interval, interval); // si le jeu ralentit, on saute des pas

            simulation.Tick(maxCellsPerTick);

            buffer.Clear();
            worldBehaviour.World.DrainPendingLiquid(buffer);
            if (buffer.Count > 0) Changed?.Invoke(buffer);
        }

        private void OnDestroy() => StopSimulation();
    }
}
