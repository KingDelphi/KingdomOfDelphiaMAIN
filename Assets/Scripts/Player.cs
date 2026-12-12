using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System;
using UnityEngine.SceneManagement;
using Fusion;
using System.Collections;

public class Player : NetworkBehaviour
{
    public int maxHealth;
    public int currentHealth;

    public Image healthBar;

    public int maxMana;
    public int currentMana;

    public Image manaBar;

    public string playerName = "King Delphi";
    private TMP_Text textMeshPro; // etiqueta sobre la cabeza
    private string accountDisplayName; // nombre de la cuenta de ESTE equipo

    public int experience;
    public int level;
    public TMP_Text playerNameText;

    // Stats iniciales del jugador
    public int initialHp;
    public int initialMana;
    public float initialMovementSpeed;
    public float initialCriticalChance;
    public float initialCriticalBonus;
    public int initialPhysicalAttack;
    public int initialDemonAttack;
    public int initialHollyAttack;
    public int initialPhysicalDefense;
    public int initialDemonDefense;
    public int initialHollyDefense;
    public float initialWeight;
    public int initialHpRegen;
    public int initialManaRegen;
    public float initialEffectDuration;

    // Stats actuales del jugador
    public int hp;
    public int mana;
    public float movementSpeed;
    public float criticalChance;
    public float criticalBonus;
    public int physicalAttack;
    public int demonAttack;
    public int hollyAttack;
    public int physicalDefense;
    public int demonDefense;
    public int hollyDefense;
    public float weight;
    public int hpRegen;
    public int manaRegen;
    public float effectDuration;

    // Stats ganadas por nivel (las calcula HeroGrowth). Total = base + nivel + equipo
    private HeroStatBonus levelBonus;

    // Gear del jugador
    public PlayerGear gear;

    public PlayerInventory inventory;

    public event Action<int> OnAddExperience;
    public event Action OnDeathPenalty; // cada héroe calcula su penalización con su propia tabla

    public GearItemManager gearItemManager;

    [Networked]
    public int sceneIndex {get; set;}

    [Networked]
    public NetworkId clientId {get; set;}

    // Lo que los demás jugadores ven sobre la cabeza. Solo lo escribe el dueño del héroe
    [Networked]
    public int NetLevel {get; set;}

    [Networked]
    public NetworkString<_32> NetName {get; set;}

    // Lo publica el dueño del héroe: los demás jugadores no ven un héroe muerto de pie
    [Networked]
    public NetworkBool NetDead {get; set;}

    // Vida del héroe en milésimas (+1): 0 = todavía no publicada, 1..1001 = 0%..100%.
    // La escribe solo el dueño del héroe; los demás jugadores la usan para dibujar su barra de vida.
    [Networked]
    public int NetHealth {get; set;}

    public Client client;
    public bool isDead = false;
    private GameObject bloodEffectPanel; // Panel de sangre en pantalla


    public void SetLevel(int newLevel)
    {
        level = newLevel;
    }
    
    public void SetClient(Client client)
    {
        this.client = client;
    }

    public Client GetClient()
    {
        Debug.Log("Player(84).GetClient called.");
        return client;
    }

    private void Awake()
    {
        playerName = GameManager.Instance.GetPlayerName();
        accountDisplayName = LimitName(playerName);
        textMeshPro = FindNameLabel();
        textMeshPro.richText = false; // un nombre no puede cambiar tamaño o color con etiquetas

        experience = 0;

        // Asegurar que hp tenga un valor válido
        if (hp <= 0)
        {
            hp = maxHealth; // Usar maxHealth como referencia
        }

        currentHealth = hp;
        healthBar.color = Color.green;
        textMeshPro.color = Color.green;

        currentMana = mana;
        manaBar.color = Color.blue;

                // Referencia al inventario (las pociones Q/E la usan)
        if (inventory == null) inventory = GetComponent<PlayerInventory>();

        // Panel de sangre en la UI. Si la UI aún no está activa (primer spawn), no falla:
        // se reintenta más tarde, al recibir daño.
        EnsureBloodEffectPanel();
    }

