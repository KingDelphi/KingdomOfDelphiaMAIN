using UnityEngine;

/// <summary>
/// Idioma de las conversaciones con los NPCs ("es" o "en"). Se guarda por cuenta y viaja a la nube.
/// Por defecto: espanol si el sistema esta en espanol, ingles en cualquier otro caso.
/// </summary>
public static class GameLanguage
{
    private static string Suffix()
    {
        string acc = GameManager.Instance != null ? GameManager.Instance.GetPlayerName() : "";
        return string.IsNullOrEmpty(acc) ? "" : "_" + acc;
    }

    public static string Code
    {
        get
        {
            try
            {
                string def = Application.systemLanguage == SystemLanguage.Spanish ? "es" : "en";
                string v = PlayerPrefs.GetString("Lang" + Suffix(), PlayerPrefs.GetString("Lang", def));
                return v == "en" ? "en" : "es";
            }
            catch (System.Exception) { return "es"; }
        }
    }

    public static void Set(string code)
    {
        code = code == "en" ? "en" : "es";
        try
        {
            CloudPrefs.SetString("Lang" + Suffix(), code);
            PlayerPrefs.Save();
        }
        catch (System.Exception) { }
    }
}
