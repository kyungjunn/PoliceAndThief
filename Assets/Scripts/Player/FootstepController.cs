using UnityEngine;

namespace CatchMe
{
    public enum GroundMotion : byte { Idle, StealthWalk, Walk, Sprint }

    [RequireComponent(typeof(AudioSource))]
    public class FootstepController : MonoBehaviour
    {
        public AudioClip[] footsteps;
        [Range(0, 1)] public float walkVolume = .5f, sprintVolume = 1;
        public Vector2 pitchRange = new(.95f, 1.05f);
        ChasePlayer player;
        AudioSource source;
        float nextStep;

        void Awake()
        {
            player = GetComponentInParent<ChasePlayer>();
            source = GetComponent<AudioSource>();
        }

        void Update()
        {
            if (!player.IsSpawned || !player.IsClient) return;
            var round = player.Round;
            var motion = player.Gait.Value;
            bool sprint = motion == GroundMotion.Sprint;
            if (round.State.Value != Phase.Playing || player.Dragged.Value || (!sprint && motion != GroundMotion.Walk))
            {
                nextStep = 0;
                if (source.isPlaying) source.Stop();
                return;
            }
            if (Time.time < nextStep || footsteps.Length == 0) return;
            var config = round.config;
            source.maxDistance = sprint ? config.sprintFootstepDistance : config.walkFootstepDistance;
            source.pitch = Random.Range(pitchRange.x, pitchRange.y);
            source.PlayOneShot(footsteps[Random.Range(0, footsteps.Length)], sprint ? sprintVolume : walkVolume);
            nextStep = Time.time + (sprint ? config.sprintFootstepInterval : config.walkFootstepInterval);
        }
    }
}
