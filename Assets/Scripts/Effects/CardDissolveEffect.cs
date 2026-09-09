using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Steuert den Dissolve/Verbrenn-Effekt (Shader "UI/CardDissolve") auf einer einzelnen Karten-Instanz.
/// Erzeugt automatisch eine eigene Material-Instanz fuer das Image, damit das Dissolven
/// nur diese eine Karte betrifft und nicht das geteilte Material-Asset veraendert.
/// </summary>
[RequireComponent(typeof(Image))]
public class CardDissolveEffect : MonoBehaviour
{
    private static readonly int DissolveValueId = Shader.PropertyToID("_DissolveValue");

    [SerializeField] private Image targetImage;
    [SerializeField] private float defaultDuration = 1f;

    private Material materialInstance;
    private Coroutine runningRoutine;

    private void Awake()
    {
        if (targetImage == null)
        {
            targetImage = GetComponent<Image>();
        }

        EnsureMaterialInstance();
    }

    private void EnsureMaterialInstance()
    {
        if (materialInstance != null || targetImage == null)
        {
            return;
        }

        // Eigene Instanz erzeugen, damit nicht alle Karten mit dem gleichen Material betroffen sind.
        materialInstance = new Material(targetImage.material);
        targetImage.material = materialInstance;
    }

    /// <summary>
    /// Setzt den Dissolve-Wert sofort (0 = sichtbar, 1 = komplett aufgeloest).
    /// </summary>
    public void SetDissolveValue(float value)
    {
        EnsureMaterialInstance();
        materialInstance.SetFloat(DissolveValueId, Mathf.Clamp01(value));
    }

    /// <summary>
    /// Animiert die Karte von aktuellem Zustand nach "komplett aufgeloest" (1) und ruft danach optional onComplete auf.
    /// </summary>
    public void Dissolve(float duration = -1f, Action onComplete = null)
    {
        AnimateTo(1f, duration, onComplete);
    }

    /// <summary>
    /// Animiert die Karte von aktuellem Zustand zurueck nach "komplett sichtbar" (0).
    /// </summary>
    public void Appear(float duration = -1f, Action onComplete = null)
    {
        AnimateTo(0f, duration, onComplete);
    }

    private void AnimateTo(float target, float duration, Action onComplete)
    {
        EnsureMaterialInstance();

        if (runningRoutine != null)
        {
            StopCoroutine(runningRoutine);
        }

        float useDuration = duration >= 0f ? duration : defaultDuration;
        runningRoutine = StartCoroutine(AnimateRoutine(target, useDuration, onComplete));
    }

    private IEnumerator AnimateRoutine(float target, float duration, Action onComplete)
    {
        float start = materialInstance.GetFloat(DissolveValueId);
        float elapsed = 0f;

        if (duration <= 0f)
        {
            materialInstance.SetFloat(DissolveValueId, target);
        }
        else
        {
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                materialInstance.SetFloat(DissolveValueId, Mathf.Lerp(start, target, t));
                yield return null;
            }

            materialInstance.SetFloat(DissolveValueId, target);
        }

        runningRoutine = null;
        onComplete?.Invoke();
    }

    private void OnDestroy()
    {
        if (materialInstance != null)
        {
            Destroy(materialInstance);
        }
    }
}