        // Crea el panel de sangre dentro del Canvas de la UI. Si todavía no hay Canvas, no hace nada.
    private void EnsureBloodEffectPanel()
    {
        if (bloodEffectPanel != null) return;

        GameObject prefab = Resources.Load<GameObject>("BloodEffectPanel");
        if (prefab == null)
        {
            Debug.Log("bloodEffectPanel prefab no encontrado...");
            return;
        }

        Transform canvasTransform = FindUICanvasTransform();
        if (canvasTransform == null) return; // se reintenta después

        bloodEffectPanel = Instantiate(prefab);
        bloodEffectPanel.transform.SetParent(canvasTransform, false);
    }

    private Transform FindUICanvasTransform()
    {
        // Busca incluyendo objetos inactivos: la UI puede estar apagada en el primer spawn
        if (GameManager.Instance != null && GameManager.Instance.UI != null)
        {
            Canvas canvas = GameManager.Instance.UI.GetComponentInChildren<Canvas>(true);
            if (canvas != null) return canvas.transform;
        }

        GameObject found = GameObject.Find("Canvas");
        return found != null ? found.transform : null;
    }


    private void Update()
    {
        UpdateNameLabel();
        SyncHealthBar();

        if (isDead) return; // muerto: sin pociones

        if (TypingGate.KeyDown(KeyCode.Q))
        {
            ConsumeHealthPotion();
        }

        if (TypingGate.KeyDown(KeyCode.E))
        {
            ConsumeManaPotion();
        }
    }

    

    // Usa la etiqueta que trae el texto de ejemplo "King Delphi"; si no hay, la primera como antes
    private TMP_Text FindNameLabel()
    {
        foreach (TMP_Text label in GetComponentsInChildren<TMP_Text>(true))
        {
            if (label.text != null && label.text.Replace(" ", "").ToLowerInvariant().Contains("kingdelphi"))
                return label;
        }
        return GetComponentInChildren<TextMeshPro>();
    }

    private static string LimitName(string name)
    {
        if (string.IsNullOrEmpty(name)) return "";
        return name.Length <= 24 ? name : name.Substring(0, 24);
    }

    // Mi héroe publica su vida; el héroe de otro jugador dibuja la que él publicó
    private void SyncHealthBar()
    {
        if (Object == null || !Object.Id.IsValid) return; // todavía no está en la red

        if (HasStateAuthority)
        {
            int permille = hp > 0 ? Mathf.Clamp(Mathf.RoundToInt(1000f * currentHealth / hp), 0, 1000) : 1000;
            if (NetHealth != permille + 1) NetHealth = permille + 1;
            return;
        }

        if (NetHealth <= 0 || healthBar == null) return; // el dueño todavía no publicó nada

        float ratio = (NetHealth - 1) / 1000f;
        healthBar.fillAmount = ratio;

        Color color;
        if (ratio >= 0.8f) color = Color.green;
        else if (ratio >= 0.3f) color = Color.yellow;
        else if (ratio >= 0.1f) color = Color.red;
        else color = Color.black;

        healthBar.color = color;
        if (textMeshPro != null) textMeshPro.color = color; // igual que en TakeDamage/Heal
    }

    private void UpdateNameLabel()
    {
        if (Object == null || !Object.Id.IsValid) return; // todavía no está en la red

        if (HasStateAuthority)
        {
            // Mi héroe: publico mis datos para que los demás los vean
            if (NetLevel != level) NetLevel = level;
            if (NetName.ToString() != accountDisplayName) NetName = accountDisplayName;
            if (NetDead != isDead) NetDead = isDead;

            textMeshPro.text = "LVL " + level + " " + accountDisplayName;
        }
        else
        {
            // Héroe de otro jugador: muestro lo que él publicó, no mis datos locales
            textMeshPro.text = "LVL " + NetLevel + " " + NetName.ToString();
        }
    }

    // Diagnóstico: lista los textos que trae el prefab del héroe
    private void LogNameLabels()
    {
        foreach (TMP_Text label in GetComponentsInChildren<TMP_Text>(true))
        {
            Debug.Log($"ETIQUETA en {gameObject.name}: objeto '{label.name}' | texto '{label.text}' | " +
                      $"activa {label.gameObject.activeInHierarchy} | la usa Player: {label == textMeshPro}");
        }
    }

