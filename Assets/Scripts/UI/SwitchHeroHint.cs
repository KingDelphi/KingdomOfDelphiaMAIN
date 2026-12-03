using UnityEngine;

/// <summary>
/// Aviso de ayuda para quien empieza con Tres Deseos: dice cómo cambiar de personaje.
/// Se muestra al entrar con Tres Deseos, máximo 3 veces por cuenta y servidor.
/// Se guarda solo un contador en PlayerPrefs. No es un componente: no va en ningún prefab.
/// </summary>
public static class SwitchHeroHint
{
    private const string StartingHero = "Tres Deseos";
    private const int MaxTimes = 3;

    public const string Message = "Tip: click the button in the top-left corner\nto switch to another character!";

    public static void ShowIfNeeded(string currentHero)
    {
        try
        {
            if (currentHero != StartingHero) return;
            if (GameManager.Instance == null) return;

            string server = SaveLoadSystem.CleanServerName(GameManager.Instance.serverName);
            string account = GameManager.Instance.AccountName;
            if (string.IsNullOrEmpty(server) || string.IsNullOrEmpty(account)) return;

            string key = "SwitchHint_" + server + "_" + account;
            int shown = PlayerPrefs.GetInt(key, 0);
            if (shown >= MaxTimes) return;

            PlayerPrefs.SetInt(key, shown + 1);
            PlayerPrefs.Save();
            UnlockToast.Show(Message);
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("SwitchHeroHint: no se pudo mostrar el aviso: " + e.Message);
        }
    }
}
