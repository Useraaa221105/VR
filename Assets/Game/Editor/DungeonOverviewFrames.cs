using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Podz.EditorTools
{
    // Evidence only: render the saved authoring scenes in Edit Mode.
    // The temporary preview Camera, RT and Texture never enter any scene asset.
    internal static class DungeonOverviewFrames
    {
        public static string CaptureForAudit()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Снимки обзора только в Edit Mode.");
            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null)
                throw new InvalidOperationException("Нужен Unity Editor с графическим устройством; -nographics не подходит.");
            var output = Path.GetFullPath(Path.Combine(Application.dataPath,
                "../../Backups/TechnicalAudit-20261214/FollowupQA/Overview"));
            Directory.CreateDirectory(output);
            var previous = SceneManager.GetActiveScene();
            var receipts = new List<string>();
            for (int floor = 1; floor <= 4; floor++)
            {
                var path = $"{DungeonOverviewScenes.Folder}/Floor_{floor:00}_Overview.unity";
                var scene = SceneManager.GetSceneByPath(path);
                bool opened = !scene.IsValid() || !scene.isLoaded;
                if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                var src = scene.GetRootGameObjects().Single(r => r.name == "Обзорная камера").GetComponent<Camera>();
                var root = scene.GetRootGameObjects().Single(r => r.name.StartsWith("Подземелье", StringComparison.Ordinal));
                var probe = new GameObject("Temporary audit camera") { hideFlags = HideFlags.HideAndDontSave };
                try
                {
                    SceneManager.SetActiveScene(scene);
                    SceneManager.MoveGameObjectToScene(probe, scene);
                    var cam = probe.AddComponent<Camera>();
                    cam.CopyFrom(src);
                    cam.enabled = false;
                    FramePlan(cam, root, floor);
                    receipts.Add(Render(cam, Path.Combine(output, $"F{floor:00}-Plan.png")));
                    cam.farClipPlane = src.farClipPlane;
                    FrameInterior(cam, root, floor);
                    receipts.Add(Render(cam, Path.Combine(output, $"F{floor:00}-Interior.png")));
                }
                finally
                {
                    Object.DestroyImmediate(probe);
                    if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
                    if (opened) EditorSceneManager.CloseScene(scene, true);
                }
            }
            return "[DungeonOverview] Edit Mode camera renders on " + SystemInfo.graphicsDeviceName + ": " + string.Join("; ", receipts);
        }

        static void FramePlan(Camera cam, GameObject root, int floor)
        {
            var footprint = DungeonOverviewScenes.PlanBounds(root, floor);
            const float altitude = 40f;
            cam.transform.SetPositionAndRotation(footprint.center + Vector3.up * altitude,
                Quaternion.LookRotation(Vector3.down, Vector3.forward));
            cam.orthographic = true;
            cam.orthographicSize = Mathf.Max(footprint.extents.x * 9f / 16f + 4f, footprint.extents.z + 4f);
            cam.nearClipPlane = altitude - (floor == 4 ? 3.25f : 2.8f);
            cam.farClipPlane = altitude + (floor == 1 ? 14f : 9f);
        }

        static void FrameInterior(Camera cam, GameObject floorRoot, int floor)
        {
            var shells = floorRoot.transform.Find("03 · Игровые блоки и точки появления");
            var rooms = shells.Cast<Transform>().Where(t => !t.name.StartsWith("Проход", StringComparison.Ordinal)).ToArray();
            var at = floor switch
            {
                1 => rooms[1].position + new Vector3(1.7f, 1.9f, -3.4f),
                2 => rooms[6].position + new Vector3(-1.9f, 1.9f, -3.4f),
                3 => rooms.Single(r => r.name.Contains("Рыцарский зал")).position + new Vector3(0, 1.9f, -3.15f),
                _ => shells.GetComponentInChildren<DragonArenaLayout>().Entrance.position + Vector3.up * 1.9f
            };
            var direction = floor switch
            {
                1 => new Vector3(-.33f, -.06f, 1),
                2 => new Vector3(.31f, .03f, 1),
                3 => new Vector3(.08f, .10f, 1),
                _ => new Vector3(0, .03f, 1)
            };
            cam.transform.SetPositionAndRotation(at, Quaternion.LookRotation(direction, Vector3.up));
            cam.orthographic = false;
            cam.nearClipPlane = .08f;
            cam.fieldOfView = 65f;
        }

        static string Render(Camera camera, string path)
        {
            const int width = 1280, height = 720;
            var rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            var capture = new Texture2D(width, height, TextureFormat.RGB24, false);
            var prior = RenderTexture.active;
            camera.targetTexture = rt;
            try
            {
                var request = new RenderPipeline.StandardRequest { destination = rt };
                if (RenderPipeline.SupportsRenderRequest(camera, request))
                    RenderPipeline.SubmitRenderRequest(camera, request);
                else camera.Render();
                RenderTexture.active = rt;
                capture.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                capture.Apply(false, false);
                var pixels = capture.GetPixels32();
                int min = 765, max = 0;
                for (int i = 0; i < pixels.Length; i += 29)
                {
                    int sum = pixels[i].r + pixels[i].g + pixels[i].b;
                    min = Mathf.Min(min, sum);
                    max = Mathf.Max(max, sum);
                }
                if (max - min < 12) throw new IOException($"Пустой кадр редактирования: {path}; диапазон {min}..{max}");
                File.WriteAllBytes(path, capture.EncodeToPNG());
                return $"{Path.GetFileName(path)} {max - min} range at {camera.transform.position.ToString("F2")}";
            }
            finally
            {
                camera.targetTexture = null;
                RenderTexture.active = prior;
                RenderTexture.ReleaseTemporary(rt);
                Object.DestroyImmediate(capture);
            }
        }
    }
}
