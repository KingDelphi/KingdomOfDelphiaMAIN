using UnityEngine;
using System.Collections;
using TMPro;
using System;

public class Esqueletico : MonoBehaviour, IHeroXp
{
    public string characterName = "Esqueletico";
    public int maxLevel = 10;
    public int unlockNextCharacterLevel = 10;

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

    private float throwHammerTimer = 0f;
    private GameObject throwHammerTextObject;
    public GameObject throwHammerTextPrefab;

    [SerializeField]
    private GameObject particleSystem1;

    [SerializeField]
    private GameObject particleSystem2;

    [SerializeField]
    private GameObject particleSystem3;

    public int[] experienceRequiredPerLevel = {
        10, 30, 60, 100, 150, 210, 280, 360, 450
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

        // Suscribirse al evento OnAddExperience del script Player
        player.OnAddExperience += AddExperience;
        player.OnDeathPenalty += HandleDeathPenalty;

        CheckUnlock();
    }

    private void Update()
    {
        if (!progressResolved) LoadProgress();

        // Obtener la experiencia actual del script "Player" y hacer lo que sea necesario con ella
        if (player != null)
        {
            int playerExperience = player.experience;
            // Realiza las acciones necesarias con la experiencia del jugador obtenida
        }

        // Throw Hammer
        if (TypingGate.KeyDown(KeyCode.Alpha1) && throwHammerTimer <= 0)
        {
            PlayerAttack playerAttack = GetComponent<PlayerAttack>();
            if (playerAttack.selectedMonster != null)
            {
                ThrowHammer();
            }
        }

        // Actualizar el temporizador de cooldown de Eat Meat
        if (throwHammerTimer > 0f)
        {
            throwHammerTimer -= Time.deltaTime;

            if (throwHammerTimer <= 0f)
            {
                Debug.Log("El cooldown de Throw Hammer ha finalizado.");
            }
        }
    }

    private void ThrowHammer()
    {
        // Obtener el componente Player del jugador
        Player player = GetComponent<Player>();
        PlayerAttack playerAttack = GetComponent<PlayerAttack>();

        if (player.currentMana >= 4)
        {
            player.ConsumeMana(4);
        }
        else
        {
            return;
        }
        
        if (throwHammerTimer > 0f)
        {
            Debug.Log("¡Throw Hammer aún está en cooldown!");
            return;
        }

        // Llamar al método PerformAttack
        playerAttack.PerformAttack();

        // Establecer el cooldown de Throw Hammer a 6 segundos
        throwHammerTimer = 6f;

        Debug.Log("¡Throw Hammer ha sido utilizado! Esqueletico golpea a su oponente.");

        StartCoroutine(ResetThrowHammerCooldown());

        // Calcular la posición vertical del texto de nivel por encima del personaje
            Vector3 characterHeight = player.transform.localScale;
            float yOffset = characterHeight.y;
            Vector3 throwHammerTextPosition = player.transform.position + Vector3.up * yOffset + new Vector3(0f, 2.5f, 0f);

            // Instanciar el objeto de texto de nivel y almacenar la referencia en lvlTextObject
            throwHammerTextObject = Instantiate(throwHammerTextPrefab, throwHammerTextPosition, Quaternion.identity);

            // Obtener el componente TextMeshPro del objeto de texto de nivel
            TextMeshPro throwHammerText = throwHammerTextObject.GetComponent<TextMeshPro>();

            // Establecer el color del texto de nivel
            throwHammerText.color = Color.red;

            // Mostrar el nivel en el texto
            throwHammerText.text = ("Chipote Chillon!");

            // Iniciar la corutina para animar la posición vertical del texto de nivel durante 1 segundo
            StartCoroutine(MoveThrowHammerText(throwHammerTextObject, throwHammerTextPosition + Vector3.up));
    }

    private IEnumerator ResetThrowHammerCooldown()
    {
        yield return new WaitForSeconds(throwHammerTimer);

        Debug.Log("El cooldown de Throw Hammer ha finalizado.");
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

            UpdateLevel();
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

    // Un desbloqueo es un logro: cuenta el nivel MÁS ALTO alcanzado, no el actual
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

    private IEnumerator MoveThrowHammerText(GameObject throwHammerTextObject, Vector3 targetPosition)
    {
        float elapsedTime = 0f;
        float duration = .8f;
        Vector3 initialPosition = throwHammerTextObject.transform.position;

        while (elapsedTime < duration && throwHammerTextObject != null) // Verificar si el objeto aún existe
        {
            elapsedTime += Time.deltaTime;
            float t = elapsedTime / duration;
            throwHammerTextObject.transform.position = Vector3.Lerp(initialPosition, targetPosition, t);
            yield return null;
        }

        // Destruir el objeto clonado después de 1 segundo
        if (throwHammerTextObject != null)
        {
            Destroy(throwHammerTextObject, .8f);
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