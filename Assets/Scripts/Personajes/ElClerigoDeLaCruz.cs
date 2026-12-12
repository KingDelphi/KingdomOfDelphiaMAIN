using UnityEngine;
using System.Collections;
using TMPro;
using System;

public class ElClerigoDeLaCruz : MonoBehaviour, IHeroXp
{
    public string characterName = "El Clerigo de la Cruz";
    public int maxLevel = 25;
    public int unlockNextCharacterLevel = 25;

    // Probabilidad y rangos de aumento para cada estadística
    public StatIncreaseSettingsInt hpIncreaseSettings;
    public StatIncreaseSettingsInt manaIncreaseSettings;
    public StatIncreaseSettingsFloat movementSpeedIncreaseSettings;
    public StatIncreaseSettingsFloat criticalChanceIncreaseSettings;
    public StatIncreaseSettingsFloat criticalBonusIncreaseSettings;
    public StatIncreaseSettingsInt physicalAttackIncreaseSettings;
    public StatIncreaseSettingsInt demonAttackIncreaseSettings;
    public StatIncreaseSettingsInt hollyAttackIncreaseSettings;
    public StatIncreaseSettingsInt physicalDefenseIncreaseSettings;
    public StatIncreaseSettingsInt demonDefenseIncreaseSettings;
    public StatIncreaseSettingsInt hollyDefenseIncreaseSettings;
    public StatIncreaseSettingsFloat weightIncreaseSettings;
    public StatIncreaseSettingsInt hpRegenIncreaseSettings;
    public StatIncreaseSettingsInt manaRegenIncreaseSettings;
    public StatIncreaseSettingsFloat effectDurationIncreaseSettings;


    private Player player; // Referencia al script "Player"

    public GameObject nextCharacter;

    private GameObject lvlTextObject;
    public GameObject lvlTextPrefab;

    public Animator animator;

    private float littlePrayerTimer = 0f;
    private GameObject littlePrayerTextObject;
    public GameObject littlePrayerTextPrefab;

    [SerializeField]
    private GameObject particleSystem1;

    [SerializeField]
    private GameObject particleSystem2;

    [SerializeField]
    private GameObject particleSystem3;

    public int[] experienceRequiredPerLevel = {
        100, 200, 400, 800, 1500, 2600, 4200, 6400, 9300, 13000, 17600, 23200, 29900, 37800,
        47000, 57600, 69700, 83400, 98800, 116000, 135100, 156200, 179400, 204800
    };

    private int currentLevel = 1;
    private int currentExperience = 0;

    // Guardado de nivel y XP (ver HeroProgress.cs)
    private HeroProgress progress;
    private bool progressResolved;

    public int GetLevel()
    {
        return currentLevel;
    }

    // Para la barra de experiencia (XpHud): XP dentro del nivel actual y XP para el siguiente
    public int XpInLevel { get { return currentExperience; } }
    public int XpForNextLevel
    {
        get
        {
            if (currentLevel >= maxLevel || experienceRequiredPerLevel == null) return 0;
            int i = currentLevel - 1;
            return (i >= 0 && i < experienceRequiredPerLevel.Length) ? experienceRequiredPerLevel[i] : 0;
        }
    }

    private void UpdateLevel()
    {
        player.SetLevel(GetLevel());
    }

    private void Start()
    {
        player = GetComponent<Player>(); // El Player de ESTE personaje (no el primero de la escena)
        if (player == null)
        {
            Debug.LogError(characterName + ": falta el componente Player en este GameObject.");
            return;
        }

        // Ritmo de progresión central (ver HeroProgression.cs): pisa maxLevel, desbloqueo y tabla de XP
        HeroProgression.Apply(characterName, ref maxLevel, ref unlockNextCharacterLevel, ref experienceRequiredPerLevel);

        // Primero se recupera lo guardado y después se escucha la XP nueva
        LoadProgress();
        UpdateLevel();

        player.OnAddExperience += AddExperience;
        player.OnDeathPenalty += HandleDeathPenalty;
    }

