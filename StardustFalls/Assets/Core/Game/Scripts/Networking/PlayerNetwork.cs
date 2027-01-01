using FishNet.Object;
using StardustFalls.Controls;
using StardustFalls.Items;
using StardustFalls.Player;
using StardustFalls.Voxels;
using UnityEngine;

namespace StardustFalls.Networking
{
    /// <summary>
    /// À mettre sur le prefab du joueur. Seul son propriétaire le contrôle ;
    /// les autres joueurs sont déplacés par le NetworkTransform.
    /// </summary>
    public sealed class PlayerNetwork : NetworkBehaviour
    {
        public override void OnStartClient()
        {
            var controller = GetComponent<PlayerController>();

            if (!IsOwner)
            {
                controller.enabled = false;
                GetComponent<CharacterController>().enabled = false;
                return;
            }

            // Le prefab ne peut pas référencer la scène : on branche ici la caméra, les touches et l'interface.
            var pause = FindFirstObjectByType<PauseMenu>();
            var input = FindFirstObjectByType<InputService>();
            var camera = FindFirstObjectByType<ThirdPersonCamera>();
            var inventory = GetComponent<PlayerInventory>();
            var world = FindFirstObjectByType<VoxelWorldBehaviour>();

            controller.Bind(camera.transform, pause, input, world);
            inventory.Bind(input, pause);
            camera.SetTarget(transform);
            camera.GetComponent<BlockInteractor>().SetLocalPlayer(transform, inventory);
            FindFirstObjectByType<InventoryUI>().SetLocalPlayer(transform, inventory);
        }
    }
}
