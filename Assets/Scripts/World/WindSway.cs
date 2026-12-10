using UnityEngine;

/// <summary>
/// Lightweight procedural wind sway for trees and berry bushes.
/// Uses world-position phase offset so neighboring foliage sways organically out of sync.
/// </summary>
public class WindSway : MonoBehaviour
{
    [SerializeField] private float swayAngleDegrees = 2.6f;
    [SerializeField] private float swaySpeed = 1.25f;
    [SerializeField] private float gustStrength = 0.45f;
    [SerializeField] private float nightWindMultiplier = 1.35f;

    private Quaternion baseLocalRotation;
    private float phaseOffset;
    private Vector3 swayAxis;

    private void Awake()
    {
        baseLocalRotation = transform.localRotation;
        Vector3 pos = transform.position;
        phaseOffset = pos.x * 0.37f + pos.z * 0.53f;
        swayAxis = new Vector3(0.82f, 0f, 0.57f).normalized;
    }

    private void Update()
    {
        float time = Time.time * swaySpeed + phaseOffset;
        float nightBoost = (DayNightCycle.Active != null && DayNightCycle.Active.IsNight) ? nightWindMultiplier : 1f;

        float primary = Mathf.Sin(time);
        float gust = Mathf.Sin(time * 2.17f + 0.8f) * gustStrength;
        float angleX = (primary + gust) * swayAngleDegrees * nightBoost;
        float angleZ = Mathf.Cos(time * 0.83f + phaseOffset * 0.5f) * (swayAngleDegrees * 0.65f) * nightBoost;

        Quaternion windDelta = Quaternion.Euler(angleX * swayAxis.x, 0f, angleZ * swayAxis.z);
        transform.localRotation = baseLocalRotation * windDelta;
    }
}
