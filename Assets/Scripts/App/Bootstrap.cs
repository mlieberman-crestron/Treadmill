using UnityEngine;

namespace Treadmill.App
{
    /// <summary>
    /// Starts the app in any scene, including an empty one: everything is built
    /// from code, so the project needs no hand-made scene or prefabs yet.
    /// </summary>
    public static class Bootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Start()
        {
            if (Object.FindFirstObjectByType<AppController>() != null) return;
            new GameObject("Treadmill App").AddComponent<AppController>();
        }
    }
}
