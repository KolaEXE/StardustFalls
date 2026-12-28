using FishNet.Object;
using StardustFalls.Controls;
using StardustFalls.Items;
using StardustFalls.Map;
using StardustFalls.Player;
using UnityEngine;

namespace StardustFalls.Networking
{
    /// <summary>
    /// À mettre sur le prefab du joueur. Seul son propriétaire le contrôle ;
    /// les autres joueurs sont déplacés par le NetworkTransform.
    /// </summary>
    public sealed class PlayerNetwork : NetworkBehaviour
    {
        private MapUI map;

        public override void OnStartClient()
        {
            var controller = GetComponent<PlayerController>();
            map = FindFirstObjectByType<MapUI>();

            if (!IsOwner)
            {
                controller.enabled = false;
                GetComponent<CharacterController>().enabled = false;
                if (map != null) map.AddMarker(transform);
                return;
            }

            // Le prefab ne peut pas référencer la scène : on branche ici la caméra, les touches et l'interface.
            var pause = FindFirstObjectByType<PauseMenu>();
            var input = FindFirstObjectByType<InputService>();
            var camera = FindFirstObjectByType<ThirdPersonCamera>();
            var inventory = GetComponent<PlayerInventory>();

            controller.Bind(camera.transform, pause, input);
            inventory.Bind(input, pause);
            camera.SetTarget(transform);
            camera.GetComponent<BlockInteractor>().SetLocalPlayer(transform, inventory);
            FindFirstObjectByType<InventoryUI>().SetLocalPlayer(transform, inventory);
            if (map != null) map.SetLocalPlayer(transform);
        }

        public override void OnStopClient()
        {
            if (map != null) map.RemoveMarker(transform);
        }
    }
}
