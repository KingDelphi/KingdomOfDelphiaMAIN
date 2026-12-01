using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Reflection;
using System.Collections.Generic;



public class DeathAnimationController : MonoBehaviour
{
    private Animator animator;
    private bool isDead = false; // Evitar múltiples activaciones
    private int stateBeforeDeath;
    private Component characterComponent; // componente "Character" (cara y expresiones)
    private string faceBeforeDeath;
    private CinemachineZoomController camController;

    [Header("🎭 UI Death Panel")]
    public DeathUIManager deathUIManager;
    [SerializeField] private TextMeshProUGUI deathText; // 🔥 Compatible con TextMeshPro

    [Header("🔊 Audio")]
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip clashSound;
    [SerializeField] private AudioClip fadeSound;
    [SerializeField] private AudioClip ghostWhisper;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        if (animator == null)
        {
            Debug.LogError("Animator no encontrado en el GameObject.");
        }

        camController = FindObjectOfType<CinemachineZoomController>();
        if (camController == null)
        {
            Debug.LogError("CinemachineZoomController no encontrado en la escena.");
        }

    
        deathUIManager = FindObjectOfType<DeathUIManager>();
        if (deathUIManager == null)
        {
            Debug.LogError("❌ DeathUIManager no encontrado en la escena.");
        }

        // Encuentra el TextMeshPro dentro del DeathUIManager
        if (deathUIManager != null)
        {
            deathText = deathUIManager.GetComponentInChildren<TextMeshProUGUI>();
            if (deathText == null)
            {
                Debug.LogError("❌ No se encontró TextMeshProUGUI en DeathUIManager.");
            }
        }
    }

    public void PlayDeathAnimation()
    {
        if (animator == null || isDead) return; // Evita que se active más de una vez
        isDead = true;

        stateBeforeDeath = animator.GetInteger("State");
        RememberFace();
        // La cámara puede ser distinta en cada mapa: se busca en el momento de morir
        if (camController == null) camController = FindObjectOfType<CinemachineZoomController>();

        Debug.Log("[INICIO] Activando DeathBack...");

        // 🎵 Reproducir sonido de impacto antes de empezar
        if (audioSource != null && clashSound != null)
        {
            audioSource.PlayOneShot(clashSound);
        }

        // 📸 Zoom rápido a la muerte
        if (camController != null)
        {
            camController.ZoomToTarget(transform);
        }

        // ❄️ Pausar antes de iniciar la animación
        StartCoroutine(WaitBeforeDeathAnimation());
    }

    private IEnumerator WaitBeforeDeathAnimation()
    {
        yield return new WaitForSeconds(0.5f); // 🕒 Breve pausa antes de animación

        // 🔥 Activar animación de DeathBack
        animator.SetInteger("State", 6);

        //🕒 Esperar y forzar transición a DeathFront con la duración correcta
        StartCoroutine(TransitionToDeathFront());
    }

    private IEnumerator TransitionToDeathFront()
{
    if (animator == null) yield break;

    yield return new WaitForSeconds(2f); // ⏳ Esperar la animación DeathBack

    Debug.Log("[TRANSICIÓN] Pasando a DeathFront...");
    animator.SetInteger("State", 7);

    PlaySound(ghostWhisper);

    yield return new WaitForSeconds(1.5f); // ⏳ Esperar antes de mostrar UI

    PlaySound(fadeSound);

    Debug.Log("[UI] Mostrando la pantalla de muerte...");

    // El personaje decide qué pantalla mostrar según las reglas del servidor
    Player player = GetComponentInParent<Player>();
    if (player != null)
    {
        player.ShowDeathOptions();
    }
    else
    {
        Debug.LogError("❌ No se encontró Player en el personaje.");
    }
}

    private void PlaySound(AudioClip clip)
    {
        if (audioSource != null && clip != null) audioSource.PlayOneShot(clip);
    }

    /// <summary>Vuelve a poner de pie al personaje y permite una nueva muerte.</summary>
    public void ResetDeath()
    {
        StopAllCoroutines();
        if (!isDead) return;
        isDead = false;

        if (animator != null && animator.isActiveAndEnabled)
        {
            animator.Rebind();
            animator.Update(0f);
            animator.SetInteger("State", stateBeforeDeath);
        }

        RestoreFace();
        StartCoroutine(RestoreFaceNextFrame()); // por si la animación la vuelve a cambiar
    }

    private IEnumerator RestoreFaceNextFrame()
    {
        yield return null;
        RestoreFace();
    }

    // La cara "muerta" la pone el componente Character (propiedad Expression). Se guarda y se restaura.
    private void RememberFace()
    {
        characterComponent = null;
        Player owner = GetComponentInParent<Player>();
        Transform root = owner != null ? owner.transform : transform.root;

        foreach (Component c in root.GetComponentsInChildren<Component>(true))
        {
            if (c != null && c.GetType().Name == "Character") { characterComponent = c; break; }
        }

        faceBeforeDeath = characterComponent != null ? ReadFace() : null;
        if (string.IsNullOrEmpty(faceBeforeDeath)) faceBeforeDeath = "Default";
        Debug.Log($"CARA: guardada '{faceBeforeDeath}' | componente Character: {(characterComponent != null)}");
    }

    private string ReadFace()
    {
        System.Type type = characterComponent.GetType();
        const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance;

        PropertyInfo prop = type.GetProperty("Expression", flags);
        if (prop != null && prop.CanRead) return prop.GetValue(characterComponent, null) as string;

        FieldInfo field = type.GetField("Expression", flags);
        return field != null ? field.GetValue(characterComponent) as string : null;
    }

    private void RestoreFace()
    {
        if (characterComponent == null) return;

        System.Type type = characterComponent.GetType();
        const BindingFlags flags = BindingFlags.Public | BindingFlags.Instance;

        MethodInfo method = type.GetMethod("SetExpression", flags, null, new[] { typeof(string) }, null);
        if (method != null) { method.Invoke(characterComponent, new object[] { faceBeforeDeath }); return; }

        PropertyInfo prop = type.GetProperty("Expression", flags);
        if (prop != null && prop.CanWrite) { prop.SetValue(characterComponent, faceBeforeDeath, null); return; }

        FieldInfo field = type.GetField("Expression", flags);
        if (field != null) { field.SetValue(characterComponent, faceBeforeDeath); return; }

        Debug.LogWarning("CARA: no encontré cómo cambiar la expresión del componente Character.");
    }

    private IEnumerator ScaleDeathText()
    {
        if (deathText == null) yield break;

        float duration = 1.5f; // ⏳ Duración de la animación
        float elapsedTime = 0f;
        Vector3 startScale = Vector3.zero;
        Vector3 endScale = Vector3.one;

        while (elapsedTime < duration)
        {
            deathText.transform.localScale = Vector3.Lerp(startScale, endScale, elapsedTime / duration);
            elapsedTime += Time.deltaTime;
            yield return null;
        }

        deathText.transform.localScale = endScale; // Asegurar tamaño final
    }

    
}