    public void TakeDamage(int damageAmount)
    {
        if (isDead) return; // un muerto ya no recibe daño

        EnsureBloodEffectPanel();   // <-- línea nueva
        currentHealth -= damageAmount;
        healthBar.fillAmount = (float)currentHealth / hp;

        if (currentHealth >= hp * 0.8)
        {
            healthBar.color = Color.green;
            textMeshPro.color = Color.green;
        }
        else if (currentHealth >= hp * 0.3)
        {
            healthBar.color = Color.yellow;
            textMeshPro.color = Color.yellow;
        }
        else if (currentHealth >= hp * 0.1)
        {
            healthBar.color = Color.red;
            textMeshPro.color = Color.red;
        }
        else
        {
            healthBar.color = Color.black;
            textMeshPro.color = Color.black;
        }

        currentHealth = Mathf.Max(currentHealth, 0);

        // Activar efecto de sangre si está en vida negra (menos del 10% de HP)
        if (currentHealth <= hp * 0.1 && bloodEffectPanel != null)
        {
            Debug.Log("Activando BloodEffectPanel con parpadeo...");

            if (currentHealth <= hp * 0.1)
            {
                BloodEffectController bloodEffect = bloodEffectPanel.GetComponent<BloodEffectController>();
                if (bloodEffect != null)
                {
                    bloodEffect.ShowBloodEffect();
                }
            }
        }

        if (currentHealth <= 0 && bloodEffectPanel != null)
        {
            Debug.Log("Vida = 0. BloodEffectPanel se mantiene activado.");
            bloodEffectPanel.GetComponent<Image>().color = new Color(1, 0, 0, 0.8f); // Más opaco
            bloodEffectPanel.SetActive(true);
        }

        if (currentHealth <= 0)
        {
            Die();
        }
    }

    // Método para ocultar el panel
    void HideBloodEffect()
    {
        if (bloodEffectPanel != null)
        {
            bloodEffectPanel.SetActive(false);
        }
    }


    public void Heal(int healAmount)
    {
        if (isDead) return;

        currentHealth += healAmount;

        currentHealth = Mathf.Min(currentHealth, hp);

        healthBar.fillAmount = (float)currentHealth / hp;

        if (currentHealth >= hp * 0.8)
        {
            healthBar.color = Color.green;
            textMeshPro.color = Color.green;
        }
        else if (currentHealth >= hp * 0.3)
        {
            healthBar.color = Color.yellow;
            textMeshPro.color = Color.yellow;
        }
        else if (currentHealth >= hp * 0.1)
        {
            healthBar.color = Color.red;
            textMeshPro.color = Color.red;
        }
        else
        {
            healthBar.color = Color.black;
            textMeshPro.color = Color.black;
        }
    }

    public void HealMana(int healAmount)
    {
        if (isDead) return;

        currentMana += healAmount;

        currentMana = Mathf.Min(currentMana, mana);

        manaBar.fillAmount = (float)currentMana / mana;
    }

    public void ConsumeMana(int manaCost)
    {
        if (currentMana >= manaCost)
        {
            currentMana -= manaCost;

            manaBar.fillAmount = (float)currentMana / mana;

            Debug.Log("Mana consumido: " + manaCost);
        }
        else
        {
            Debug.Log("No tienes suficiente mana para lanzar el hechizo.");
        }
    }