    private void Update()
    {
        if (!progressResolved) LoadProgress();

        // Little Prayer
        if (TypingGate.KeyDown(KeyCode.Alpha1) && littlePrayerTimer <= 0)
        {
            LittlePrayer();
        }

        // Actualizar el temporizador de cooldown de Zombie Breath
        if (littlePrayerTimer > 0f)
        {
            littlePrayerTimer -= Time.deltaTime;

            if (littlePrayerTimer <= 0f)
            {
                Debug.Log("El cooldown de Little Prayer ha finalizado.");
            }
        }
    }

    private void LittlePrayer()
    {
        // Obtener el componente Player del jugador
        Player player = GetComponent<Player>();
        PlayerAttack playerAttack = GetComponent<PlayerAttack>();

        if (player.currentMana >= 12 && playerAttack.selectedMonster != null)
        {
            player.ConsumeMana(12);
        }
        else
        {
            return;
        }

        if (littlePrayerTimer > 0f)
        {
            Debug.Log("Little Prayer aún está en cooldown!");
            return;
        }

        // Obtener todos los objetos con la etiqueta "Monster" en la escena
        GameObject[] players = GameObject.FindGameObjectsWithTag("Player");

        // Realizar el ataque a cada jugador en el rango
        foreach (GameObject playerObject in players)
        {
            if (playerObject != null)
            {
                float distanceToEnemy = Vector3.Distance(player.transform.position, playerObject.transform.position);
                if (distanceToEnemy <= playerAttack.attackRange)
                {
                    Debug.Log("Jugador seleccionado: " + player.name);
                    LittlePrayerAttack(playerObject.gameObject);
                }
            }
        }

        // Establecer el cooldown de Little Prayer a 6 segundos
        littlePrayerTimer = 6f;

        Debug.Log("Little Prayer ha sido utilizado! El Clerigo de la Cruz cura a su alrededor.");

        StartCoroutine(ResetLittlePrayerCooldown());

        // Calcular la posición vertical del texto de nivel por encima del personaje
            Vector3 characterHeight = player.transform.localScale;
            float yOffset = characterHeight.y;
            Vector3 littlePrayerTextPosition = player.transform.position + Vector3.up * yOffset + new Vector3(0f, 2.5f, 0f);

            // Instanciar el objeto de texto de nivel y almacenar la referencia en lvlTextObject
            littlePrayerTextObject = Instantiate(littlePrayerTextPrefab, littlePrayerTextPosition, Quaternion.identity);

            // Obtener el componente TextMeshPro del objeto de texto de nivel
            TextMeshPro littlePrayerText = littlePrayerTextObject.GetComponent<TextMeshPro>();

            // Establecer el color del texto de nivel
            littlePrayerText.color = Color.green;

            // Mostrar el nivel en el texto
            littlePrayerText.text = ("¡Aleluya!");

            // Iniciar la corutina para animar la posición vertical del texto de nivel durante 1 segundo
            StartCoroutine(MoveLittlePrayerText(littlePrayerTextObject, littlePrayerTextPosition + Vector3.up));
    }

    private void LittlePrayerAttack(GameObject playerObject)
    {
        Player player = playerObject.GetComponent<Player>();
        if (player != null)
        {
            player.Heal(20);
            
        }
        else
        {
            Debug.Log("El jugador es nulo. No se puede realizar el ataque.");
        }
    }

    private IEnumerator ResetLittlePrayerCooldown()
    {
        yield return new WaitForSeconds(littlePrayerTimer);

        Debug.Log("El cooldown de Little Prayer ha finalizado.");
    }

