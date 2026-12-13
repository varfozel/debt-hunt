using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Warm amber window glass (#FF9B3D) that reacts to BaseGenerator power and low-fuel flickering.
/// </summary>
public class PoweredWindow : MonoBehaviour
{
    public static readonly List<PoweredWindow> AllWindows = new List<PoweredWindow>();

    [SerializeField] private Renderer targetRenderer;
    [SerializeField] private Material litMaterial;
    [SerializeField] private Material dimEmberMaterial;
    [SerializeField] private Material unlitMaterial;
    [SerializeField] private Light optionalWindowLight;
    [SerializeField] private bool keepDimEmberWhenUnpowered = false;
    [SerializeField] private float fullLightIntensity = 4.2f;
    [SerializeField] private float unpoweredEmberMultiplier = 0.48f;

    private void Awake()
    {
        if (targetRenderer == null)
            targetRenderer = GetComponent<Renderer>();

        if (optionalWindowLight != null && optionalWindowLight.intensity > 0.1f && fullLightIntensity <= 0.01f)
            fullLightIntensity = optionalWindowLight.intensity;
    }

    private void OnEnable()
    {
        if (!AllWindows.Contains(this))
            AllWindows.Add(this);

        if (BaseGenerator.ActiveGenerator != null)
            ApplyState(BaseGenerator.ActiveGenerator.IsRunning, dimmedFlicker: false);
    }

    private void OnDisable()
    {
        AllWindows.Remove(this);
    }

    public void ApplyState(bool powered, bool dimmedFlicker)
    {
        if (targetRenderer == null)
            targetRenderer = GetComponent<Renderer>();

        if (targetRenderer != null)
        {
            if (powered && !dimmedFlicker && litMaterial != null)
                targetRenderer.sharedMaterial = litMaterial;
            else if ((powered && dimmedFlicker || (!powered && keepDimEmberWhenUnpowered)) && dimEmberMaterial != null)
                targetRenderer.sharedMaterial = dimEmberMaterial;
            else if (unlitMaterial != null)
                targetRenderer.sharedMaterial = unlitMaterial;
        }

        if (optionalWindowLight != null)
        {
            if (powered)
            {
                optionalWindowLight.enabled = true;
                optionalWindowLight.intensity = dimmedFlicker ? fullLightIntensity * 0.22f : fullLightIntensity;
            }
            else if (keepDimEmberWhenUnpowered)
            {
                optionalWindowLight.enabled = true;
                optionalWindowLight.intensity = fullLightIntensity * unpoweredEmberMultiplier;
            }
            else
            {
                optionalWindowLight.enabled = false;
            }
        }
    }

    public static void SetAllPowered(bool powered, bool dimmedFlicker = false)
    {
        for (int i = 0; i < AllWindows.Count; i++)
        {
            if (AllWindows[i] != null)
                AllWindows[i].ApplyState(powered, dimmedFlicker);
        }
    }
}
