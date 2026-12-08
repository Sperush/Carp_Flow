using System.Collections;
using CarpFlow.Localization;
using UnityEngine;
using TMPro;

public class LoadingDotEffect : MonoBehaviour
{
    public TextMeshProUGUI textComponent;
    public string baseText = "Loading";
    public float speed = 0.3f;

    private Coroutine loadingCoroutine;

    private void OnEnable()
    {
        if (textComponent == null) textComponent = GetComponent<TextMeshProUGUI>();
        LocalizationManager.OnLanguageChanged += OnLanguageChanged;
        ApplyBaseFont();
        loadingCoroutine = StartCoroutine(AnimateText());
    }

    private void OnDisable()
    {
        LocalizationManager.OnLanguageChanged -= OnLanguageChanged;
        if (loadingCoroutine != null)
        {
            StopCoroutine(loadingCoroutine);
        }
    }

    private void OnLanguageChanged(string _) => ApplyBaseFont();

    private void ApplyBaseFont()
    {
        if (textComponent != null) LocalizationManager.Instance?.ApplyFontAndMaterial(textComponent);
    }

    private IEnumerator AnimateText()
    {
        int dotCount = 0;
        while (true)
        {
            var mgr = LocalizationManager.Instance;
            string prefix = mgr != null && string.Equals(baseText, "Loading", System.StringComparison.OrdinalIgnoreCase)
                ? mgr.GetWithFallback("ui.loading.base", baseText)
                : baseText;
            if (textComponent != null) textComponent.text = prefix + new string('.', dotCount);
            dotCount = (dotCount + 1) % 4;
            yield return new WaitForSeconds(speed);
        }
    }
}