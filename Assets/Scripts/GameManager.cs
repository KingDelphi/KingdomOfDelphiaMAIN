using UnityEngine;
using UnityEngine.SceneManagement;

using System.Collections.Generic;
using Fusion;
using System.Linq;

public class GameManager : MonoBehaviour
{
    private string playerName;
    public PlayerInventory playerInventory;
    public GameObject inventoryCanvas;
    public GameObject anotherInv;
    public GameObject slot;
    public GearMenu gearMenu;
    public NetworkManager networkManager;


    private static GameManager _instance;
    public static GameManager Instance 
    { 
        get
        {
            if(_instance == null)
            {
                _instance = GameObject.FindWithTag("Game Manager").GetComponent<GameManager>();
                _instance.Initiate();
            }
            return _instance;
        }    
        private set
        {
            _instance = value;
        } 
    }

    private Unity.Cinemachine.CinemachineVirtualCamera virtualCamera;
    private PolygonCollider2D confinerCollider;
    public Player player;
    private List<GearItem> savedPlayerInventory;
    private int savedPlayerHealth;

    // Vida y maná que el héroe llevaba al cambiar de mapa (ver ApplyVitalsOnArrival)
    private Player carryHero;
    private int carryHealth;
    private int carryMana;
    private bool carryValid;
    // Punto de llegada de un cambio de mapa. Se usa UNA sola vez y solo en el mapa de destino
    private Vector3 savedEntryPosition;
    private bool hasPendingEntry;
    private int pendingSceneIndex;
    private float portalLockUntil;
    private float nextVisibilityCheck;
    private Player lastTavernHero;
    private Player lastPermadeathChecked;
    private string bagsRestoredFor;
    private int lastTavernScene = -1;

    /// <summary>Evita que dos portales se disparen seguidos mientras se cambia de mapa.</summary>
    public bool CanUsePortal => Time.unscaledTime >= portalLockUntil;
    public GameObject UI;
    public List<GameObject> characters;
    public List<Client> clients = new List<Client>();
    public List<Object> scenes;
    public Transform clientHolder;
    public Transform characterHolder;
    public CharacterController characterController;
    public Client client;
    public string serverName;
    public bool isMono;
    public bool isMulti;
    public bool isPVP;
    public bool isSafe;
    public bool isPermadeath;
    public bool isNormalDeath;

    private void Awake()
    {   
        if (Instance == null)
        {
            Instance = this;
            Initiate();
        }
    }

    private void SetServerVariables(string server)
    {
        // El menú envía "Delphia Honor (PVP / Perma-Death)": se compara solo el nombre
        switch (SaveLoadSystem.CleanServerName(server))
        {
            case "Delphia Valor":
                isMono = true;
                isMulti = false;
                isPVP = true;
                isSafe = false;
                isPermadeath = false;
                isNormalDeath = true;
                break;
            case "Delphia Honor":
                isMono = true;
                isMulti = false;
                isPVP = true;
                isSafe = false;
                isPermadeath = true;
                isNormalDeath = false;
                break;
            case "Delphia Harmony":
                isMono = true;
                isMulti = false;
                isPVP = false;
                isSafe = true;
                isPermadeath = false;
                isNormalDeath = true;
                break;
            case "Delphia Resolve":
                isMono = true;
                isMulti = false;
                isPVP = false;
                isSafe = true;
                isPermadeath = true;
                isNormalDeath = false;
                break;
            // case "Delphia Unity":
            //     isMono = false;
            //     isMulti = true;
            //     isPVP = true;
            //     isSafe = false;
            //     isPermadeath = false;
            //     isNormalDeath = true;
            //     break;
            // case "Delphia Valiant":
            //     isMono = false;
            //     isMulti = true;
            //     isPVP = true;
            //     isSafe = false;
            //     isPermadeath = true;
            //     isNormalDeath = false;
            //     break;
            // case "Delphia Peace":
            //     isMono = false;
            //     isMulti = true;
            //     isPVP = false;
            //     isSafe = true;
            //     isPermadeath = false;
            //     isNormalDeath = true;
            //     break;
            // case "Delphia Eternity":
            //     isMono = false;
            //     isMulti = true;
            //     isPVP = false;
            //     isSafe = true;
            //     isPermadeath = true;
            //     isNormalDeath = false;
            //     break;
            default:
                Debug.LogError("Server name not recognized");
                break;
        }
    }

