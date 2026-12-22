using UnityEngine;

namespace ArcLance
{
    /// <summary>Makes the game start from any scene (including an empty one) when Play is pressed.</summary>
    public static class Bootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            // phones and tablets are capped at 30 frames a second unless the game asks for more
            if (Application.isMobilePlatform) Application.targetFrameRate = 60;
            if (Object.FindFirstObjectByType<Game>() == null)
                new GameObject(Application.productName).AddComponent<Game>();
        }
    }
}
