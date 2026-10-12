using System.Collections.Generic;
using UnityEngine;

/// <summary>Local display and master audio preferences shared by every scene.</summary>
public static class GameSettings
{
    private const string Prefix = "Colossus.Settings.";

    public struct Values
    {
        public int width;
        public int height;
        public FullScreenMode mode;
        public float volume;
        public bool muted;
    }

    public static Values Saved { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Initialize()
    {
        Values defaults = CaptureDisplay();
        defaults.volume = 1f;
        Values loaded = defaults;
        loaded.width = PlayerPrefs.GetInt(Prefix + "Width", defaults.width);
        loaded.height = PlayerPrefs.GetInt(Prefix + "Height", defaults.height);
        loaded.mode = (FullScreenMode)PlayerPrefs.GetInt(Prefix + "Mode", (int)defaults.mode);
        loaded.volume = PlayerPrefs.GetFloat(Prefix + "Volume", 1f);
        loaded.muted = PlayerPrefs.GetInt(Prefix + "Muted", 0) == 1;
        if (!GetResolutions().Contains(new Vector2Int(loaded.width, loaded.height)))
        {
            loaded.width = defaults.width;
            loaded.height = defaults.height;
        }
        loaded.mode = NormalizeMode(loaded.mode);
        loaded.volume = NormalizeVolume(loaded.volume);
        Saved = loaded;
        ApplyAudio(loaded);
        if (PlayerPrefs.HasKey(Prefix + "Width"))
            ApplyDisplay(loaded);
    }

    public static Values CaptureDisplay()
    {
        return new Values { width = Screen.width, height = Screen.height,
            mode = NormalizeMode(Screen.fullScreenMode), volume = Saved.volume, muted = Saved.muted };
    }

    public static List<Vector2Int> GetResolutions()
    {
        var sizes = new List<Vector2Int>();
        foreach (Resolution resolution in Screen.resolutions)
            AddResolution(sizes, resolution.width, resolution.height);
        int desktopWidth = Screen.currentResolution.width;
        int desktopHeight = Screen.currentResolution.height;
        foreach (Vector2Int size in new[] { new Vector2Int(1280, 720), new Vector2Int(1600, 900), new Vector2Int(1920, 1080) })
            if (size.x <= desktopWidth && size.y <= desktopHeight)
                AddResolution(sizes, size.x, size.y);
        AddResolution(sizes, desktopWidth, desktopHeight);
        AddResolution(sizes, Screen.width, Screen.height);
        if (sizes.Count == 0)
            sizes.Add(new Vector2Int(1280, 720));
        sizes.Sort((a, b) => a.x == b.x ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
        return sizes;
    }

    private static void AddResolution(List<Vector2Int> sizes, int width, int height)
    {
        var size = new Vector2Int(width, height);
        if (width > 0 && height > 0 && !sizes.Contains(size))
            sizes.Add(size);
    }

    public static void ApplyAudio(Values values)
    {
        AudioListener.volume = values.muted ? 0f : NormalizeVolume(values.volume);
    }

    public static void ApplyDisplay(Values values)
    {
        if (values.width > 0 && values.height > 0)
            Screen.SetResolution(values.width, values.height, NormalizeMode(values.mode));
    }

    public static void Save(Values values)
    {
        values.volume = NormalizeVolume(values.volume);
        values.mode = NormalizeMode(values.mode);
        Saved = values;
        PlayerPrefs.SetInt(Prefix + "Width", values.width);
        PlayerPrefs.SetInt(Prefix + "Height", values.height);
        PlayerPrefs.SetInt(Prefix + "Mode", (int)values.mode);
        PlayerPrefs.SetFloat(Prefix + "Volume", values.volume);
        PlayerPrefs.SetInt(Prefix + "Muted", values.muted ? 1 : 0);
        PlayerPrefs.Save();
        ApplyAudio(values);
    }

    private static float NormalizeVolume(float value) => float.IsNaN(value) ? 1f : Mathf.Clamp01(value);

    private static FullScreenMode NormalizeMode(FullScreenMode mode)
    {
        return mode == FullScreenMode.ExclusiveFullScreen || mode == FullScreenMode.FullScreenWindow
            ? mode : FullScreenMode.Windowed;
    }
}