    private void Die()
{
    if (isDead) return; // 🚫 Evita que muera varias veces

    // 🔥 🚀 Scroll of Life - Evita la muerte
    PlayerInventory inventory = GetComponent<PlayerInventory>();
    if (inventory.HasItem(inventory.GetGearItemByName("Life Scroll")))
    {
        inventory.UseItem(inventory.GetGearItemByName("Life Scroll"));

        Debug.Log("🔥 LifeScroll activado! El personaje revive.");

        // 🎵 Sonido de resurrección
        AudioSource.PlayClipAtPoint(Resources.Load<AudioClip>("lifeScrollAudio"), transform.position);

        // 🎬 Animación de resurrección
        Animator anim = GetComponent<Animator>();
        if (anim != null)
        {
            anim.SetTrigger("Victory");
        }

        // 💖 Restaurar HP
        Heal(maxHealth);

        // 🛡️ Aplicar Buffs: Invulnerabilidad y Velocidad x2
        BuffSystem buffSystem = GetComponent<BuffSystem>();
        if (buffSystem != null)
        {
            buffSystem.ApplyBuff("Invulnerability", 10f, (state) =>
            {
                gameObject.layer = state ? LayerMask.NameToLayer("Invulnerable") : LayerMask.NameToLayer("Default");
            });

            buffSystem.ApplyBuff("SpeedBoost", 10f, (state) =>
            {
                movementSpeed = state ? movementSpeed * 2f : movementSpeed / 2f;
            });
        }

        // Instanciar el prefab del escudo protector sobre el personaje
        GameObject shieldPrefab = Resources.Load<GameObject>("ShieldPrefab"); // Asegúrate de tener el prefab en Resources
        if (shieldPrefab != null)
        {
            GameObject shieldInstance = Instantiate(shieldPrefab, transform.position, Quaternion.identity);
            shieldInstance.transform.SetParent(transform); // Hacer que el escudo esté en el mismo lugar que el personaje
            shieldInstance.transform.localPosition = Vector3.zero; // Ajustar la posición si es necesario

            // Destruir el escudo después de 10 segundos
            Destroy(shieldInstance, 10f);
        }

        return; // 🚫 No sigue la muerte
    }

    // ⚰️ Muerte Normal
    isDead = true;
    deathOptionsShown = false;
    Debug.Log("El personaje ha muerto.");

    // Muerte permanente: se guarda YA, para que cerrar el juego no salve al héroe
    if (Object != null && Object.Id.IsValid && HasStateAuthority &&
        GameManager.Instance != null && GameManager.Instance.isPermadeath)
    {
        HeroPermadeath.MarkDead(SaveLoadSystem.GetHeroNameFromObject(gameObject));
    }
    layerBeforeDeath = gameObject.layer;
    PauseActions();
    gameObject.layer = LayerMask.NameToLayer("Dead");

    // ❌ Desactiva el Collider
    Collider col = GetComponent<Collider>();
    if (col != null)
    {
        col.enabled = false;
    }

    ApplyDeathPenalty();

    // 🌫️ Activar Nube de Muerte
    DeathFogEffect deathFog = FindObjectOfType<DeathFogEffect>();
    if (deathFog != null)
    {
        deathFog.StartFogEffect();
    }

    DeathSystem deathSystem = GetComponent<DeathSystem>();
    if (deathSystem != null)
    {
        // Si algo falla aquí, la muerte debe continuar para no dejar al jugador atorado
        try { deathSystem.Die(inventory); }
        catch (Exception ex) { Debug.LogException(ex); }
    }

    if (Object != null && Object.Id.IsValid && HasStateAuthority)
    {
        // Se guarda ya (en muerte normal, CharacterController guarda la posición de la taberna)
        SaveNow();

        deathFailsafe = StartCoroutine(DeathScreenFailsafe());
    }
}

    // ------------------------------------------------------------------
    // Pantalla de muerte y reaparición
    // ------------------------------------------------------------------

    private bool deathOptionsShown;
    private int layerBeforeDeath;
    private Coroutine deathFailsafe;
    private readonly System.Collections.Generic.List<MonoBehaviour> pausedByDeath =
        new System.Collections.Generic.List<MonoBehaviour>();

    private static bool IsNormalDeathServer()
    {
        return GameManager.Instance != null && GameManager.Instance.isNormalDeath;
    }

    // Apaga ataque, habilidades y comida mientras está muerto
    private void PauseActions()
    {
        pausedByDeath.Clear();

        foreach (MonoBehaviour script in GetComponents<MonoBehaviour>())
        {
            bool isAction = script is PlayerAttack || script is FoodSystem ||
                            script is Cerebrito || script is Esqueletico || script is Lobin ||
                            script is LaMomiaVerdulera || script is TresDeseos;

            if (!isAction || !script.enabled) continue;

            PlayerAttack attack = script as PlayerAttack;
            if (attack != null) attack.selectedMonster = null; // no seguir atacando al revivir

            script.enabled = false;
            pausedByDeath.Add(script);
        }
    }

    private void ResumeActions()
    {
        foreach (MonoBehaviour script in pausedByDeath)
        {
            if (script != null) script.enabled = true;
        }
        pausedByDeath.Clear();
    }

    // Respaldo: si no hay animación de muerte (o falla), la pantalla aparece de todos modos
    private IEnumerator DeathScreenFailsafe()
    {
        bool hasAnimation = GetComponentInChildren<DeathAnimationController>() != null;
        yield return new WaitForSeconds(hasAnimation ? 6f : 2f);
        ShowDeathOptions();
    }

