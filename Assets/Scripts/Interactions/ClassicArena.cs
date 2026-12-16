using UnityEngine;
using UnityEngine.AI;

namespace CatchMe
{
    public class ClassicArena : MonoBehaviour
    {
        InteriorTarget[] targets;
        public InteriorTarget[] Targets => targets ??= GetComponentsInChildren<InteriorTarget>();
        StepSurface[] rooms;
        public Transform interiorBounds; // Fallback for maps with a single legacy cafe.
        public bool Inside(Vector3 position)
        {
            rooms ??= System.Array.FindAll(GetComponentsInChildren<StepSurface>(), s => s.roomHeight > 0);
            foreach (var room in rooms)
                if (room.Contains(position)) return true;
            if (rooms.Length != 0 || !interiorBounds) return false;
            var p = interiorBounds.InverseTransformPoint(position);
            return Mathf.Abs(p.x) < 5 && Mathf.Abs(p.z) < 4 && p.y >= -.1f && p.y < 3.3f;
        }
        public Transform policeSpawn, jail, jailIntake, fallbackExit;
        public Transform[] policeSpawns, thiefSpawns, exits, terminals;

        public string SpawnError(int police, int thieves)
        {
            if (policeSpawns == null || policeSpawns.Length < police ||
                thiefSpawns == null || thiefSpawns.Length < thieves)
                return "팀 시작 위치가 부족해요.";
            if (!jail || !jailIntake || !Station || !fallbackExit || exits == null || exits.Length == 0 ||
                terminals == null || terminals.Length == 0 || directRescuePoints == null || directRescuePoints.Length == 0 ||
                System.Array.Exists(terminals, t => !t) || System.Array.Exists(directRescuePoints, t => !t) ||
                System.Array.Exists(exits, t => !t)) return "감옥 또는 구출 지점이 누락됐어요.";
            Physics.SyncTransforms();
            var points = new Vector3[police + thieves];
            for (int i = 0; i < points.Length; i++)
            {
                var marker = i < police ? policeSpawns[i] : thiefSpawns[i - police];
                if (!marker) return "시작 위치가 누락됐어요.";
                var at = points[i] = marker.position;
                if (!ClearCapsule(at, System.Array.Empty<ChasePlayer>()) ||
                    !Physics.Raycast(at + Vector3.up * .3f, Vector3.down, .6f, 1, QueryTriggerInteraction.Ignore))
                    return $"시작 위치가 막혀 있어요 ({marker.name}).";
                for (int j = 0; j < i; j++)
                {
                    if ((at - points[j]).sqrMagnitude < 1) return "시작 위치가 겹쳐요.";
                    if (j >= police || i < police) continue;
                    var eye = points[j] + Vector3.up * 1.45f;
                    if (Visible(eye, at + Vector3.up) || Visible(eye, at + Vector3.up * 1.45f))
                        return $"경찰에게 시작 위치가 노출돼요 ({marker.name}).";
                }
            }
            return null;
        }
        [Tooltip("Left and right approach markers outside the common station.")]
        public Transform[] directRescuePoints;

        PoliceStation station;
        public PoliceStation Station => station ? station : station = jail.GetComponentInParent<PoliceStation>();

        public enum IntakeStatus { Outside, Land, Blocked, Ready }

        public IntakeStatus CheckIntake(Vector3 position, bool grounded, float radius)
        {
            Vector3 offset = position - jailIntake.position;
            if (offset.x * offset.x + offset.z * offset.z > radius * radius) return IntakeStatus.Outside;
            if (!grounded || Mathf.Abs(offset.y) > .5f) return IntakeStatus.Land;
            return Visible(position + Vector3.up, Station.IntakeSightPoint) ? IntakeStatus.Ready : IntakeStatus.Blocked;
        }

        public int NearestPoint(Vector3 position, bool direct, out Transform point)
        {
            var points = direct ? directRescuePoints : terminals;
            int best = 0;
            var chest = position + Vector3.up;
            for (int i = 1; i < points.Length; i++)
                if ((points[i].position - chest).sqrMagnitude < (points[best].position - chest).sqrMagnitude) best = i;
            point = points[best];
            return best;
        }

