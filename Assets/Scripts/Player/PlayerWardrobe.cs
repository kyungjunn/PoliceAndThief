using System;
using Unity.Netcode;
using UnityEngine;

namespace CatchMe
{
    public class PlayerWardrobe : NetworkBehaviour
    {
        public MinimoCharacterCustomizer character;
        public CostumePreset roleDefault;
        public CostumePreset[] choices;
        // Zero means use this prefab's default. All other IDs are role-independent.
        public NetworkVariable<int> Selection = new();
        RoundController round;

        public override void OnNetworkSpawn()
        {
            round = FindFirstObjectByType<RoundController>();
            Selection.OnValueChanged += Apply;
            Apply(0, Selection.Value);
        }

        public override void OnNetworkDespawn() => Selection.OnValueChanged -= Apply;

        void Apply(int previous, int id)
        {
            var preset = Array.Find(choices, item => item && item.id == id);
            character.ResetToDefaultCharacter();
            if (!preset) preset = roleDefault;
            if (preset) preset.Apply(character);
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Owner)]
        public void SelectRpc(int id)
        {
            if (round.State.Value != Phase.Waiting || GetComponent<ChasePlayer>().Ready.Value) return;
            if (id == 0 || Array.Exists(choices, item => item && item.id == id)) Selection.Value = id;
        }
    }
}