    /// <summary>La llama la animación de muerte al terminar. Solo muestra la pantalla una vez.</summary>
    public void ShowDeathOptions()
    {
        if (!isDead || deathOptionsShown) return;
        if (Object == null || !Object.Id.IsValid || !HasStateAuthority) return;

        DeathUIManager ui = DeathUIManager.Instance;
        if (ui == null)
        {
            Debug.LogError("DeathUIManager no está disponible.");
            if (IsNormalDeathServer()) Respawn(); // mejor reaparecer que quedarse atorado
            return;
        }

        deathOptionsShown = true;

        if (IsNormalDeathServer()) ui.ShowNormalDeath("You are Dead...", "Return to the Tavern", Respawn);
        else ShowPermaDeathOptions(ui);
    }

    private void Respawn()
    {
        if (!isDead || !IsNormalDeathServer()) return;
        GameManager.Instance.RespawnAtTavern(this);
    }

    private void ShowPermaDeathOptions(DeathUIManager ui)
    {
        if (HeroPermadeath.AllDead())
            ui.ShowGameOver("All your heroes have fallen...");
        else
            ui.ShowPermaDeath("You are Dead...", "Choose another character", OpenCharacterSelector);
    }

    // Abre la selección de personajes (los héroes muertos salen en rojo y bloqueados)
    private void OpenCharacterSelector()
    {
        CharacterSelectorButton selector = FindObjectOfType<CharacterSelectorButton>(true);
        if (selector == null)
        {
            Debug.LogError("No se encontró CharacterSelectorButton.");
            return;
        }

        if (DeathUIManager.Instance != null) DeathUIManager.Instance.HideDeathScreen();
        selector.Open();
    }

    /// <summary>
    /// Al entrar con un héroe que ya murió para siempre: queda muerto y se pide elegir otro.
    /// No aplica penalización ni suelta objetos: eso ya pasó cuando murió.
    /// </summary>
    public void ResumeAsDead()
    {
        if (isDead) return;

        isDead = true;
        deathOptionsShown = false;
        layerBeforeDeath = gameObject.layer;
        PauseActions();
        gameObject.layer = LayerMask.NameToLayer("Dead");

        currentHealth = 0;
        healthBar.fillAmount = 0f;

        DeathSystem deathSystem = GetComponent<DeathSystem>();
        if (deathSystem != null) deathSystem.isDead = true;

        DeathFogEffect fog = FindObjectOfType<DeathFogEffect>();
        if (fog != null) fog.StartFogEffect();

        DeathAnimationController deathAnimation = GetComponentInChildren<DeathAnimationController>(true);
        if (deathAnimation != null) deathAnimation.PlayDeathAnimation();

        deathFailsafe = StartCoroutine(DeathScreenFailsafe());
        Debug.Log($"PERMADEATH: {gameObject.name} ya había muerto; hay que elegir otro héroe.");
    }

    /// <summary>Deja al héroe vivo y limpio. No lo mueve: de eso se encarga GameManager.</summary>
    public void ReviveFromDeath()
    {
        if (!isDead) return;

        if (deathFailsafe != null) StopCoroutine(deathFailsafe);
        deathFailsafe = null;

        isDead = false;
        deathOptionsShown = false;
        gameObject.layer = layerBeforeDeath;

        Collider col = GetComponent<Collider>();
        if (col != null) col.enabled = true;

        DeathSystem deathSystem = GetComponent<DeathSystem>();
        if (deathSystem != null) deathSystem.isDead = false; // permite volver a morir

        currentHealth = hp;
        currentMana = mana;
        healthBar.fillAmount = 1f;
        healthBar.color = Color.green;
        textMeshPro.color = Color.green;
        manaBar.fillAmount = 1f;

        DeathAnimationController deathAnimation = GetComponentInChildren<DeathAnimationController>(true);
        if (deathAnimation != null) deathAnimation.ResetDeath();

        ClearDeathVisuals();
        ResumeActions();
    }

