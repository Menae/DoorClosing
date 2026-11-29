#if UNITY_EDITOR
using System;
using System.IO;
using UnityEngine;

namespace GraduationProject.Tests
{
    internal static class TestDiagnosticCapture
    {
        internal static async Awaitable TryCapture(string filename)
        {
            Texture2D screenshot = null;
            try
            {
                string directory = Path.Combine(Application.dataPath, "..", "artifacts", "captures", "test-diagnostics");
                Directory.CreateDirectory(directory);

                // The test does not wait for rendering if the Game View stops rendering.
                int requestedFrame = Time.frameCount;
                await Awaitable.EndOfFrameAsync(Application.exitCancellationToken);
                if (Time.frameCount != requestedFrame) return;

                screenshot = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(directory, filename), screenshot.EncodeToPNG());
            }
            catch (OperationCanceledException)
            {
                // Play Mode ended before the frame was drawn.
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"Could not save test diagnostic {filename}: {exception.Message}");
            }
            finally
            {
                if (screenshot != null) UnityEngine.Object.Destroy(screenshot);
            }
        }
    }
}
#endif
