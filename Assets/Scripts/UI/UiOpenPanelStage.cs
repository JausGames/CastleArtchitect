using System;
using System.Collections;
using System.Reflection;
using UnityEngine;

namespace CastleArchitect.UI
{
    /// <summary>
    /// Screenshot aid for story 058 (AC-2, before and after captures): <c>--ui-open saveload</c> opens the save and load
    /// panel on its castle list, as Ctrl+O would, so a capture reaches it without keys. It calls the panel's own open
    /// method by reflection and changes nothing else. Does nothing without the argument.
    /// </summary>
    public sealed class UiOpenPanelStage : MonoBehaviour
    {
        private const string Argument = "--ui-open";
        private const int SettleFrames = 30;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == Argument && args[i + 1] == "saveload")
                    new GameObject(nameof(UiOpenPanelStage)).AddComponent<UiOpenPanelStage>();
        }

        private IEnumerator Start()
        {
            for (int i = 0; i < SettleFrames; i++) yield return null;
            var panel = FindFirstObjectByType<SaveLoadPanel>();
            MethodInfo open = typeof(SaveLoadPanel).GetMethod("OpenList", BindingFlags.Instance | BindingFlags.NonPublic);
            if (panel == null || open == null)
            {
                Debug.LogWarning("UiOpenPanelStage: no save and load panel to open");
                yield break;
            }
            Type tab = open.GetParameters()[0].ParameterType;
            open.Invoke(panel, new[] { Enum.ToObject(tab, 0) });
        }
    }
}
