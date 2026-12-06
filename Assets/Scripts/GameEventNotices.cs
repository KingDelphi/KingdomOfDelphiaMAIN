using Fusion;
using UnityEngine;

/// <summary>
/// Vigila el juego y muestra avisos: subir de nivel, heroe desbloqueado, muerte y conexion perdida.
/// Se crea sola por codigo; no hay que agregarla a ningun objeto. Solo lee datos: no cambia nada del juego.
/// </summary>
public class GameEventNotices : MonoBehaviour
{
    private const float CheckEvery = 0.5f;
    private const float SettleSeconds = 4f; // al entrar o cambiar de heroe se carga el progreso: no se avisa durante ese rato

    private float nextCheck;
    private bool quitting;

    private bool wasRunning;
    private float returnAt = -1f;
    private Player watched;
    private float settleUntil;
    private int lastLevel;
    private bool lastDead;
    private readonly System.Collections.Generic.Dictionary<string, bool> knownUnlocked = new System.Collections.Generic.Dictionary<string, bool>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (FindObjectOfType<GameEventNotices>() != null) return;
        var go = new GameObject("GameEventNotices");
        DontDestroyOnLoad(go);
        go.AddComponent<GameEventNotices>();
    }

    private void OnApplicationQuit() { quitting = true; }

    private void Update()
    {
        if (Time.unscaledTime < nextCheck) return;
        nextCheck = Time.unscaledTime + CheckEvery;

        if (ReturnToLogin.InProgress) return;

        if (returnAt > 0f && Time.unscaledTime >= returnAt)
        {
            returnAt = -1f;
            wasRunning = false;
            watched = null;
            ReturnToLogin.Go();
            return;
        }

        CheckConnection();
        if (returnAt < 0f && GameObject.FindWithTag("Game Manager") != null) CheckHero();
    }

    private void CheckConnection()
    {
        NetworkRunner runner = FindObjectOfType<NetworkRunner>();
        bool running = runner != null && runner.IsRunning;

        if (running) wasRunning = true;
        else if (wasRunning)
        {
            wasRunning = false;
            if (!quitting && Application.isPlaying && !ReturnToLogin.InProgress)
            {
                GameNotice.Show("Connection lost. Returning to the login screen...", NoticeType.Error);
                returnAt = Time.unscaledTime + 3f;
            }
        }
    }

    private void CheckHero()
    {
        Player p = GameManager.Instance != null ? GameManager.Instance.player : null;
        if (p == null) { watched = null; return; }

        // Heroe nuevo (entrar o cambiar de heroe): se toma una foto y se espera a que cargue el progreso
        if (p != watched)
        {
            watched = p;
            settleUntil = Time.unscaledTime + SettleSeconds;
            lastLevel = p.level;
            lastDead = p.isDead;
            SnapshotUnlocks();
            return;
        }

        if (Time.unscaledTime < settleUntil)
        {
            lastLevel = p.level;
            lastDead = p.isDead;
            SnapshotUnlocks();
            return;
        }

        if (p.level > lastLevel)
            GameNotice.Show("Level up! You reached level " + p.level + ".", NoticeType.Success);
        lastLevel = p.level;

        if (p.isDead && !lastDead)
            GameNotice.Show("You have died.", NoticeType.Error);
        lastDead = p.isDead;

        foreach (string hero in HeroUnlocks.UnlockableHeroes())
        {
            bool unlocked = HeroUnlocks.IsUnlocked(hero);
            bool before;
            if (unlocked && knownUnlocked.TryGetValue(hero, out before) && !before)
                GameNotice.Show("New hero unlocked: " + hero + "!", NoticeType.Success);
            knownUnlocked[hero] = unlocked;
        }
    }

    private void SnapshotUnlocks()
    {
        foreach (string hero in HeroUnlocks.UnlockableHeroes())
            knownUnlocked[hero] = HeroUnlocks.IsUnlocked(hero);
    }
}
