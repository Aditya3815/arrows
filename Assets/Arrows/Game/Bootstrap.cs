using UnityEngine;

namespace Arrows.Game
{
    /// <summary>Entry point: everything (camera, light, view, HUD, audio) is created from code, so no scene YAML is edited by hand.</summary>
    public static class Bootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            // The throwaway perf spike (Assets/Arrows/Spikes, kept until the phone numbers exist) also boots itself, and which of the two
            // AfterSceneLoad methods runs first is not defined. So start one frame later, remove whatever the spike built, then begin.
            var go = new GameObject("ArrowsStarter");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<Starter>();
        }

        sealed class Starter : MonoBehaviour
        {
            void Start()
            {
                var spike = GameObject.Find("PerfSpike");
                if (spike != null) Destroy(spike);
                var game = new GameObject("Arrows");
                DontDestroyOnLoad(game);
                game.AddComponent<GameController>();
                Destroy(gameObject);
            }
        }
    }
}
