using System;
using UnityEngine;

/// <summary>
/// Central noise event bus for Debt Hunt.
/// Emits sound events (position, radius, sourceTag) listened to by HUD and Werewolf AI.
/// </summary>
public static class NoiseSystem
{
    public static event Action<Vector3, float, string> OnNoiseEmitted;

    public static Vector3 LastNoisePosition { get; private set; }
    public static float LastNoiseRadius { get; private set; }
    public static string LastNoiseSource { get; private set; } = string.Empty;
    public static float LastNoiseTime { get; private set; } = -999f;

    public static bool LogAllNoiseEvents { get; set; } = false;

    public static void EmitNoise(Vector3 position, float radius, string sourceTag)
    {
        if (radius <= 0.01f)
            return;

        LastNoisePosition = position;
        LastNoiseRadius = radius;
        LastNoiseSource = string.IsNullOrEmpty(sourceTag) ? "Unknown" : sourceTag;
        LastNoiseTime = Time.time;

        if (LogAllNoiseEvents)
            Debug.Log($"[NoiseSystem] Шум '{LastNoiseSource}' у {position} (радіус {radius:F1} м).");

        OnNoiseEmitted?.Invoke(position, radius, LastNoiseSource);
    }

    /// <summary>
    /// Returns the recent peak noise radius decaying linearly over decaySeconds for HUD feedback.
    /// </summary>
    public static float GetRecentNoiseRadius(float decaySeconds = 1.1f)
    {
        if (decaySeconds <= 0.01f)
            return 0f;

        float elapsed = Time.time - LastNoiseTime;
        if (elapsed < 0f || elapsed >= decaySeconds)
            return 0f;

        float factor = 1f - (elapsed / decaySeconds);
        return LastNoiseRadius * factor;
    }

    public static void Reset()
    {
        LastNoisePosition = Vector3.zero;
        LastNoiseRadius = 0f;
        LastNoiseSource = string.Empty;
        LastNoiseTime = -999f;
    }
}
