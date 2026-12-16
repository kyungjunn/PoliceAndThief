using UnityEngine;

namespace CatchMe
{
    [CreateAssetMenu(menuName = "ThiefTag/Classic map")]
    public class MapData : ScriptableObject
    {
        public string mapId, displayName, sceneName;
        public Sprite thumbnail;
        public int minPlayers = ClassicRules.Minimum, maxPlayers = ClassicRules.Maximum;
        public bool isEnabled = true;
        public bool manualSelectionOnly;

        public bool Supports(int players) => isEnabled && !string.IsNullOrWhiteSpace(mapId) &&
            mapId != RoundController.RandomMap && System.Text.Encoding.UTF8.GetByteCount(mapId) <= 61 &&
            players >= minPlayers && players <= maxPlayers && !string.IsNullOrEmpty(sceneName) &&
            Application.CanStreamedLevelBeLoaded(sceneName);
    }
}