        public bool IsNearPoint(Vector3 position, bool direct, float range)
        {
            NearestPoint(position, direct, out var point);
            return (point.position - position - Vector3.up).sqrMagnitude <= range * range;
        }

        static bool ClearCapsule(Vector3 position, ChasePlayer[] players, ChasePlayer ignore = null)
        {
            if (Physics.CheckCapsule(position + Vector3.up * .39f, position + Vector3.up * 1.45f,
                .35f, 1, QueryTriggerInteraction.Ignore)) return false;
            foreach (var p in players)
                if (p != ignore && (p.transform.position - position).sqrMagnitude < 1f) return false;
            return true;
        }

        public bool TryPrisonerPosition(ChasePlayer[] players, ChasePlayer prisoner, out Vector3 spot)
        {
            for (int row = 0; row < 3; row++)
                for (int column = -2; column <= 2; column++)
                {
                    spot = jail.TransformPoint(new Vector3(column * 1.1f, 0, 1.25f - row * 1.15f));
                    if (ClearCapsule(spot, players, prisoner)) return true;
                }
            spot = default;
            return false;
        }

        public Vector3 DropPosition(ChasePlayer prisoner, ChasePlayer[] players)
        {
            var origin = prisoner.transform.position;
            for (int ring = 0; ring <= 5; ring++)
                for (int i = 0; i < (ring == 0 ? 1 : 12); i++)
                {
                    var point = origin + Quaternion.Euler(0, i * 30, 0) * Vector3.forward * ring;
                    if (!Physics.Raycast(point + Vector3.up * .5f, Vector3.down, out var hit, 2.5f, 1,
                        QueryTriggerInteraction.Ignore)) continue;
                    point = hit.point + Vector3.up * .06f;
                    if (ClearCapsule(point, players, prisoner) && Visible(origin + Vector3.up, point + Vector3.up))
                        return point;
                }
            return ReleasePosition(players);
        }

        [Tooltip("Skip InGame's shared occlusion bake when this arena was not included in it.")]
        public bool disableBakedOcclusion;
        public NavMeshData walkData;
        NavMeshDataInstance walkSurface;

        public void PrepareRoutes()
        {
            if (walkSurface.valid) return;
            if (walkData) walkSurface = NavMesh.AddNavMeshData(walkData);
        }

        void OnDestroy()
        {
            if (walkSurface.valid) walkSurface.Remove();
        }

        public static bool TryWalkDistance(Vector3 start, Vector3 end, out float distance)
        {
            distance = 0;
            if (!NavMesh.SamplePosition(start, out var from, 1.6f, NavMesh.AllAreas) ||
                !NavMesh.SamplePosition(end, out var to, .8f, NavMesh.AllAreas)) return false;
            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(from.position, to.position, NavMesh.AllAreas, path) ||
                path.status != NavMeshPathStatus.PathComplete) return false;
            var corners = path.corners;
            for (int i = 1; i < corners.Length; i++) distance += Vector3.Distance(corners[i-1], corners[i]);
            return true;
        }

        public Vector3 ReleasePosition(ChasePlayer[] players)
        {
            Vector3 best = fallbackExit.position;
            float bestDistance = -1;
            foreach (Transform exit in exits)
            {
                if (!ClearCapsule(exit.position, players)) continue;
                float distance = float.MaxValue;
                foreach (var player in players)
                {
                    if (!player.Police.Value) continue;
                    if (!TryWalkDistance(player.transform.position, exit.position, out float route))
                        route = Vector3.Distance(exit.position, player.transform.position);
                    distance = Mathf.Min(distance, route);
                }
                if (distance <= bestDistance) continue;
                best = exit.position;
                bestDistance = distance;
            }
            if (bestDistance >= 0 || ClearCapsule(best, players)) return best;
            for (int i = 1; i <= 3; i++)
                foreach (int side in new[] { -1, 1 })
                {
                    var spot = best + fallbackExit.right * (side * i * 1.25f);
                    if (ClearCapsule(spot, players)) return spot;
                }
            return best;
        }

        // Arena colliders use Default. Player capsules use Ignore Raycast.
        public static bool Visible(Vector3 from, Vector3 to)
            => !Physics.Linecast(from, to, 1, QueryTriggerInteraction.Ignore);
    }
}
