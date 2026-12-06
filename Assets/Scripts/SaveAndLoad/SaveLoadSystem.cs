using UnityEngine;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.SceneManagement;
using Fusion;
using System.Collections;
using System.Text.RegularExpressions;

public class SaveLoadSystem : MonoBehaviour
{
    public static SaveLoadSystem Instance { get; private set; }
    public Player currentPlayer;
    public string currentPlayerName;
    private List<ISaveable> saveables = new List<ISaveable>();
    private bool initialLoadComplete = false;
    /// <summary>true cuando ya se aplicó el guardado al héroe (antes de eso NO se debe guardar).</summary>
    public bool InitialLoadComplete { get { return initialLoadComplete; } }
    private const string BetaTesterName = "BetaTester";
    private const string BetaTesterServer = "Testia";
    public string serverName;

    private const string DefaultHero = "Tres Deseos";

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public static string CleanServerName(string rawName)
    {
        if (string.IsNullOrEmpty(rawName)) return "";
        return Regex.Replace(rawName, @"\s*\(.*?\)\s*", "").Trim();
    }

    /// <summary>
    /// "Cerebrito 12" / "La Momia Verdulera 3" / "Tres Deseos(Clone)" → nombre estable del héroe
    /// </summary>
    public static string ExtractHeroName(string objectName)
    {
        if (string.IsNullOrEmpty(objectName)) return DefaultHero;

        string n = objectName.Replace("(Clone)", "").Trim();
        int lastSpace = n.LastIndexOf(' ');
        if (lastSpace > 0 && lastSpace < n.Length - 1)
        {
            string tail = n.Substring(lastSpace + 1);
            bool allDigit = true;
            for (int i = 0; i < tail.Length; i++)
            {
                if (!char.IsDigit(tail[i])) { allDigit = false; break; }
            }
            if (allDigit) return n.Substring(0, lastSpace);
        }
        return n;
    }

    public static string GetHeroNameFromObject(GameObject go)
    {
        if (go == null) return DefaultHero;

        var prefabInfo = go.GetComponent<PrefabInfo>();
        if (prefabInfo != null && !string.IsNullOrEmpty(prefabInfo.prefabName))
            return prefabInfo.prefabName;

        return ExtractHeroName(go.name);
    }

    private string BuildSaveKey(string typeFullName, string cleanServer, string accountName, string heroName)
    {
        return typeFullName + "_" + cleanServer + "_" + accountName + "_" + heroName;
    }

    public void SetServer(string server)
    {
        serverName = CleanServerName(server);
    }

    public void SetCurrentPlayer(Player player)
    {
        currentPlayer = player;
        if (player != null && !string.IsNullOrEmpty(player.playerName))
            currentPlayerName = player.playerName;
    }

    public void SetCurrentPlayerName(string playerName)
    {
        currentPlayerName = playerName;
    }

    public void SetLastHero(string accountName, string heroName)
    {
        if (string.IsNullOrEmpty(accountName) || string.IsNullOrEmpty(heroName)) return;
        CloudPrefs.SetString("LastHero_" + accountName, heroName);
        PlayerPrefs.Save();
        Debug.Log($"SaveLoadSystem: LastHero for '{accountName}' = '{heroName}'");
    }

    public string GetLastHero(string accountName)
    {
        if (string.IsNullOrEmpty(accountName)) return DefaultHero;

        string key = "LastHero_" + accountName;
        if (PlayerPrefs.HasKey(key))
        {
            string hero = PlayerPrefs.GetString(key);
            if (!string.IsNullOrEmpty(hero)) return hero;
        }
        return DefaultHero;
    }

    public void RegisterSaveable(ISaveable saveable)
    {
        if (saveable == null) return;
        if (!saveables.Contains(saveable))
            saveables.Add(saveable);

        if (initialLoadComplete)
            LoadStateForSaveable(saveable);
    }

    public void SaveGame()
    {
        if (currentPlayer == null)
        {
            Debug.LogWarning("No Player with State Authority found.");
            return;
        }

        string playerName = currentPlayer.playerName;
        if (string.IsNullOrEmpty(playerName))
            playerName = currentPlayerName;

        string cleanServerName = CleanServerName(serverName);
        string currentHero = GetHeroNameFromObject(currentPlayer.gameObject);

        SetLastHero(playerName, currentHero);

        var found = FindObjectsOfType<MonoBehaviour>().OfType<ISaveable>();
        foreach (var saveable in found)
        {
            var mb = saveable as MonoBehaviour;

            // No guardar héroes de otros jugadores bajo mi cuenta
            Player owner = OwnerOf(mb);
            if (owner != null && owner != currentPlayer) continue;

            string heroName = mb != null ? GetHeroNameFromObject(mb.gameObject) : currentHero;

            string key = BuildSaveKey(saveable.GetType().FullName, cleanServerName, playerName, heroName);
            string json = JsonUtility.ToJson(saveable.SaveState());
            CloudPrefs.SetString(key, json);
            Debug.Log($"Saving data for key: {key}, JSON: {json}");
        }

        int currentSceneIndex = SceneManager.GetActiveScene().buildIndex;
        string currentSceneName = SceneManager.GetActiveScene().name;

        // Escena por cuenta + héroe (Fase A ampliada)
        CloudPrefs.SetInt("SavedSceneIndex_" + playerName + "_" + currentHero, currentSceneIndex);
        CloudPrefs.SetInt("SavedSceneIndex_" + playerName, currentSceneIndex); // compat
        PlayerPrefs.Save();

        Debug.LogWarning($"✔️ Game Saved | Account: {playerName} | Hero: {currentHero} | Server: {cleanServerName} | Map: {currentSceneName}");
    }

