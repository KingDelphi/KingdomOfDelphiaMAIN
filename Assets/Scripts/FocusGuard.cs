using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Se crea solo (no hay que ponerlo en ninguna escena). Cuando el juego pierde o recupera el foco
/// (por ejemplo, una notificacion del sistema), reinicia el estado del raton y del teclado para que
/// los clics sobre NPCs y objetos no se queden "pegados".
/// </summary>
public class FocusGuard : MonoBehaviour
{
    private static FocusGuard instance;
    private bool hadFocus = true;
    private float resetAgainAt = -1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (instance != null) return;
        GameObject go = new GameObject("FocusGuard");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<FocusGuard>();
    }

    private void OnApplicationFocus(bool focused)
    {
        // Al perder el foco y al recuperarlo
        Reset();
        if (focused && !hadFocus) resetAgainAt = Time.unscaledTime + 0.25f; // segunda limpieza, por si el sistema tarda
        hadFocus = focused;
    }

    private void OnApplicationPause(bool paused)
    {
        Reset();
    }

    private void Update()
    {
        if (resetAgainAt > 0f && Time.unscaledTime >= resetAgainAt)
        {
            resetAgainAt = -1f;
            Reset();
        }
    }

    private static void Reset()
    {
        // Olvida teclas y botones del raton que Unity cree que siguen presionados
        Input.ResetInputAxes();

        // Quita la seleccion de la interfaz (un boton o caja de texto que se quedo seleccionado)
        // pero no toca el chat si se esta escribiendo en el.
        if (EventSystem.current != null && !ChatSystem.IsTyping)
            EventSystem.current.SetSelectedGameObject(null);
    }
}
