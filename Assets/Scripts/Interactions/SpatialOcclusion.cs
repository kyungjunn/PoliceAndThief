using UnityEngine;

namespace CatchMe
{
    // Only wake the filter while the associated emitter is playing.
    public sealed class SpatialOcclusion : MonoBehaviour
    {
        AudioSource source;
        AudioLowPassFilter filter;
        float volume, nextCheck;
        Vector3 offset;

        public static void Listen(AudioSource sound, float height = 0)
        {
            if (!sound || !sound.isPlaying) return;
            if (!sound.TryGetComponent<SpatialOcclusion>(out var effect))
            {
                effect = sound.gameObject.AddComponent<SpatialOcclusion>();
                effect.source = sound;
                effect.volume = sound.volume;
                effect.offset = Vector3.up * height;
            }
            effect.enabled = true;
            effect.Update();
        }

        void Update()
        {
            if (!source || !source.isPlaying) { enabled = false; return; }
            if (Time.unscaledTime < nextCheck) return;
            nextCheck = Time.unscaledTime + .2f;
            var camera = Camera.main;
            if (!camera) return;
            var from = transform.position + offset;
            var to = camera.transform.position;
            var range = source.maxDistance;
            bool blocked = (from - to).sqrMagnitude > range * range || !ClassicArena.Visible(from, to);
            source.volume = blocked ? volume * .38f : volume;
            if (blocked && !filter)
            {
                filter = gameObject.AddComponent<AudioLowPassFilter>();
                filter.cutoffFrequency = 1150;
            }
            if (filter) filter.enabled = blocked;
        }

        void OnDisable()
        {
            if (filter) filter.enabled = false;
            if (source) source.volume = volume;
            nextCheck = 0;
        }
    }
}