    /// <summary>Quita sangre, niebla, zoom y pantalla de muerte.</summary>
    public void ClearDeathVisuals()
    {
        if (bloodEffectPanel != null)
        {
            // El panel queda activo (para poder volver a mostrarse), pero transparente
            Image panelImage = bloodEffectPanel.GetComponent<Image>();
            if (panelImage != null) panelImage.color = new Color(1f, 0f, 0f, 0f);

            BloodEffectController blood = bloodEffectPanel.GetComponent<BloodEffectController>();
            if (blood != null) blood.ResetEffect();
        }

        DeathFogEffect fog = FindObjectOfType<DeathFogEffect>();
        if (fog != null) fog.ClearFog();

        CinemachineZoomController zoom = FindObjectOfType<CinemachineZoomController>();
        if (zoom != null) zoom.ResetZoom();

        if (DeathUIManager.Instance != null) DeathUIManager.Instance.HideDeathScreen();
    }

    public void SaveNow()
    {
        if (SaveLoadSystem.Instance == null || GameManager.Instance == null) return;

        try
        {
            SaveLoadSystem.Instance.SetCurrentPlayer(this);
            SaveLoadSystem.Instance.SetServer(GameManager.Instance.serverName);
            SaveLoadSystem.Instance.SaveGame();
        }
        catch (Exception ex) { Debug.LogException(ex); }
    }

    

    public void ReceiveExp(int expAmount)
    {
        experience += expAmount;
        OnAddExperience?.Invoke(expAmount);

        Debug.Log("El personaje ha recibido " + expAmount + " puntos de experiencia. Total de experiencia: " + experience);
    }

    public void ApplyDeathPenalty()
    {
        OnDeathPenalty?.Invoke();
    }

    /// <summary>Resta XP total. La llama el héroe después de calcular la penalización.</summary>
    public void LoseExperience(int amount)
    {
        experience = Mathf.Max(0, experience - amount); // Evita números negativos
    }

    public int GetExperience()
    {
        return experience;
    }

    public void UpdateGear(GearItem newGearItem)
    {
        if (newGearItem == null)
        {
            // Remover el equipo del jugador
            gear.holder = null;
            gear.helmet = null;
            gear.armor = null;
            gear.legs = null;
            gear.boots = null;
            gear.weapon = null;
            gear.shield = null;
            gear.ring = null;
            gear.amulet = null;

            // Recalcular estadísticas del jugador
            CalculatePlayerStats();
            return;
        }

        // Determinar qué tipo de equipo es newGearItem y asignarlo apropiadamente
        switch (newGearItem.itemType)
        {
            case GearItem.ItemType.Holder:
                gear.holder = newGearItem;
                break;
            case GearItem.ItemType.Helmet:
                gear.helmet = newGearItem;
                break;
            case GearItem.ItemType.Armor:
                gear.armor = newGearItem;
                break;
            case GearItem.ItemType.Legs:
                gear.legs = newGearItem;
                break;
            case GearItem.ItemType.Boots:
                gear.boots = newGearItem;
                break;
            case GearItem.ItemType.Weapon:
                gear.weapon = newGearItem;
                break;
            case GearItem.ItemType.Shield:
                gear.shield = newGearItem;
                break;
            case GearItem.ItemType.Ring:
                gear.ring = newGearItem;
                break;
            case GearItem.ItemType.Amulet:
                gear.amulet = newGearItem;
                break;
            default:
                Debug.LogError("Unsupported gear type: " + newGearItem.itemType);
                return;
        }

        // Recalcular estadísticas del jugador
        CalculatePlayerStats();
    }

    private void CalculatePlayerStats()
    {
        ResetPlayerStats();
        AddLevelStats();

        AddGearStats(gear.holder);
        AddGearStats(gear.helmet);
        AddGearStats(gear.armor);
        AddGearStats(gear.legs);
        AddGearStats(gear.boots);
        AddGearStats(gear.weapon);
        AddGearStats(gear.shield);
        AddGearStats(gear.ring);
        AddGearStats(gear.amulet);
    }

    public void SetLevelBonus(HeroStatBonus bonus)
    {
        levelBonus = bonus;
        if (gear == null) gear = new PlayerGear();
        CalculatePlayerStats();
    }

    private void AddLevelStats()
    {
        if (levelBonus == null) return;

        hp += levelBonus.hp;
        mana += levelBonus.mana;
        movementSpeed += levelBonus.movementSpeed;
        criticalChance += levelBonus.criticalChance;
        criticalBonus += levelBonus.criticalBonus;
        physicalAttack += levelBonus.physicalAttack;
        demonAttack += levelBonus.demonAttack;
        hollyAttack += levelBonus.hollyAttack;
        physicalDefense += levelBonus.physicalDefense;
        demonDefense += levelBonus.demonDefense;
        hollyDefense += levelBonus.hollyDefense;
        weight += levelBonus.weight;
    }

