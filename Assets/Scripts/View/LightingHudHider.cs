using System.Collections;
using System.Reflection;
using UnityEngine;

namespace CastleArchitect.View
{
    /// <summary>
    /// Screenshot aid for <c>--hide-hud</c>: a few frames after start, disables every behaviour that draws IMGUI
    /// (declares an <c>OnGUI</c> method) so the frame shows only the world. Touches no HUD source file.
    /// </summary>
    public sealed class LightingHudHider : MonoBehaviour
    {
        private const int SettleFrames = 10;

        private IEnumerator Start()
        {
            for (int i = 0; i < SettleFrames; i++) yield return null;
            foreach (MonoBehaviour behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                if (behaviour == null || behaviour == this) continue;
                // Editing off first: it also hides the placement hover ghost, which is not IMGUI but is not world either.
                if (behaviour is CastleArchitect.Building.BlockPlacementController placement)
                    placement.SetEditingAllowed(false);
                MethodInfo onGui = behaviour.GetType().GetMethod("OnGUI",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (onGui != null) behaviour.enabled = false;
            }
        }
    }
}