    public void LoadGame()
    {
        if (currentPlayerName == null)
        {
            Debug.LogWarning("No Player with State Authority found.");
            return;
        }

        string testPlayerName = GameManager.Instance.GetPlayerName();
        Debug.Log($"FIDEO2 - LoadGameB: GameManager returned playerName = {testPlayerName}");

        string playerName = currentPlayerName;
        string rawServerName = GameManager.Instance.GetServerName();
        serverName = CleanServerName(rawServerName);

        Debug.Log($"FIDEO3 - LoadGameC: Server name cleaned to: {serverName}");

        InvokeRepeating("InstantiateAllSaveables", 0f, 1f);
    }

    private void InstantiateAllSaveables()
    {
        Debug.Log("InstantiateAllSaveables se está ejecutando.");

        if (saveables.Count >= 1)
        {
            initialLoadComplete = true;
            ApplySavedState();
            CancelInvoke("InstantiateAllSaveables");

            if (LoadingScreenManager.Instance != null)
                LoadingScreenManager.Instance.HideLoadingScreen();

            StartCoroutine(ShowLoadingScreenForOneSecond());
        }
    }

    private IEnumerator ShowLoadingScreenForOneSecond()
    {
        if (LoadingScreenManager.Instance == null) yield break;
        LoadingScreenManager.Instance.ShowLoadingScreen();
        yield return new WaitForSeconds(1f);
        LoadingScreenManager.Instance.HideLoadingScreen();
    }

    private void ApplySavedState()
    {
        foreach (var saveable in saveables)
            LoadStateForSaveable(saveable);

        Debug.LogWarning($"✔️ Game Loaded | Account: {currentPlayerName} | Server: {serverName}");
    }

    private void LoadStateForSaveable(ISaveable saveable)
    {
        if (saveable == null)
        {
            Debug.LogWarning("⚠️ Saltando LoadStateForSaveable porque saveable es NULL.");
            return;
        }

        // Un componente ya destruido (héroe anterior) no se carga
        if (saveable is MonoBehaviour destroyed && destroyed == null) return;

        // No cargar MI guardado sobre el héroe de otro jugador
        Player owner = OwnerOf(saveable as MonoBehaviour);
        if (owner != null && owner.Object != null && owner.Object.Id.IsValid && !owner.HasStateAuthority) return;

        string cleanServerName = CleanServerName(serverName);
        string accountName = currentPlayerName;
        if (string.IsNullOrEmpty(accountName) && GameManager.Instance != null)
            accountName = GameManager.Instance.GetPlayerName();

        var mb = saveable as MonoBehaviour;
        string heroName = mb != null ? GetHeroNameFromObject(mb.gameObject) : GetLastHero(accountName);

        string key = BuildSaveKey(saveable.GetType().FullName, cleanServerName, accountName, heroName);
        string betaTesterKey = BuildSaveKey(saveable.GetType().FullName, cleanServerName, BetaTesterName, heroName);

        // Compat: key vieja SIN héroe (solo una vez, para no perder el último save global)
        string legacyKey = saveable.GetType().FullName + "_" + cleanServerName + "_" + accountName;

        if (PlayerPrefs.HasKey(key))
        {
            string json = PlayerPrefs.GetString(key);
            Debug.Log($"Loading data for key: {key}, JSON: {json}");
            object state = JsonUtility.FromJson(json, saveable.SaveType);
            saveable.LoadState(state);
        }
        else if (PlayerPrefs.HasKey(legacyKey))
        {
            string json = PlayerPrefs.GetString(legacyKey);
            Debug.Log($"Loading LEGACY data for key: {legacyKey}, JSON: {json}");
            object state = JsonUtility.FromJson(json, saveable.SaveType);
            saveable.LoadState(state);
        }
        else if (PlayerPrefs.HasKey(betaTesterKey))
        {
            string json = PlayerPrefs.GetString(betaTesterKey);
            Debug.Log($"Loading default data from BetaTester for key: {betaTesterKey}");
            object state = JsonUtility.FromJson(json, saveable.SaveType);
            saveable.LoadState(state);

            if (saveable is Player player)
                player.playerName = accountName;
        }
        else
        {
            Debug.LogWarning($"⚠️ No data for key: {key}. Estado por defecto.");
        }
    }

