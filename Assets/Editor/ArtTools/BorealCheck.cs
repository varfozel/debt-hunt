using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;

namespace DebtHunt.Art
{
    public static class BorealCheck
    {
        const string ScenePath = "Assets/Scenes/Archive/SceneForCodex.unity";
        static readonly Vector3[] Eyes = {
            new(-5,2.6f,-38), new(3,3.8f,-6), new(-3,3.3f,-30), new(-11,2.1f,-25),
            new(10,2.25f,5), new(-5,1.45f,-34), new(-5,3,-33), new(-4,1.85f,-32)
        };
        static readonly Vector3[] Targets = {
            new(5,3.85f,9), new(16,2.5f,12), new(-5,1.8f,18), new(-17,2.5f,-13),
            new(15,2.3f,10), new(-7,.5f,-31), new(-9,5,-28), new(-6,1.05f,-30)
        };

        [MenuItem("DebtHunt/Art/Measure SceneForCodex 1080p")]
        public static void Run() => Review(true);

        [MenuItem("DebtHunt/Art/Capture SceneForCodex review")]
        public static void Capture() => Review(false);

        static void Review(bool measure)
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath || scene.isDirty || EditorApplication.isPlayingOrWillChangePlaymode ||
                SceneManager.sceneCount != 1)
                throw new InvalidOperationException("Open only saved SceneForCodex in Edit Mode.");

            var camera = GameObject.Find("VisualPrototype_ReviewCamera").GetComponent<Camera>();
            var pos = camera.transform.position;
            var rot = camera.transform.rotation;
            var old = RenderTexture.active;
            var oldTarget = camera.targetTexture;
            int width = measure ? 1920 : 1280, height = width * 9 / 16;
            var rt = RenderTexture.GetTemporary(width, height, 24);
            var readback = new Texture2D(measure ? 1 : width, measure ? 1 : height, TextureFormat.RGB24, false);
            var area = new Rect(0, 0, readback.width, readback.height);
            int count = 0;
            void Count(ScriptableRenderContext context, Camera cam)
            {
                if (cam == camera && cam.targetTexture == rt) count++;
            }
            RenderPipelineManager.endCameraRendering += Count;
            try
            {
                camera.targetTexture = rt;
                camera.aspect = 16f/9;
                var report = $"{SystemInfo.graphicsDeviceName} {QualitySettings.names[QualitySettings.GetQualityLevel()]} {width}x{height} RAM={SystemInfo.systemMemorySize} MB";
                if (!measure) System.IO.Directory.CreateDirectory("Docs/Art/Captures");
                for (int i = 0; i < (measure ? 4 : Eyes.Length); i++)
                {
                    camera.transform.position = Eyes[i];
                    camera.transform.LookAt(Targets[i]);
                    var times = new double[45];
                    var clock = new System.Diagnostics.Stopwatch();
                    for (int j = measure ? -5 : 0; j < (measure ? times.Length : 1); j++)
                    {
                        clock.Restart();
                        camera.Render();
                        RenderTexture.active = rt;
                        // Force completion. This includes CPU submission, GPU work and the readback stall.
                        readback.ReadPixels(area, 0, 0, false);
                        clock.Stop();
                        if (j >= 0) times[j] = clock.Elapsed.TotalMilliseconds;
                    }
                    if (measure)
                    {
                        Array.Sort(times);
                        report += FormattableString.Invariant($" view{i} mean={times.Average():F2} median={times[22]:F2} p95={times[42]:F2} ms");
                    }
                    else
                    {
                        string file = i < 6 ? $"after-{i}" : $"detail-{i-6}";
                        System.IO.File.WriteAllBytes($"Docs/Art/Captures/{file}.jpg", readback.EncodeToJPG(94));
                    }
                }
                report += $" completed={count}";
                SessionState.SetString("DebtHunt.BorealTest.report",report);
                Debug.Log(report);
            }
            finally
            {
                RenderPipelineManager.endCameraRendering -= Count;
                camera.transform.SetPositionAndRotation(pos, rot);
                camera.targetTexture = oldTarget;
                camera.ResetAspect();
                RenderTexture.active = old;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.DestroyImmediate(readback);
            }
        }
    }
}
