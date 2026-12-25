using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Trunkd
{
    /// <summary>
    /// Hält das Spiel auf schwachen PCs flüssig: Ruckelt es länger, wird erst das Fell dünner, dann das Bild gröber.
    /// Nur im fertigen Spiel, denn im Editor würde das die Einstellungen im Projekt verändern.
    /// </summary>
    public sealed class SmoothRide : MonoBehaviour
    {
        const float Window = 1.5f;
        const float WantedRate = 50f;

        int step;
        int frames;
        float time = -3f;   // Beim Start ruckelt es immer kurz.

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            if (Application.isEditor) return;
            DontDestroyOnLoad(new GameObject("Smooth Ride", typeof(SmoothRide)));
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            // Einzelne Hänger (Laden, Fenster verschoben) zählen nicht.
            if (!Application.isFocused || dt > 0.4f) return;
            time += dt;
            if (time < 0f) return;
            frames++;
            if (time < Window) return;
            float rate = frames / time, screen = (float)Screen.currentResolution.refreshRateRatio.value;
            frames = 0;
            time = 0f;
            if (rate >= Mathf.Min(WantedRate, screen > 1f ? screen * 0.8f : WantedRate)) return;

            step++;
            time = -1f;
            UniversalRenderPipelineAsset pipeline = UniversalRenderPipeline.asset;
            if (step == 1) Fluff.Thin();
            else if (step == 2)
            {
                pipeline.msaaSampleCount = 2;
                pipeline.renderScale = 0.8f;
            }
            else
            {
                pipeline.msaaSampleCount = 1;
                pipeline.renderScale = 0.6f;
                enabled = false;
            }
            Debug.Log($"Nur {rate:F0} Bilder pro Sekunde, Grafik auf Sparstufe {step}.");
        }
    }
}
