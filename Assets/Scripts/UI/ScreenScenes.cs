using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CatchMe
{
    // Bootstrap owns the network session. Presentation scenes can be unloaded without disconnecting.
    public class ScreenScenes : MonoBehaviour
    {
        public SessionConnector session;
        public string intro = "Intro", lobby = "TeamLobby";
        void OnEnable() => session.manager.OnServerStarted += ConfigureSynchronization;
        void OnDisable() => session.manager.OnServerStarted -= ConfigureSynchronization;
        void ConfigureSynchronization()
        {
            var scenes = session.manager.SceneManager;
            scenes.SetClientSynchronizationMode(LoadSceneMode.Additive);
            // Intro and TeamLobby are loaded locally on each peer. Skipping them during NGO sync is expected.
            scenes.DisableValidationWarnings(true);
            scenes.VerifySceneBeforeLoading = (_, name, _) => name != intro && name != lobby;
        }

        IEnumerator Start()
        {
            var bootstrap = gameObject.scene;
            string[] screens = { intro, lobby };
            while (true)
            {
                bool connected = session.manager.IsConnectedClient && session.round.IsSpawned;
                var arena = SceneManager.GetSceneByName(session.round.ArenaName);
                string wanted = !connected ? intro : arena.isLoaded ? InGame.SceneName : lobby;
                var next = SceneManager.GetSceneByName(wanted);
                if (!next.isLoaded && (wanted == intro || wanted == lobby))
                {
                    yield return SceneManager.LoadSceneAsync(wanted, LoadSceneMode.Additive);
                    continue;
                }
                if (next.isLoaded && SceneManager.GetActiveScene() != next)
                    SceneManager.SetActiveScene(next);
                foreach (var name in screens)
                {
                    var old = SceneManager.GetSceneByName(name);
                    if (name != wanted && old.isLoaded && bootstrap.isLoaded)
                        yield return SceneManager.UnloadSceneAsync(old);
                }
                yield return null;
            }
        }
    }
}
