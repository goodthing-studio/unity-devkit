using UnityEngine;

namespace Devkit
{
    /// <summary>Created automatically: keeps the dsp/input clock offset fresh and fires scheduled injected input in real-time mode.</summary>
    [DefaultExecutionOrder(-10000)]
    public sealed class DevRunner : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Create()
        {
            if (!Dev.Enabled) return;
            Dev.HookErrors();
            var go = new GameObject("[Devkit]") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(go);
            go.AddComponent<DevRunner>();
        }

        void Update()
        {
            DevClock.UpdateRealOffset();
            if (!DevClock.Fake) DevInput.Pump(DevClock.DspTime + 0.002);
        }
    }
}