    private void ResetPlayerStats()
    {
        hp = initialHp;
        mana = initialMana;
        movementSpeed = initialMovementSpeed;
        criticalChance = initialCriticalChance;
        criticalBonus = initialCriticalBonus;
        physicalAttack = initialPhysicalAttack;
        demonAttack = initialDemonAttack;
        hollyAttack = initialHollyAttack;
        physicalDefense = initialPhysicalDefense;
        demonDefense = initialDemonDefense;
        hollyDefense = initialHollyDefense;
        weight = initialWeight;
        hpRegen = initialHpRegen;
        manaRegen = initialManaRegen;
        effectDuration = initialEffectDuration;
    }

    private void AddGearStats(GearItem gearItem)
    {
        if (gearItem != null)
        {
            hp += gearItem.hp;
            mana += gearItem.mana;
            movementSpeed += gearItem.movementSpeed;
            criticalChance += gearItem.criticalChance;
            criticalBonus += gearItem.criticalBonus;
            physicalAttack += gearItem.physicalAttack;
            demonAttack += gearItem.demonAttack;
            hollyAttack += gearItem.hollyAttack;
            physicalDefense += gearItem.physicalDefense;
            demonDefense += gearItem.demonDefense;
            hollyDefense += gearItem.hollyDefense;
            weight += gearItem.weight;
            hpRegen += gearItem.hpRegen;
            manaRegen += gearItem.manaRegen;
            effectDuration += gearItem.effectDuration;
        }
    }

    private void ConsumeHealthPotion()
    {
        GearItem smallHealthPotion = inventory.GetGearItemByName("Small Health Potion");
        GearItem mediumHealthPotion = inventory.GetGearItemByName("Medium Health Potion");
        GearItem bigHealthPotion = inventory.GetGearItemByName("Big Health Potion");
        GearItem greatHealthPotion = inventory.GetGearItemByName("Great Health Potion");
        GearItem ultimateHealthPotion = inventory.GetGearItemByName("Ultimate Health Potion");

        if (smallHealthPotion != null && inventory.HasItem(smallHealthPotion))
        {
            inventory.UseItem(smallHealthPotion);
            Heal(20);
        }
        else if (mediumHealthPotion != null && inventory.HasItem(mediumHealthPotion))
        {
            inventory.UseItem(mediumHealthPotion);
            Heal(75);
        }
        else if (bigHealthPotion != null && inventory.HasItem(bigHealthPotion))
        {
            inventory.UseItem(bigHealthPotion);
            Heal(250);
        }
        else if (greatHealthPotion != null && inventory.HasItem(greatHealthPotion))
        {
            inventory.UseItem(greatHealthPotion);
            Heal(800);
        }
        else if (ultimateHealthPotion != null && inventory.HasItem(ultimateHealthPotion))
        {
            inventory.UseItem(ultimateHealthPotion);
            Heal(1500);
        }
        else
        {
            Debug.Log("You don't have any Health Potion");
        }
    }

    private void ConsumeManaPotion()
    {
        GearItem smallManaPotion = inventory.GetGearItemByName("Small Mana Potion");
        GearItem mediumManaPotion = inventory.GetGearItemByName("Medium Mana Potion");
        GearItem bigManaPotion = inventory.GetGearItemByName("Big Mana Potion");
        GearItem greatManaPotion = inventory.GetGearItemByName("Great Mana Potion");
        GearItem ultimateManaPotion = inventory.GetGearItemByName("Ultimate Mana Potion");

        if (smallManaPotion != null && inventory.HasItem(smallManaPotion))
        {
            inventory.UseItem(smallManaPotion);
            HealMana(20);
        }
        else if (mediumManaPotion != null && inventory.HasItem(mediumManaPotion))
        {
            inventory.UseItem(mediumManaPotion);
            HealMana(75);
        }
        else if (bigManaPotion != null && inventory.HasItem(bigManaPotion))
        {
            inventory.UseItem(bigManaPotion);
            HealMana(250);
        }
        else if (greatManaPotion != null && inventory.HasItem(greatManaPotion))
        {
            inventory.UseItem(greatManaPotion);
            HealMana(800);
        }
        else if (ultimateManaPotion != null && inventory.HasItem(ultimateManaPotion))
        {
            inventory.UseItem(ultimateManaPotion);
            HealMana(1500);
        }
        else
        {
            Debug.Log("You don't have any Mana Potion");
        }
    }

