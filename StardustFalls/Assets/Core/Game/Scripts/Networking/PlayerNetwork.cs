using FishNet.Object;
using StardustFalls.Controls;
using StardustFalls.Items;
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
            var camera = FindFirstObjectByType<ThirdPersonCamera>();
            controller.Bind(camera.transform, FindFirstObjectByType<PauseMenu>(), FindFirstObjectByType<InputService>());
            camera.SetTarget(transform);
            camera.GetComponent<BlockInteractor>().SetPlayer(transform);
            FindFirstObjectByType<InventoryUI>().SetPlayer(transform);
        }
    }
}
