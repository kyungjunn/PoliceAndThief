using UnityEngine;

namespace CatchMe
{
    public class PoliceStation : MonoBehaviour
    {
        public Transform outerShutter, innerGrille, intake;
        public Renderer indicator, intakePaint;
        public AudioClip shutterSound, lockSound, depositSound;
        AudioSource speaker;
        GatePhase lastPhase;
        double lastRelease = -100, lastDeposit = -100;
        bool lastRescuing;
        MaterialPropertyBlock tint;
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        public static readonly Color LockedColor = new(.94f, .17f, .13f);
        public static readonly Color OpenColor = new(1, .76f, .16f);
        public static readonly Color ReleasedColor = new(.22f, .95f, .5f);
        // Cell walls have a 6 x 5 m clear interior in station-local space.
        [SerializeField] Vector2 cellHalfSize = new(3, 2.5f);
        public Vector3 IntakeSightPoint => transform.TransformPoint(new Vector3(0, 1, 3.65f));

        public Vector3 LimitCellMotion(Vector3 position, float radius)
        {
            var local = transform.InverseTransformPoint(position);
            local.x = Mathf.Clamp(local.x, -cellHalfSize.x + radius, cellHalfSize.x - radius);
            local.z = Mathf.Clamp(local.z, -cellHalfSize.y + radius, cellHalfSize.y - radius);
            return transform.TransformPoint(local);
        }

        RoundController round;
        void Start()
        {
            tint = new MaterialPropertyBlock();
            round = FindFirstObjectByType<RoundController>();
            if (round) SizeIntake(round.config.jailIntakeRange);
            speaker = gameObject.AddComponent<AudioSource>();
            speaker.playOnAwake = false;
            speaker.spatialBlend = 1;
            speaker.minDistance = 4;
            speaker.maxDistance = 22;
            speaker.rolloffMode = AudioRolloffMode.Linear;
        }

        void Play(AudioClip clip, float volume)
        {
            speaker.PlayOneShot(clip, volume);
            SpatialOcclusion.Listen(speaker, 1);
        }

        void Update()
        {
            if (!round || !round.IsSpawned) return;
            double now = round.NetworkManager.ServerTime.Time;
            if (!round.IsServer) ApplyGates(round.ShutterFraction(now), round.GrilleFraction(now));
            var phase = round.Security.Value;
            if (phase != lastPhase && (phase == GatePhase.Opening || phase == GatePhase.Closing))
                Play(shutterSound, .8f);
            if (round.Rescuing.Value && !lastRescuing || round.LastReleaseAt.Value > lastRelease)
                Play(lockSound, .7f);
            if (round.LastDepositAt.Value > lastDeposit) Play(depositSound, .65f);
            lastRelease = round.LastReleaseAt.Value;
            lastDeposit = round.LastDepositAt.Value;
            lastRescuing = round.Rescuing.Value;
            lastPhase = phase;
            var light = now - lastRelease < round.config.grilleCycle ? ReleasedColor :
                phase == GatePhase.Open || phase == GatePhase.Opening ? OpenColor : LockedColor;
            tint.SetColor(BaseColor, light);
            indicator.SetPropertyBlock(tint);
            Color ring = now - lastDeposit < .55 ? ReleasedColor : OpenColor;
            var local = round.NetworkManager.LocalClient?.PlayerObject;
            if (local && local.TryGetComponent<ChasePlayer>(out var officer) && officer.IsCarrying)
            {
                var arena = GetComponentInParent<ClassicArena>();
                var status = arena.CheckIntake(officer.transform.position, officer.Grounded, round.config.jailIntakeRange);
                if (status == ClassicArena.IntakeStatus.Ready) ring = ReleasedColor;
                if (status == ClassicArena.IntakeStatus.Blocked) ring = LockedColor;
            }
            tint.SetColor(BaseColor, ring);
            intakePaint.SetPropertyBlock(tint);
        }

        public bool InDoorway(Vector3 feet)
        {
            var p = transform.InverseTransformPoint(feet);
            return Mathf.Abs(p.x) < 2.85f && p.z > -2.65f && p.z < 3.6f && p.y < 3.35f;
        }

        public void ApplyGates(float shutter, float grille)
        {
            outerShutter.localPosition = Vector3.up * (3.25f * shutter);
            innerGrille.localPosition = Vector3.right * (4.95f * grille);
        }

        public void SizeIntake(float radius)
        {
            intake.localScale = new Vector3(radius / 2.25f, 1, radius / 2.25f);
        }
    }
}
