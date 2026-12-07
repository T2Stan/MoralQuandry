using UnityEngine;

/// <summary>
/// How long to wait for a button sound to finish before acting on the click.
///
/// In WebGL builds, audio is decoded by the browser in the background, and asking for the length of a
/// clip that has not finished loading returns an unusable value. Waiting on that value made buttons
/// appear to do nothing, so fall back to a short fixed delay and never wait longer than a couple of seconds.
/// </summary>
public static class SoundDelay
{
    private const float Fallback = 0.3f;
    private const float Max = 2f;

    public static float For(AudioSource source)
    {
        if (source == null || source.clip == null || source.clip.loadState != AudioDataLoadState.Loaded)
        {
            return Fallback;
        }

        float length = source.clip.length;
        if (float.IsNaN(length) || float.IsInfinity(length) || length <= 0f)
        {
            return Fallback;
        }

        return Mathf.Min(length, Max);
    }
}
