using FishNet.Object;
using StardustFalls.Items;
using StardustFalls.Player;
using UnityEngine;

namespace StardustFalls.Networking
{
    /// <summary>À mettre sur le prefab du joueur. Seul son propriétaire le contrôle.</summary>
    public sealed class PlayerNetwork : NetworkBehaviour
    {
        public override void OnStartClient()
        {
            var controller = GetComponent<PlayerController>();

            if (!IsOwner)
            {
                // Les autres joueurs sont déplacés par le NetworkTransform.
                controller.enabled = false;
                GetComponent<CharacterController>().enabled = false;
                return;
            }

            // Le prefab ne peut pas référencer la scène : on branche la caméra et l'interface ici.
            var camera = FindAnyObjectByType<ThirdPersonCamera>();
            controller.Bind(camera.transform, FindAnyObjectByType<PauseMenu>());
            camera.SetTarget(transform);
            camera.GetComponent<BlockInteractor>().SetPlayer(transform);
            FindAnyObjectByType<InventoryUI>().SetPlayer(transform);
        }
    }
}