    /// <summary>
    /// Coloca a un heroe (que no esta en escena) en su ultima taberna: reescribe su mapa y posicion guardados.
    /// Se usa al revivirlo con un Life Scroll.
    /// </summary>
    public void PlaceHeroAtTavern(string heroName)
    {
        if (string.IsNullOrEmpty(heroName)) return;

        string accountName = currentPlayerName;
        if (string.IsNullOrEmpty(accountName) && GameManager.Instance != null)
            accountName = GameManager.Instance.GetPlayerName();
        if (string.IsNullOrEmpty(accountName)) return;

        string cleanServerName = CleanServerName(serverName);
        if (string.IsNullOrEmpty(cleanServerName) && GameManager.Instance != null)
            cleanServerName = CleanServerName(GameManager.Instance.GetServerName());

        int tavern = HeroTavern.GetLast(heroName);
        Vector3 point = HeroTavern.GetSafePoint(tavern);

        var location = ReadHeroLocation(accountName, heroName) ?? new CharacterController.CharacterControllerSaveData();
        location.sceneIndex = tavern;
        location.lastPositionX = point.x;
        location.lastPositionY = point.y;
        location.lastPositionZ = point.z;

        string key = BuildSaveKey(typeof(CharacterController).FullName, cleanServerName, accountName, heroName);
        CloudPrefs.SetString(key, JsonUtility.ToJson(location));
        CloudPrefs.SetInt("SavedSceneIndex_" + accountName + "_" + heroName, tavern);
        PlayerPrefs.Save();
        Debug.Log($"Life Scroll: {heroName} reaparecera en la taberna {tavern} {point}");
    }

    public int GetSavedSceneIndex(string playerName)
    {
        return GetSavedHeroScene(playerName, GetLastHero(playerName));
    }

    /// <summary>Mapa guardado de un héroe. Sale del mismo dato que su posición.</summary>
    public int GetSavedHeroScene(string accountName, string heroName)
    {
        var location = ReadHeroLocation(accountName, heroName);

        if (location == null) return 1; // héroe sin posición guardada: mapa inicial
        if (IsValidScene(location.sceneIndex)) return location.sceneIndex;

        // Guardados anteriores: el mapa estaba en una llave aparte
        string[] oldKeys =
        {
            "SavedSceneIndex_" + accountName + "_" + heroName,
            "SavedSceneIndex_" + accountName,
            "SavedSceneIndex_" + BetaTesterName
        };

        foreach (string oldKey in oldKeys)
        {
            if (PlayerPrefs.HasKey(oldKey))
            {
                int sceneIndex = PlayerPrefs.GetInt(oldKey);
                return IsValidScene(sceneIndex) ? sceneIndex : 1;
            }
        }
        return 1;
    }

    private static bool IsValidScene(int sceneIndex)
    {
        return sceneIndex > 0 && sceneIndex < SceneManager.sceneCountInBuildSettings;
    }

    // Solo los componentes del héroe de ESTE jugador se guardan y se cargan
    private static Player OwnerOf(MonoBehaviour mb)
    {
        return mb != null ? mb.GetComponentInParent<Player>(true) : null;
    }

    /// <summary>
    /// Posición guardada para cuenta + héroe actual (Fase A).
    /// </summary>
    public Vector3 GetSavedPosition(string accountName = null, string heroName = null)
    {
        var saveData = ReadHeroLocation(accountName, heroName);
        if (saveData != null)
            return new Vector3(saveData.lastPositionX, saveData.lastPositionY, saveData.lastPositionZ);

        return new Vector3(0, 1, 0);
    }

    private CharacterController.CharacterControllerSaveData ReadHeroLocation(string accountName, string heroName)
    {
        if (string.IsNullOrEmpty(accountName))
        {
            accountName = currentPlayerName;
            if (string.IsNullOrEmpty(accountName) && GameManager.Instance != null)
                accountName = GameManager.Instance.GetPlayerName();
        }

        if (string.IsNullOrEmpty(heroName))
            heroName = GetLastHero(accountName);

        string cleanServerName = CleanServerName(serverName);
        if (string.IsNullOrEmpty(cleanServerName) && GameManager.Instance != null)
            cleanServerName = CleanServerName(GameManager.Instance.GetServerName());

        string typeName = typeof(CharacterController).FullName;
        string key = BuildSaveKey(typeName, cleanServerName, accountName, heroName);
        string legacyKey = typeName + "_" + cleanServerName + "_" + accountName;
        string betaKey = BuildSaveKey(typeName, cleanServerName, BetaTesterName, heroName);

        string json = null;
        if (PlayerPrefs.HasKey(key)) json = PlayerPrefs.GetString(key);
        else if (PlayerPrefs.HasKey(legacyKey)) json = PlayerPrefs.GetString(legacyKey);
        else if (PlayerPrefs.HasKey(betaKey)) json = PlayerPrefs.GetString(betaKey);

        if (json == null) return null;
        return JsonUtility.FromJson<CharacterController.CharacterControllerSaveData>(json);
    }
}
