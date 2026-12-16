using Unity.Collections;
using Unity.Netcode;

namespace CatchMe
{
    public static class ClassicRules
    {
        public const int Minimum = 4, Maximum = 8;
        public static int Limit(int players) => players < Minimum ? 1 : (players - 1) / 2;
        public static bool Valid(int players, int police, bool editing = false) =>
            players >= (editing ? 1 : Minimum) && players <= Maximum && police >= 1 && police <= Limit(players);
    }

    public struct RoomSettings : INetworkSerializable, System.IEquatable<RoomSettings>
    {
        public FixedString64Bytes MapId;
        public int PoliceCount;

        public RoomSettings(FixedString64Bytes map, int police)
        {
            MapId = map;
            PoliceCount = police;
        }

        public bool Equals(RoomSettings other) => MapId == other.MapId && PoliceCount == other.PoliceCount;

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref MapId);
            serializer.SerializeValue(ref PoliceCount);
        }
    }
}
