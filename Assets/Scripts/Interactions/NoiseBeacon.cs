using Unity.Netcode;
using UnityEngine;

namespace CatchMe
{
    public sealed class NoiseBeacon : InteriorTarget
    {
        const double Duration = 3, Cooldown = 25;
        readonly NetworkVariable<double> activeUntil = new(), readyAt = new();
        ulong operatorId;
        public bool Active => IsSpawned && NetworkManager.ServerTime.Time < activeUntil.Value;

        public override bool CanUse(ChasePlayer p) => IsSpawned && !p.IsCarrying &&
            (p.Police.Value ? Active : !Active);

        public override string Prompt(ChasePlayer p, ChasePlayer[] players)
        {
            if (p.Police.Value) return "E 소음 끄기";
            var left = readyAt.Value - NetworkManager.ServerTime.Time;
            return left > 0 ? $"재사용 {Mathf.CeilToInt((float)left)}초" : "E 소음 교란";
        }

        internal override void Use(ChasePlayer p, ChasePlayer[] players, double now, InteriorAction action)
        {
            if (action != InteriorAction.Use || p.IsCarrying) return;
            if (p.Police.Value)
            {
                if (now < activeUntil.Value) activeUntil.Value = 0;
                return;
            }
            if (now < readyAt.Value) return;
            operatorId = p.OwnerClientId;
            readyAt.Value = now + Cooldown;
            activeUntil.Value = now + Duration;
        }

        public override void OnNetworkSpawn()
        {
            activeUntil.OnValueChanged += Play;
            Play(0, activeUntil.Value);
        }

        void Play(double previous, double end)
        {
            if (!IsClient) return;
            mechanism.Stop();
            double left = end - NetworkManager.ServerTime.Time;
            if (left <= 0) return;
            mechanism.time = Mathf.Clamp((float)(Duration - left), 0, mechanism.clip.length - .01f);
            mechanism.Play();
            SpatialOcclusion.Listen(mechanism);
        }

        internal override void Advance(ChasePlayer[] players, double now)
        {
            if (activeUntil.Value > 0 && now >= activeUntil.Value) activeUntil.Value = 0;
        }

        internal void Disconnected(ulong id)
        {
            if (operatorId == id) ResetInteraction();
        }

        internal override void ResetInteraction()
        {
            activeUntil.Value = readyAt.Value = 0;
            operatorId = ulong.MaxValue;
        }

        public override void OnNetworkDespawn()
        {
            activeUntil.OnValueChanged -= Play;
            if (mechanism) mechanism.Stop();
        }
    }
}
