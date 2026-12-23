using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Comfort;

namespace EscapeFire.Core
{
    /// <summary>
    /// The black tunnel that closes in while walking or turning (anti motion sickness). Off by the project owner's
    /// choice after the headset playtest of 16/12: it made the game hard to see. Every rig still has it, so setting
    /// <see cref="On"/> to true brings it back in all scenes.
    /// </summary>
    public static class MovementVignette
    {
        public static readonly bool On = false;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Apply();
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Apply();

        private static void Apply()
        {
            foreach (var v in Object.FindObjectsByType<TunnelingVignetteController>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                v.gameObject.SetActive(On);
        }
    }
}