    public string GetServerName()
    {
        Debug.Log("GameManager(144): serverName: " + serverName);
        return serverName;
    }

    public void SetServer(string server)
    {
        serverName = server;
        SetServerVariables(server);
        Debug.Log($"REGLAS DEL SERVIDOR: muerte normal {isNormalDeath} | permadeath {isPermadeath} | PVP {isPVP}");
        Debug.Log("GameManager(152): server: " + server);
    }

    public void SetPlayerName(string name)
    {
        playerName = name;
        Debug.Log("GameManager(158): playerName: " + playerName);
    }

    /// <summary>Nombre de la cuenta, sin escribir en la consola.</summary>
    public string AccountName { get { return playerName; } }

    public string GetPlayerName()
    {
        Debug.Log("GameManager(164): playerName: " + playerName);
        return playerName;
        
    }

    private void OnApplicationQuit()
    {
        if (player == null)
        {
            Debug.LogWarning("No player found to save.");
            return;
        }

        Debug.LogWarning($"✔️✔️✔️✔️✔️ Saving game for Player: {player.playerName}");
        SaveLoadSystem.Instance.SetCurrentPlayer(player);
        SaveLoadSystem.Instance.SetServer(serverName);
        SaveLoadSystem.Instance.SaveGame();
    }

    public void SetClient(Client newClient)
    {
        Debug.Log("GameManager(62).SetClient(Client newClient) called. VARIABLES: newClient: " + newClient);
        client = newClient;
        Debug.Log("GameManager(64) received Client: " + client.gameObject.name);
    }

    public void PlayerInventoryInitialized(PlayerInventory inventory)
    {
        playerInventory = inventory;
        if (playerInventory == null)
        {
            Debug.LogError("PlayerInventory component not found.");
        }
    }

    private void Initiate()
    {
        DontDestroyOnLoad(gameObject);
        DontDestroyOnLoad(UI);
        DontDestroyOnLoad(clientHolder);
        DontDestroyOnLoad(characterHolder);
    }

        private void Update()
    {
        // El cambio de mapa de otro jugador puede llegar después del aviso: se revisa seguido
        if (Time.unscaledTime >= nextVisibilityCheck)
        {
            nextVisibilityCheck = Time.unscaledTime + 0.25f;
            RefreshPlayerVisibility(false);
            TrackLastTavern();
            EnforcePermadeath();
            RestorePendingBags();
        }

        if (Input.GetKeyDown(KeyCode.V))
        {
            ToggleInventory();
        }
    }

    public void ToggleInventory()
    {
        if (inventoryCanvas == null || inventoryCanvas.transform.childCount == 0)
        {
            Debug.LogWarning("GameManager: inventoryCanvas no está asignado o no tiene contenedor (hijo 0).");
            return;
        }

        Transform content = inventoryCanvas.transform.GetChild(0);

        if (inventoryCanvas.activeInHierarchy)
        {
            ClearChildren(content);
            inventoryCanvas.SetActive(false);
            return;
        }

        PlayerInventory inv = GetLocalInventory();
        if (inv == null)
        {
            Debug.LogWarning("GameManager: no hay un inventario de jugador activo.");
            return;
        }

        playerInventory = inv;
        inventoryCanvas.SetActive(true);
        ClearChildren(content);
        inv.ListItems(inv.inventory, slot, content.gameObject);
    }

    // Inventario del jugador local activo (antes se usaba FindObjectOfType, que podía devolver otro personaje)
    private PlayerInventory GetLocalInventory()
    {
        if (player != null)
        {
            PlayerInventory inv = player.GetComponent<PlayerInventory>();
            if (inv != null) return inv;
        }
        return playerInventory;
    }

