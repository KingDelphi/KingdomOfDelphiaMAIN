using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;

public class DeathUIManager : MonoBehaviour
{
    public static DeathUIManager Instance { get; private set; }

    [SerializeField] private GameObject deathScreen;
    [SerializeField] private TextMeshProUGUI deathMessage;
    [SerializeField] private Button closeButton;
    [SerializeField] private Transform resurrectionOptionsParent;
    [SerializeField] private GameObject resurrectionOptionPrefab;

    private CanvasGroup canvasGroup;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
            return;
        }

        // Buscar CanvasGroup en deathScreen para manejar opacidad
        canvasGroup = deathScreen.GetComponent<CanvasGroup>();
        if (canvasGroup == null)
        {
            canvasGroup = deathScreen.AddComponent<CanvasGroup>();
        }

        deathScreen.SetActive(false);
        canvasGroup.alpha = 0f; // Comienza invisible

        if (closeButton != null)
        {
            closeButton.onClick.AddListener(HideDeathScreen);
        }
    }

    /// <summary>Muerte normal: un solo botón para reaparecer.</summary>
    public void ShowNormalDeath(string message, string buttonLabel, Action onRespawn)
    {
        ShowWithButton(message, buttonLabel, onRespawn);
    }

    /// <summary>Permadeath: un solo botón para elegir otro héroe.</summary>
    public void ShowPermaDeath(string message, string buttonLabel, Action onChoose)
    {
        ShowWithButton(message, buttonLabel, onChoose);
    }

    /// <summary>Ya no queda ningún héroe vivo: solo el mensaje, sin botones.</summary>
    public void ShowGameOver(string message)
    {
        if (deathScreen == null) return;

        Open();
        StartCoroutine(AnimateDeathMessage(message));
    }

    private void ShowWithButton(string message, string buttonLabel, Action onClick)
    {
        if (deathScreen == null) return;

        Open();

        GameObject buttonObj = Instantiate(resurrectionOptionPrefab, resurrectionOptionsParent);
        buttonObj.SetActive(true);
        Button button = buttonObj.GetComponent<Button>();
        TextMeshProUGUI buttonText = buttonObj.GetComponentInChildren<TextMeshProUGUI>(true);
        if (buttonText != null) buttonText.text = buttonLabel;
        button.onClick.AddListener(() => onClick?.Invoke());

        StartCoroutine(AnimateDeathMessage(message));
    }

    private void Open()
    {
        Debug.Log("Mostrando la pantalla de muerte...");
        StopAllCoroutines();
        deathScreen.SetActive(true);
        canvasGroup.alpha = 0f; // Reinicia opacidad

        // El botón viejo solo cerraba la pantalla y dejaba al jugador atorado: ya no se usa
        if (closeButton != null) closeButton.gameObject.SetActive(false);

        // 🔥 Limpiar opciones previas SIN destruir el botón que sirve de plantilla
        foreach (Transform child in resurrectionOptionsParent)
        {
            child.gameObject.SetActive(false);
            if (child.gameObject != resurrectionOptionPrefab) Destroy(child.gameObject);
        }
    }

    private IEnumerator AnimateDeathMessage(string message)
    {
        deathMessage.text = message;
        deathMessage.transform.localScale = Vector3.zero;

        float fadeDuration = 1.5f;
        float scaleDuration = 1.5f;
        float elapsedTime = 0f;

        // 🔥 Fade-in y escalado simultáneamente
        while (elapsedTime < fadeDuration)
        {
            canvasGroup.alpha = Mathf.Lerp(0f, 1f, elapsedTime / fadeDuration);
            deathMessage.transform.localScale = Vector3.Lerp(Vector3.zero, Vector3.one, elapsedTime / scaleDuration);
            elapsedTime += Time.deltaTime;
            yield return null;
        }

        canvasGroup.alpha = 1f;
        deathMessage.transform.localScale = Vector3.one;
    }

    public void HideDeathScreen()
    {
        if (deathScreen != null)
        {
            deathScreen.SetActive(false);
        }
    }
}
