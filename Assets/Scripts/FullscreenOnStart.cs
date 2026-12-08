using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// El juego abre en pantalla completa (ventana sin bordes a la resolucion del monitor) en Windows y Mac.
/// F11 (o Alt+Enter) cambia entre pantalla completa y ventana.
/// Se crea sola; no hay que agregarla a ningun objeto. En el Editor de Unity no hace nada.
/// </summary>
public class FullscreenOnStart : MonoBehaviour
{
#if !UNITY_EDITOR
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        ApplyFullscreen();
        var go = new GameObject("FullscreenOnStart");
        go.AddComponent<FullscreenOnStart>();
        DontDestroyOnLoad(go);
    }

    static void ApplyFullscreen()
    {
        Resolution r = Screen.currentResolution;
        Screen.SetResolution(r.width, r.height, FullScreenMode.FullScreenWindow);
    }

    static void ApplyWindowed()
    {
        Resolution r = Screen.currentResolution;
        int w = Mathf.Max(960, Mathf.RoundToInt(r.width * 0.8f));
        int h = Mathf.Max(540, Mathf.RoundToInt(r.height * 0.8f));
        Screen.SetResolution(w, h, FullScreenMode.Windowed);
    }

    void Update()
    {
        if (!TogglePressed()) return;
        if (Screen.fullScreenMode == FullScreenMode.Windowed) ApplyFullscreen();
        else ApplyWindowed();
    }

    static bool TogglePressed()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard k = Keyboard.current;
        if (k != null)
        {
            if (k.f11Key.wasPressedThisFrame) return true;
            if (k.enterKey.wasPressedThisFrame && (k.leftAltKey.isPressed || k.rightAltKey.isPressed)) return true;
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.F11)) return true;
        if (Input.GetKeyDown(KeyCode.Return) && (Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt))) return true;
#endif
        return false;
    }
#endif
}