    public void SetupLocalPlayer()
    {
        Debug.Log("Player(423).SetupLocalPlayer() called.");
        GameManager.Instance.SetupSceneForPlayer(this);
        // Se quita antes de agregar: esta función puede llamarse varias veces y solo debe quedar UNA suscripción
        SceneManager.sceneLoaded -= GameManager.Instance.OnSceneLoaded;
        SceneManager.sceneLoaded += GameManager.Instance.OnSceneLoaded;

        if (gear == null)
        {
            gear = new PlayerGear();
        }
        gearItemManager = FindObjectOfType<GearItemManager>();

        CalculatePlayerStats();

        gear.OnEquipmentChanged -= CalculatePlayerStats;
        gear.OnEquipmentChanged += CalculatePlayerStats;
    }

    public override void Spawned()
    {
        Debug.Log("Player(445).Spawned() called. " + gameObject.name + " Spawned.");
        if (HasStateAuthority)
        {
            sceneIndex = 1; // solo el dueño escribe datos de red
            LogNameLabels();
        }
        DontDestroyOnLoad(gameObject);
        transform.SetParent(GameManager.Instance.characterHolder);

        StartCoroutine(FindClient());
        
        RpcUpdatePlayers();
    }

    IEnumerator FindClient()
    {
        if (GetComponent<NetworkObject>().HasStateAuthority)
        {
            Debug.Log("Player(461).FindClient() called.");
        }

        while (true)
        {
            foreach (Client c in GameManager.Instance.clients)
            {
                if(c.GetComponent<NetworkObject>().Id == clientId)
                {
                    client = c;
                    c.SetActivePlayer(this);
                    //RpcUpdatePlayers();
                    yield break;
                }
            }
            yield return null;
        }
    }

    [Rpc(RpcSources.All, RpcTargets.All)]
    public void RpcUpdatePlayers()
    {
        if (GetComponent<NetworkObject>().HasStateAuthority)
        {
            Debug.Log("Player(485).RpcUpdatePlayers() called.");
        }
        
        GameManager.Instance.DeactivatePlayersInScene();
    }

    // ------------------------------------------------------------------
    // Chat (ver ChatSystem.cs)
    // ------------------------------------------------------------------

    /// <summary>Nombre que ven los demás jugadores. Para el chat.</summary>
    public string ChatName()
    {
        string n = NetName.ToString();
        if (string.IsNullOrEmpty(n)) n = LimitName(playerName);
        return n;
    }

    /// <summary>Lo llama el dueño del héroe; le llega a todos. Cada cliente decide si lo muestra.</summary>
    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RpcChatSay(string message)
    {
        ChatSystem.PlayerSaid(this, message);
    }

        /// <summary>Susurro: le llega a todos, pero solo lo muestra el jugador con ese nombre.</summary>
    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    public void RpcChatWhisper(string targetName, string message)
    {
        ChatSystem.WhisperReceived(this, targetName, message);
    }

    public void PlayerVerification()
    {
        Debug.Log($"Player Verification: \n" +
                  $"gameObject.name: {gameObject.name}\n");
        Debug.Log("Player Verification: ✔️ Success");
    }
}

[System.Serializable]
public class PlayerGear
{
    public GearItem holder;
    public GearItem helmet;
    public GearItem armor;
    public GearItem legs;
    public GearItem boots;
    public GearItem weapon;
    public GearItem shield;
    public GearItem ring;
    public GearItem amulet;

    public PlayerGear()
    {
        // Inicializar todos los campos en null o en un estado vacío
        holder = null;
        helmet = null;
        armor = null;
        legs = null;
        boots = null;
        weapon = null;
        shield = null;
        ring = null;
        amulet = null;
    }

    public event Action OnEquipmentChanged;

    public void EquipmentChanged()
    {
        if (OnEquipmentChanged != null)
        {
            OnEquipmentChanged.Invoke();
        }
    }
}