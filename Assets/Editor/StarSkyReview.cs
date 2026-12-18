using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

// Use a graphics-enabled editor with -batchmode -executeMethod StarSkyReview.Run
// and -skyReviewLabel before or after. The entry point exits when the captures finish.
public static class StarSkyReview
{
    const string Pending = "Skyborne.StarSkyReview";

    static double deadline;

    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Skyborne.unity");
        SessionState.SetBool(Pending, true);
        Register();
        EditorApplication.EnterPlaymode();
    }

    [InitializeOnLoadMethod]
    static void Register()
    {
        if (!SessionState.GetBool(Pending, false)) return;
        deadline = EditorApplication.timeSinceStartup + 60;
        EditorApplication.update -= Review;
        EditorApplication.update += Review;
    }

    static void Review()
    {
        if (EditorApplication.timeSinceStartup > deadline)
        {
            SessionState.EraseBool(Pending);
            EditorApplication.update -= Review;
            Debug.LogError("Star sky review timed out waiting for the game sky.");
            EditorApplication.Exit(1);
            return;
        }
        if (!EditorApplication.isPlaying) return;
        var ride = Object.FindAnyObjectByType<SkyborneRide>();
        if (!ride || ride.ArrivalStage == null) return;
        EditorApplication.update -= Review;
        SessionState.EraseBool(Pending);
        try
        {
            string[] args = Environment.GetCommandLineArgs();
            int idx = Array.IndexOf(args, "-skyReviewLabel");
            string label = idx >= 0 && idx + 1 < args.Length ? args[idx+1] : "after";
            if (label != "before" && label != "after") throw new ArgumentException("Use before or after as -skyReviewLabel.");
            string path = Path.Combine("Builds/QA/StarSky", label);
            Directory.CreateDirectory(path);

            var camera = new GameObject("Fixed sky review camera").AddComponent<Camera>();
            camera.CopyFrom(Camera.main);
            camera.enabled = false;
            camera.stereoTargetEye = StereoTargetEyeMask.None;
            camera.transform.position = FlightLandscape.PerchEye;
            var landscape = Object.FindAnyObjectByType<FlightLandscape>();
            if (!landscape || !RenderSettings.skybox || !RenderSettings.skybox.shader.isSupported)
                throw new InvalidOperationException("The game sky did not initialize.");
            int sceneLayers = camera.cullingMask;
            foreach (var time in new[] { ("midnight", .75f), ("late-dusk", .55f), ("morning", .125f) })
            {
                // Exercise the same palette and lighting setter as the in-game time controls.
                landscape.SendMessage("SetDayFraction", time.Item2, SendMessageOptions.RequireReceiver);
                camera.cullingMask = sceneLayers;
                Capture(camera, path, time.Item1 + "-valley", 10, 14, 69);
                camera.cullingMask = 0;
                Capture(camera, path, time.Item1 + "-sky", 145, 29, 64);
            }
            landscape.SendMessage("SetDayFraction", .75f);
            Capture(camera, path, "midnight-zenith", 0, 90, 57);
            Capture(camera, path, "midnight-diagonal", 135, 35.2644f, 57);

            // Flipping between these two captures stresses a cube edge at a small head turn.
            Capture(camera, path, "midnight-seam-left", 134.9f, 19, 57);
            Capture(camera, path, "midnight-seam-right", 135.1f, 19, 57);
            Debug.Log("Star sky review | Rendered " + path);
            EditorApplication.Exit(0);
        }
        catch (Exception e)
        {
            Debug.LogError("Star sky review | " + e);
            EditorApplication.Exit(1);
        }
    }

    static void Capture(Camera camera, string path, string name, float yaw, float elevation, float fov)
    {
        const int width = 1500, height = 1000;
        var target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
        var saved = RenderTexture.active;
        var pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
        try
        {
            camera.fieldOfView = fov;
            camera.aspect = width / (float)height;
            camera.transform.rotation = Quaternion.Euler(-elevation, yaw, 0);
            camera.targetTexture = target;
            camera.Render();
            RenderTexture.active = target;
            pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            pixels.Apply();
            File.WriteAllBytes(Path.Combine(path, name + ".png"), pixels.EncodeToPNG());
        }
        finally
        {
            camera.targetTexture = null;
            RenderTexture.active = saved;
            RenderTexture.ReleaseTemporary(target);
            Object.DestroyImmediate(pixels);
        }
    }
}
