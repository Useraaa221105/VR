#if UNITY_EDITOR
using System;
using System.Globalization;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
namespace Podz.EditorLab
{
    // Camera-only image sequence, encoded after Play so no external process affects gameplay.
    internal sealed class VrLabCameraRecording : IDisposable
    {
        public const int FramesPerSecond = 12;
        const int Width = 640, Height = 360, MaxFrames = FramesPerSecond * 60 * 15;
        readonly string folder;
        readonly int stride;
        Texture2D pixels;
        RenderTexture target;
        StreamWriter timing;
        int nextGameFrame, written;
        public int FramesWritten => written;

        public VrLabCameraRecording(string runDirectory, int simulationFps)
        {
            if (simulationFps < FramesPerSecond || simulationFps % FramesPerSecond != 0)
                throw new ArgumentOutOfRangeException(nameof(simulationFps));
            stride = simulationFps / FramesPerSecond;
            folder = Path.Combine(runDirectory, "camera-video");
            Directory.CreateDirectory(folder);
            timing = new StreamWriter(Path.Combine(folder, "frame-times.csv"), false);
            timing.WriteLine("video_frame,game_frame,simulated_seconds,input_sample");
        }

        public void Sample(Camera camera, int gameFrame, int inputSample)
        {
            if (camera == null || gameFrame < nextGameFrame || written >= MaxFrames) return;
            nextGameFrame = gameFrame + stride;
            if (target == null)
            {
                target = RenderTexture.GetTemporary(Width, Height, 24, RenderTextureFormat.ARGB32);
                pixels = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            }
            var prev = RenderTexture.active;
            try
            {
                var request = new UniversalRenderPipeline.SingleCameraRequest { destination = target };
                if (!RenderPipeline.SupportsRenderRequest(camera, request))
                    throw new InvalidOperationException("The game camera does not support a URP render request.");
                RenderPipeline.SubmitRenderRequest(camera, request);
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, Width, Height), 0, 0, false);
                pixels.Apply(false);
                var index = (written + 1).ToString("D6", CultureInfo.InvariantCulture);
                File.WriteAllBytes(Path.Combine(folder, "frame-" + index + ".jpg"), pixels.EncodeToJPG(80));
                written++;
                timing.WriteLine(FormattableString.Invariant($"{written},{gameFrame},{Time.timeAsDouble:F6},{inputSample}"));
                if (written % FramesPerSecond == 0) timing.Flush();
            }
            finally { RenderTexture.active = prev; }
        }

        public void Dispose()
        {
            try { timing?.Dispose(); }
            finally
            {
                timing = null;
                if (target != null) RenderTexture.ReleaseTemporary(target);
                if (pixels != null) UnityEngine.Object.DestroyImmediate(pixels);
                target = null;
                pixels = null;
            }
        }
    }
}
#endif
