using UnityEngine;

/// <summary>Sonido del juego ON/OFF (se cambia en Settings). Se guarda por cuenta y viaja a la nube.</summary>
public static class GameSound
{
    private static bool on = true;
    private static string loadedFor = "\u0001";

    public static bool On
    {
        get { Refresh(); return on; }
        set { on = value; Save(); Apply(); }
    }

    private static string Suffix()
    {
        try
        {
            string acc = GameManager.Instance != null ? GameManager.Instance.AccountName : "";
            return string.IsNullOrEmpty(acc) ? "" : "_" + acc;
        }
        catch (System.Exception) { return ""; }
    }

    /// <summary>Vuelve a leer la opcion si cambio la cuenta y la aplica.</summary>
    public static void Refresh()
    {
        string suffix = Suffix();
        if (suffix == loadedFor) return;
        loadedFor = suffix;
        on = PlayerPrefs.GetInt("SoundOn" + suffix, 1) == 1;
        Apply();
    }

    public static void Apply()
    {
        AudioListener.volume = on ? 1f : 0f;
    }

    private static void Save()
    {
        try
        {
            CloudPrefs.SetInt("SoundOn" + Suffix(), on ? 1 : 0);
            PlayerPrefs.Save();
        }
        catch (System.Exception) { }
    }
}

/// <summary>Se crea sola. Mantiene aplicada la opcion de sonido al cambiar de cuenta o de mapa.</summary>
public class GameSoundRunner : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        GameObject go = new GameObject("GameSoundRunner");
        DontDestroyOnLoad(go);
        go.AddComponent<GameSoundRunner>();
    }

    private float next;

    private void Update()
    {
        if (Time.unscaledTime < next) return;
        next = Time.unscaledTime + 1f;
        GameSound.Refresh();
        GameSound.Apply();
    }
}