    private void HandleLevelUp(int level)
    {
        Debug.Log("HandleLevelUp succesfully called. DEBERIA MOSTRAR EL TEXTO DE QUE CEREBRITO SUBIO DE LVL!!!");
        if ((level > (currentLevel - 1)) && level <= maxLevel)
        {
            currentLevel = level;

            // Stats según nivel + ADN (ver HeroGrowth.cs): sin tiradas, sin reroll
            ApplyLevelStats();
            player.currentHealth = player.hp;
            player.Heal(0);     // refresca la barra de vida
            player.HealMana(0); // refresca la barra de maná

            CheckUnlock();

            // Calcular la posición vertical del texto de nivel por encima del personaje
            Vector3 characterHeight = player.transform.localScale;
            float yOffset = characterHeight.y;
            Vector3 lvlTextPosition = player.transform.position + Vector3.up * yOffset + new Vector3(0f, 2.5f, 0f);

            // Instanciar el objeto de texto de nivel y almacenar la referencia en lvlTextObject
            lvlTextObject = Instantiate(lvlTextPrefab, lvlTextPosition, Quaternion.identity);

            // Obtener el componente TextMeshPro del objeto de texto de nivel
            TextMeshPro lvlText = lvlTextObject.GetComponent<TextMeshPro>();

            // Establecer el color del texto de nivel
            lvlText.color = Color.white;

            // Mostrar el nivel en el texto
            lvlText.text = (characterName + " reached level " + currentLevel + "!");

            // Iniciar la corutina para animar la posición vertical del texto de nivel durante 1 segundo
            StartCoroutine(MoveLvlText(lvlTextObject, lvlTextPosition + Vector3.up));

            UpdateLevel(); // muestra el nivel nuevo en la etiqueta y en la selección
        }
    }

    public void AddExperience(int experience)
    {
        Debug.Log("AddExperience succesfully called.");
        LoadProgress(); // por si todavía no se había cargado
        currentExperience += experience;

        try
        {
            CheckLevelUp();
        }
        finally
        {
            // Se guarda en cada cambio de XP (también al morir), aunque fallara un efecto visual
            SaveProgress();
        }
    }

    // El desbloqueo real lo hace HeroUnlocks cuando HeroProgress guarda el nivel más alto.
    // Aquí solo se enciende el objeto "nextCharacter" si este héroe tiene uno asignado (como antes).
    private void CheckUnlock()
    {
        int highestLevel = progress != null ? Mathf.Max(progress.HighestLevel, currentLevel) : currentLevel;

        if (highestLevel >= unlockNextCharacterLevel && nextCharacter != null)
        {
            nextCharacter.SetActive(true);
        }
    }

    private void HandleDeathPenalty()
    {
        if (!player.HasStateAuthority) return; // solo el dueño del héroe aplica su penalización
        LoadProgress(); // por si todavía no se había cargado

        int levelBefore = currentLevel;
        int lost = HeroDeathPenalty.Apply(experienceRequiredPerLevel, maxLevel, ref currentLevel, ref currentExperience);
        player.LoseExperience(lost);

        // Primero se guarda y después van los efectos. true = aquí sí se permite bajar de nivel
        if (progress != null) progress.Save(currentLevel, currentExperience, true);

        Debug.Log("MUERTE: " + characterName + " perdió " + lost + " XP | nivel " + levelBefore + " -> " + currentLevel +
                  " | XP del nivel " + currentExperience);

        if (currentLevel < levelBefore)
        {
            UpdateLevel();
            ApplyLevelStats();
            player.currentHealth = Mathf.Min(player.currentHealth, player.hp);
            player.currentMana = Mathf.Min(player.currentMana, player.mana);
            player.Heal(0);
            player.HealMana(0);
            ShowLevelDownText();
        }
    }

    private void ShowLevelDownText()
    {
        if (lvlTextPrefab == null) return;

        Vector3 textPosition = player.transform.position + Vector3.up * player.transform.localScale.y + new Vector3(0f, 2.5f, 0f);
        GameObject textObject = Instantiate(lvlTextPrefab, textPosition, Quaternion.identity);

        TextMeshPro text = textObject.GetComponent<TextMeshPro>();
        if (text != null)
        {
            text.color = Color.red;
            text.text = characterName + " dropped to level " + currentLevel + "!";
        }

        StartCoroutine(MoveLvlText(textObject, textPosition + Vector3.up));
    }

    private void LoadProgress()
    {
        if (progressResolved || player == null) return;

        progressResolved = HeroProgress.TryLoad(player, ref currentLevel, ref currentExperience, out progress);
        if (!progressResolved) return;

        UpdateLevel();

        if (progress != null)
        {
            ApplyLevelStats();

            // El héroe aparece con vida y maná completos
            player.currentHealth = player.hp;
            player.currentMana = player.mana;
            player.Heal(0);
            player.HealMana(0);

            CheckUnlock();
        }
    }

