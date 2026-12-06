using System;
using System.Collections;
using Fusion;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Regresa al jugador a la pantalla de login cuando se pierde la conexion (o cuando se pida).
/// Hace lo mismo que cerrar y volver a abrir el juego: sube lo pendiente a la nube (si hay internet),
/// apaga la red, cierra la sesion, borra los objetos que viven entre escenas y recarga la escena 0 (el login).
/// No es un componente: no hay que agregarlo a ningun objeto.
/// </summary>
public static class ReturnToLogin
{
    public static bool InProgress { get; internal set; }

    public static void Go()
    {
        if (InProgress) return;
        InProgress = true;

        var go = new GameObject("ReturnToLoginRoutine");
        UnityEngine.Object.DontDestroyOnLoad(go);
        go.AddComponent<ReturnToLoginRunner>();
    }
}

public class ReturnToLoginRunner : MonoBehaviour
{
    private void Start() { StartCoroutine(Run()); }

    private IEnumerator Run()
    {
        // 1) Subir lo pendiente (mejor esfuerzo: si no hay internet, se sube en el siguiente login)
        bool uploaded = false;
        StartCoroutine(Wrap(CloudPrefs.UploadNow(), () => uploaded = true));
        float waited = 0f;
        while (!uploaded && waited < 5f) { waited += Time.unscaledDeltaTime; yield return null; }

        // 2) Apagar la red
        NetworkRunner runner = FindObjectOfType<NetworkRunner>();
        if (runner != null)
        {
            System.Threading.Tasks.Task shutdown = null;
            try { shutdown = runner.Shutdown(); }
            catch (Exception ex) { Debug.LogWarning("ReturnToLogin: " + ex.Message); }

            waited = 0f;
            while (shutdown != null && !shutdown.IsCompleted && waited < 5f) { waited += Time.unscaledDeltaTime; yield return null; }
        }

        // 3) Cerrar la sesion
        SupabaseAuth.SignOut();

        // 3b) Desuscribir al GameManager viejo del aviso de "escena cargada" (el Player lo suscribe y nunca lo quita)
        GameNotice.SetCapacityLine("");
        GameManager oldManager = FindObjectOfType<GameManager>();
        if (oldManager != null)
        {
            for (int i = 0; i < 5; i++) SceneManager.sceneLoaded -= oldManager.OnSceneLoaded;
        }

        // 4) Borrar todo lo que vive entre escenas (menos los avisos y esta rutina): la escena 0 lo vuelve a crear
        var temp = new GameObject("ReturnToLoginTemp");
        DontDestroyOnLoad(temp);
        foreach (GameObject root in temp.scene.GetRootGameObjects())
        {
            if (root == temp || root == gameObject) continue;
            if (root.GetComponent<GameNotice>() != null || root.GetComponent<GameEventNotices>() != null ||
                root.GetComponent<InventoryDropPanel>() != null) continue;
            Destroy(root);
        }
        Destroy(temp);

        Time.timeScale = 1f;
        yield return null;

        // 5) Volver al login
        SceneManager.LoadScene(0);
        yield return null;
        yield return null;

        ReturnToLogin.InProgress = false;
        Destroy(gameObject);
    }

    private static IEnumerator Wrap(IEnumerator inner, Action onDone)
    {
        yield return inner;
        onDone();
    }
}
