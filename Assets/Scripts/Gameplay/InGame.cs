using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatchMe
{
    // Shared match presentation. The selected map supplies geometry and gameplay anchors.
    public class InGame : MonoBehaviour
    {
        public const string SceneName = "InGame";
        public Camera chaseCamera;
        public GameObject mainCanvas;

        void OnEnable()
        {
            SceneManager.activeSceneChanged += ShowActiveScene;
            ShowActiveScene(default, SceneManager.GetActiveScene());
        }

        void OnDisable() => SceneManager.activeSceneChanged -= ShowActiveScene;

        void ShowActiveScene(Scene previous, Scene active)
        {
            bool visible = active == gameObject.scene;
            if (visible)
            {
                var arena = FindFirstObjectByType<ClassicArena>();
                if (arena && arena.disableBakedOcclusion) chaseCamera.useOcclusionCulling = false;
            }
            chaseCamera.gameObject.SetActive(visible);
            mainCanvas.SetActive(visible);
        }

        public SceneEventProgressStatus LoadMap(NetworkManager manager, MapData map) =>
            manager.SceneManager.LoadScene(map.sceneName, LoadSceneMode.Additive);
    }
}