    private void ApplyLevelStats()
    {
        HeroGrowth.ApplyTo(player, currentLevel);
    }

    private void SaveProgress()
    {
        if (progress != null) progress.Save(currentLevel, currentExperience);
    }

    private void OnDestroy()
    {
        // Un héroe ya destruido no debe recibir XP ni sobrescribir el guardado
        if (!ReferenceEquals(player, null))
        {
            player.OnAddExperience -= AddExperience;
            player.OnDeathPenalty -= HandleDeathPenalty;
        }
        progress = null;
    }

    private void CheckLevelUp()
    {
        Debug.Log("CheckLevelUp succesfully called.");
        while (currentLevel < maxLevel && currentExperience >= experienceRequiredPerLevel[currentLevel - 1])
        {
            LevelUp();
        }
    }

    private void LevelUp()
    {
        Debug.Log("LevelUp succesfully called.");
        currentExperience -= experienceRequiredPerLevel[currentLevel - 1];
        currentLevel++;
        HandleLevelUp(currentLevel);

        Debug.Log("¡" + characterName + " ha subido de nivel al nivel " + currentLevel + "!");
        // Activar las animaciones de Particle System
            particleSystem1.SetActive(true);
            particleSystem2.SetActive(true);
            particleSystem3.SetActive(true);

            // Obtener los componentes ParticleSystem de los GameObjects
            ParticleSystem ps1 = particleSystem1.GetComponent<ParticleSystem>();
            ParticleSystem ps2 = particleSystem2.GetComponent<ParticleSystem>();
            ParticleSystem ps3 = particleSystem3.GetComponent<ParticleSystem>();

            // Reproducir las animaciones de los sistemas de partículas
            ps1.Play();
            ps2.Play();
            ps3.Play();

            // Iniciar una corrutina para desactivar las animaciones después de cierto tiempo
            StartCoroutine(DeactivateParticleSystems());
    }

    private IEnumerator MoveLvlText(GameObject lvlTextObject, Vector3 targetPosition)
    {
        float elapsedTime = 0f;
        float duration = .8f;
        Vector3 initialPosition = lvlTextObject.transform.position;

        while (elapsedTime < duration && lvlTextObject != null) // Verificar si el objeto aún existe
        {
            elapsedTime += Time.deltaTime;
            float t = elapsedTime / duration;
            lvlTextObject.transform.position = Vector3.Lerp(initialPosition, targetPosition, t);
            yield return null;
        }

        // Destruir el objeto clonado después de 1 segundo
        if (lvlTextObject != null)
        {
            Destroy(lvlTextObject, .8f);
        }
    }

    private IEnumerator MoveLittlePrayerText(GameObject littlePrayerTextObject, Vector3 targetPosition)
    {
        float elapsedTime = 0f;
        float duration = .8f;
        Vector3 initialPosition = littlePrayerTextObject.transform.position;

        while (elapsedTime < duration && littlePrayerTextObject != null) // Verificar si el objeto aún existe
        {
            elapsedTime += Time.deltaTime;
            float t = elapsedTime / duration;
            littlePrayerTextObject.transform.position = Vector3.Lerp(initialPosition, targetPosition, t);
            yield return null;
        }

        // Destruir el objeto clonado después de 1 segundo
        if (littlePrayerTextObject != null)
        {
            Destroy(littlePrayerTextObject, .8f);
        }
    }

    private IEnumerator DeactivateParticleSystems()
    {
        yield return new WaitForSeconds(2f);

        // Verificar si el componente ParticleSystem está presente antes de desactivar las animaciones
        if (particleSystem1.TryGetComponent<ParticleSystem>(out ParticleSystem ps1))
        {
            ps1.Stop();
            particleSystem1.SetActive(false);
        }

        if (particleSystem2.TryGetComponent<ParticleSystem>(out ParticleSystem ps2))
        {
            ps2.Stop();
            particleSystem2.SetActive(false);
        }

        if (particleSystem3.TryGetComponent<ParticleSystem>(out ParticleSystem ps3))
        {
            ps3.Stop();
            particleSystem3.SetActive(false);
        }
    }
}