    private static void ClearChildren(Transform parent)
    {
        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            Destroy(parent.GetChild(i).gameObject);
        }
    }

    public void ChangeScene(int targetSceneIndex, Vector3 entryPosition)
    {
        LoadSceneWithEntry(targetSceneIndex, entryPosition, entryPosition != Vector3.zero);
    }

    private void LoadSceneWithEntry(int targetSceneIndex, Vector3 entryPosition, bool hasEntry)
    {
        CaptureVitalsForSceneChange();
        savedEntryPosition = entryPosition;
        pendingSceneIndex = targetSceneIndex;
        hasPendingEntry = hasEntry; // el punto (0,0,0) también es un destino válido al reaparecer
        portalLockUntil = Time.unscaledTime + 1f;

        SceneManager.LoadScene(targetSceneIndex);   
    }

    public void ChangeScene(int targetSceneIndex)
    {
        ChangeScene(targetSceneIndex, Vector3.zero);
    }

    public void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        // Un GameManager viejo (de una sesion anterior) o sin heroe no debe hacer nada: antes lanzaba un error
        // que impedia que el GameManager nuevo recibiera el aviso y el heroe no se preparaba.
        if (this == null || player == null) return;

        if (player.GetComponent<NetworkObject>().HasStateAuthority)
        {
            SetupSceneForPlayer(player);
            player.RpcUpdatePlayers();
        }
    }

    // Guarda la vida y el maná justo antes de cambiar de mapa (un muerto no guarda nada)
    private void CaptureVitalsForSceneChange()
    {
        carryValid = false;
        carryHero = null;
        if (player == null || player.isDead || player.currentHealth <= 0) return;

        carryHero = player;
        carryHealth = player.currentHealth;
        carryMana = player.currentMana;
        carryValid = true;
    }

    // Al llegar a un mapa: en una taberna (zona segura) se cura todo; en cualquier otro mapa
    // se conservan la vida y el maná que llevaba. Al entrar al juego o cambiar de héroe no hay
    // nada guardado y todo funciona como antes (vida completa).
    private void ApplyVitalsOnArrival(Player arriving)
    {
        bool carried = carryValid && ReferenceEquals(carryHero, arriving);
        int health = carryHealth;
        int mana = carryMana;
        carryValid = false;
        carryHero = null;

        if (!carried)
        {
            arriving.currentHealth = arriving.hp;
            return;
        }

        Vector3 unused;
        bool isTavern = HeroTavern.TryGetSafePoint(SceneManager.GetActiveScene().buildIndex, out unused);

        if (isTavern)
        {
            arriving.currentHealth = arriving.hp;
            arriving.currentMana = arriving.mana;
        }
        else
        {
            arriving.currentHealth = Mathf.Clamp(health, 1, Mathf.Max(1, arriving.hp));
            arriving.currentMana = Mathf.Clamp(mana, 0, Mathf.Max(0, arriving.mana));
        }

        arriving.Heal(0);     // refresca las barras
        arriving.HealMana(0);
    }

    public void SetupSceneForPlayer(Player _player)
    {
        Debug.Log("GameManager(132).SetupSceneForPlayer(_player) called. _player: " + _player);
        player = _player;
        
        if (player == null)
        {
            Debug.Log("Player is null.");
            return;
        }

        characterController = player.GetComponent<CharacterController>();
        characterController.hasLastPosition = false;
        characterController.Initiate();

        ApplyVitalsOnArrival(_player);

        ApplyPendingEntry();
        SyncSceneIndex();

        virtualCamera = GameObject.FindObjectOfType<Unity.Cinemachine.CinemachineVirtualCamera>();

        if (virtualCamera == null)
        {
            Debug.Log("CinemachineVirtualCamera not found in the scene.");
            return;
        }

        virtualCamera.Follow = player.transform;
        
        GameObject confinerObject = GameObject.Find("Map");
        if (confinerObject == null)
        {
            Debug.Log("Object with Confiner not found.");
        }

        confinerCollider = confinerObject.GetComponent<PolygonCollider2D>();

        playerInventory = player.GetComponent<PlayerInventory>();
        UI.SetActive(true);
    }

    private void ApplyPendingEntry()
    {
        if (!hasPendingEntry || SceneManager.GetActiveScene().buildIndex != pendingSceneIndex) return;

        hasPendingEntry = false; // se consume: no vuelve a mover a ningún otro héroe
        characterController.TeleportTo(savedEntryPosition);
        portalLockUntil = Time.unscaledTime + 0.75f;

        Debug.Log($"LLEGADA: {player.gameObject.name} | mapa {pendingSceneIndex} | posición {savedEntryPosition}");
    }

    // Avisa a la red en qué mapa está realmente el héroe local
    private void SyncSceneIndex()
    {
        int sceneIndex = SceneManager.GetActiveScene().buildIndex;

        if (player.Object != null && player.Object.Id.IsValid && player.HasStateAuthority)
            player.sceneIndex = sceneIndex;

        if (client != null && client.Object != null && client.Object.Id.IsValid && client.HasStateAuthority)
            client.activePlayerSceneIndex = sceneIndex;
    }

    /// <summary>Al cambiar de héroe: si se guardó en otro mapa, se carga ese mapa.</summary>
    public void GoToSavedLocation(Player hero)
    {
        if (hero == null || SaveLoadSystem.Instance == null) return;

        string heroName = SaveLoadSystem.GetHeroNameFromObject(hero.gameObject);
        int savedScene = SaveLoadSystem.Instance.GetSavedHeroScene(playerName, heroName);
        if (savedScene == SceneManager.GetActiveScene().buildIndex) return; // ya está en su mapa

        Vector3 savedPosition = SaveLoadSystem.Instance.GetSavedPosition(playerName, heroName);

        hero.sceneIndex = savedScene;
        if (client != null) client.activePlayerSceneIndex = savedScene;

        Debug.Log($"CAMBIO DE HÉROE: {heroName} está guardado en el mapa {savedScene}, posición {savedPosition}");
        ChangeScene(savedScene, savedPosition);
    }

    // Al entrar, vuelve a crear las bolsas de muerte que el jugador dejó sin recoger (si no han caducado)
    private void RestorePendingBags()
    {
        if (player == null || player.Object == null || !player.Object.Id.IsValid || !player.HasStateAuthority) return;

        string who = SaveLoadSystem.CleanServerName(serverName) + "|" + AccountName;
        if (who == bagsRestoredFor) return; // una sola vez por entrada
        bagsRestoredFor = who;

        DeathSystem deathSystem = player.GetComponent<DeathSystem>();
        if (deathSystem == null || player.Runner == null) return;

        foreach (PendingBagStore.Record record in PendingBagStore.TakeValid())
        {
            byte[] payload;
            try { payload = System.Convert.FromBase64String(record.payload); }
            catch (System.Exception) { PendingBagStore.Remove(record.id); continue; }

            bool ok = LootBag.SpawnOne(player.Runner, deathSystem.lootBagPrefab, payload, record.gold, record.sceneIndex,
                                       record.backpack, new Vector3(record.x, record.y, record.z),
                                       PendingBagStore.RemainingSeconds(record), record.id, false);

            Debug.Log($"BOLSA restaurada: {record.id} | ok {ok}");
        }
    }

    // Si el héroe activo ya murió para siempre (por ejemplo, al volver a entrar), queda muerto
    private void EnforcePermadeath()
    {
        if (!isPermadeath || player == null || player.isDead) return;
        if (player.Object == null || !player.Object.Id.IsValid || !player.HasStateAuthority) return;
        if (!player.gameObject.activeInHierarchy) return;
        if (player == lastPermadeathChecked) return; // un héroe vivo solo se revisa una vez

        lastPermadeathChecked = player;

        if (HeroPermadeath.IsDead(SaveLoadSystem.GetHeroNameFromObject(player.gameObject)))
            player.ResumeAsDead();
    }

    // Recuerda la última taberna que visitó el héroe local
    private void TrackLastTavern()
    {
        if (player == null || player.isDead || !CanUsePortal) return;
        if (player.Object == null || !player.Object.Id.IsValid || !player.HasStateAuthority) return;

        int sceneIndex = SceneManager.GetActiveScene().buildIndex;
        if (player.sceneIndex != sceneIndex) return; // se está cambiando de héroe o de mapa

        // Solo se revisa al cambiar de héroe o de mapa (antes se repetía cada 0.25 s)
        if (player == lastTavernHero && sceneIndex == lastTavernScene) return;
        lastTavernHero = player;
        lastTavernScene = sceneIndex;

        HeroTavern.Remember(player, sceneIndex);
    }

    /// <summary>Muerte normal: revive al héroe en su última taberna.</summary>
    public void RespawnAtTavern(Player hero)
    {
        if (hero == null || !hero.isDead) return;

        int tavern = HeroTavern.GetLast(hero);
        Vector3 point = HeroTavern.GetSafePoint(tavern);

        hero.ReviveFromDeath();
        Debug.Log($"REAPARICIÓN: {hero.gameObject.name} | taberna {tavern} | posición {point}");

        if (SceneManager.GetActiveScene().buildIndex == tavern)
        {
            CharacterController movement = hero.GetComponent<CharacterController>();
            if (movement != null) movement.TeleportTo(point);
            hero.SaveNow();
            return;
        }

        hero.sceneIndex = tavern;
        if (client != null) client.activePlayerSceneIndex = tavern;
        LoadSceneWithEntry(tavern, point, true);
    }

    public PlayerInventory GetPlayerInventory()
    {
        return playerInventory;
    }

    public void DeactivatePlayersInScene()
    {
        Debug.Log("GameManager(181).DeactivatePlayersInScene() called.");
        RefreshPlayerVisibility(true);
    }

    // Muestra a los otros jugadores solo si están en mi mismo mapa
    private void RefreshPlayerVisibility(bool activateLocalHero)
    {
        clients.RemoveAll(c => c == null); // jugadores que ya se fueron

        int mySceneIndex = SceneManager.GetActiveScene().buildIndex;

        foreach (Client other in clients)
        {
            if (other.Object == null || !other.Object.Id.IsValid) continue;

            Player hero = other.activePlayer;
            if (hero == null || hero.Object == null || !hero.Object.Id.IsValid) continue; // aún no llega o está cambiando

            if (hero.HasStateAuthority)
            {
                // No desactivar el jugador local
                if (activateLocalHero) hero.gameObject.SetActive(true);
                continue;
            }

            // Un héroe muerto no se ve: su bolsa queda en el lugar donde cayó
            bool sameMap = other.activePlayerSceneIndex == mySceneIndex && !hero.NetDead;
            if (hero.gameObject.activeSelf != sameMap)
            {
                hero.gameObject.SetActive(sameMap);
                Debug.Log($"VISIBILIDAD: {hero.gameObject.name} | su mapa {other.activePlayerSceneIndex} | " +
                          $"mi mapa {mySceneIndex} | visible {sameMap}");
            }
        }
    }

    public static string GetScene(int index)
    {
        return SceneUtility.GetScenePathByBuildIndex(index);
    }

    public void GameManagerVerification()
    {
        Debug.Log($"GameManager Verification: \n" +
                  //$"_player: {_player}\n" + 
                  $"player: {player}\n" +
                  //$"activePlayer: {activePlayer}\n" +
                  $"SceneManager.GetActiveScene().buildIndex: {SceneManager.GetActiveScene().buildIndex}\n" +
                  $"client.activePlayerSceneIndex: {client.activePlayerSceneIndex}");
        Debug.Log("GameManager Verification: ✔️ Success");
    }

    public void MaximumVerification()
    {
        Debug.Log("GameManager(215).MaximumVerification() called.");
        // Encuentra y verifica el ClientSpawner correcto
        var clientSpawners = FindObjectsOfType<ClientSpawner>();
        ClientSpawner correctClientSpawner = null;
        foreach (var cs in clientSpawners)
        {
            var networkRunner = cs.GetComponent<NetworkRunner>();
            if (networkRunner != null)
            {
                correctClientSpawner = cs;
                Debug.Log($"GameManager(225) - ClientSpawner '{cs.gameObject.name}' found with NetworkRunner.");
                cs.ClientSpawnerVerification();
                break;
            }
            else
            {
                Debug.LogWarning($"GameManager(231) - ClientSpawner '{cs.gameObject.name}' does not have a NetworkRunner.");
            }
        }

        // Encuentra y verifica el Client correcto
        var clients = FindObjectsOfType<Client>();
        Client correctClient = null;
        foreach (var c in clients)
        {
            var networkObject = c.GetComponent<NetworkObject>();
            if (networkObject == null)
            {
                Debug.LogWarning($"GameManager(243) - Client '{c.gameObject.name}' does not have a NetworkObject component.");
            }
            else if (!networkObject.HasStateAuthority)
            {
                Debug.LogWarning($"GameManager(247) - Client '{c.gameObject.name}' does not have StateAuthority.");
            }
            else
            {
                correctClient = c;
                Debug.Log($"GameManager(252) - Client '{c.gameObject.name}' found with StateAuthority.");
                c.ClientVerification();

                var clientNetworkObjectId = networkObject.Id;
                Debug.Log($"GameManager(256) - Client NetworkObject.Id: {clientNetworkObjectId}");

                // Verifica el Player
                if (player != null)
                {
                    Debug.Log($"GameManager(261) - Player '{player.gameObject.name}' found with matching NetworkObject.Id: {clientNetworkObjectId}");
                    player.PlayerVerification();
                }
                else
                {
                    Debug.LogWarning($"GameManager(266) - Player with matching NetworkObject.Id {clientNetworkObjectId} not found. PlayerVerification() not done.");
                }

                // Verifica el CharacterController correcto
                if (characterController != null)
                {
                    Debug.Log($"GameManager(272) - CharacterController '{characterController.gameObject.name}' found with matching Player NetworkObject.Id: {clientNetworkObjectId}");
                    characterController.CharacterControllerVerification();
                }
                else
                {
                    Debug.LogWarning($"GameManager(277) - CharacterController with matching Player NetworkObject.Id {clientNetworkObjectId} not found. CharacterControllerVerification() not done.");
                }
                break;
            }
        }

        if (correctClient == null)
        {
            Debug.LogWarning("GameManager(285) - No Client with StateAuthority found.");
        }

        // Llama a la verificación del propio GameManager
        GameManagerVerification();
        AuthorityHelperVerification();
        Debug.LogWarning("✔️✔️✔️✔️✔️ GameManager(291).MaximumVerification() Finished.");
    }

    public void AuthorityHelperVerification()
    {
        Debug.Log("GameManager(296).AuthorityHelperVerification() called.");

        var allNetworkObjectsWithAuthority = AuthorityHelper.FindAllNetworkObjectsWithStateAuthority();
        foreach (var networkObject in allNetworkObjectsWithAuthority)
        {
            Debug.Log($"NetworkObject with StateAuthority: {networkObject.name}, Id: {networkObject.Id}");
        }

        Debug.Log("AuthorityHelper Verification: ✔️ Success");
    }
/*
    #if !UNITY_EDITOR
            static string myLog = "";
            private string output;
            private string stack;

            void OnEnable()
            {
                Application.logMessageReceivedThreaded += Log;
            }

            void OnDisable()
            {
                Application.logMessageReceivedThreaded -= Log;
            }

            public void Log(string logString, string stackTrace, UnityEngine.LogType type)
            {
                output = logString;
                stack = stackTrace;
                myLog = output + "\n" + stack + "\n" + myLog;
                if (myLog.Length > 5000)
                {
                myLog = myLog.Substring(0, 4000);
                }
            }
            void OnGUI()
            {
                //if (!Application.isEditor) //Do not display in editor ( or you can use the UNITY_EDITOR macro to also disable the rest)
                {
                    myLog = GUI.TextArea(new Rect(30, 30, Screen.width / 2, Screen.height - 30), myLog);
                }
            }
    #endif
*/





}