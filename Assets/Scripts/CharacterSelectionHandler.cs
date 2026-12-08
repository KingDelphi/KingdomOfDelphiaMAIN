using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
using TMPro;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

public class CharacterSelectionHandler : MonoBehaviour
{
    public static CharacterSelectionHandler Instance { get; private set; }
    private Dictionary<string, GameObject> characterImages = new Dictionary<string, GameObject>();
    private Dictionary<int, GameObject> characterShadows = new Dictionary<int, GameObject>();
    private Dictionary<int, Color> originalShadowColors = new Dictionary<int, Color>(); // color de cada silueta antes de marcarla en rojo

    // Life Scroll: panel de confirmacion que se crea por codigo (no hay que armar nada en la escena)
    private GameObject revivePanel;
    private TextMeshProUGUI reviveText;
    private Button reviveConfirmButton;
    private Button reviveCloseButton;
    private TextMeshProUGUI reviveCloseLabel;
    private string pendingHero;
    private bool reviveBusy;

    private void Awake()
    {
        if (Instance == null)
            Instance = this;
        else
        {
            Destroy(gameObject);
            return;
        }

        InitializeCharacterReferences();
    }

    /// <summary>Marca en rojo y bloquea a todos los héroes guardados como muertos para siempre.</summary>
    public static void RefreshFromSave()
    {
        CharacterSelectionHandler handler = Instance != null ? Instance : FindObjectOfType<CharacterSelectionHandler>(true);
        if (handler == null)
        {
            Debug.LogWarning("CharacterSelectionHandler no encontrado: no se pueden marcar los héroes muertos.");
            return;
        }

        if (!handler.gameObject.activeSelf) handler.gameObject.SetActive(true); // su Awake lo registra como Instance
        handler.ApplyDeadHeroes();
    }

    private void ApplyDeadHeroes()
    {
        if (GameManager.Instance == null) return;

        InitializeCharacterReferences(); // vuelve a leer el canvas por si cambió

        // Primero los desbloqueos: los héroes desbloqueables se ven a color solo si ya se ganaron
        HeroUnlocks.SyncFromProgress();
        ApplyUnlockedHeroes();

        if (!GameManager.Instance.isPermadeath) return;

        foreach (string hero in CharacterToShadowMap.Keys)
        {
            if (HeroPermadeath.IsDead(hero)) ApplyDeadVisual(hero);
        }
    }

    /// <summary>
    /// Héroes desbloqueables: bloqueado = solo la silueta (la imagen a color apagada);
    /// desbloqueado = la imagen a color encima de la silueta.
    /// Solo toca a los héroes de las reglas de HeroUnlocks; los demás quedan como están.
    /// </summary>
    private void ApplyUnlockedHeroes()
    {
        foreach (string hero in HeroUnlocks.UnlockableHeroes())
        {
            if (!characterImages.TryGetValue(hero, out GameObject image) || image == null)
            {
                Debug.LogWarning("Selección: no se encontró la imagen a color de '" + hero + "'.");
                continue;
            }

            bool unlocked = HeroUnlocks.IsUnlocked(hero);
            if (image.activeSelf != unlocked) image.SetActive(unlocked);

            // Al desbloquearse la silueta vuelve a su color normal (si antes estaba en rojo por permadeath en otro servidor)
            if (unlocked && originalShadowColors.Count > 0)
                RestoreShadowColor(hero);
        }
    }

    private void RestoreShadowColor(string hero)
    {
        int shadowID = GetShadowID(hero);
        if (!characterShadows.TryGetValue(shadowID, out GameObject shadow)) return;
        if (!originalShadowColors.TryGetValue(shadowID, out Color color)) return;

        Image shadowImage = shadow.GetComponent<Image>();
        if (shadowImage != null) shadowImage.color = color;
    }

    private void InitializeCharacterReferences()
    {
        characterImages.Clear();
        characterShadows.Clear();

        // GameObject.Find no encuentra objetos apagados: se parte del botón de selección
        Transform canvasTransform = null;
        CharacterSelectorButton selector = FindObjectOfType<CharacterSelectorButton>(true);
        if (selector != null && selector.characterSelectionCanvas != null)
            canvasTransform = selector.characterSelectionCanvas.transform;
        if (canvasTransform == null)
            canvasTransform = GameObject.Find("CharacterSelectorCanvas")?.transform;

        if (canvasTransform == null)
        {
            Debug.LogError("CharacterSelectorCanvas no encontrado.");
            return;
        }

        foreach (Transform child in canvasTransform)
        {
            if (child.name.StartsWith("Character ("))
            {
                if (int.TryParse(child.name.Replace("Character (", "").Replace(")", ""), out int id))
                {
                    characterShadows[id] = child.gameObject;

                    Image shadowImage = child.GetComponent<Image>();
                    if (shadowImage != null && !originalShadowColors.ContainsKey(id))
                        originalShadowColors[id] = shadowImage.color;
                }
            }
            else
            {
                characterImages[child.name] = child.gameObject;

                // También por el nombre del héroe, por si el objeto se llama distinto
                CharacterInformation info = child.GetComponent<CharacterInformation>();
                if (info != null && !string.IsNullOrEmpty(info.characterName))
                    characterImages[info.characterName] = child.gameObject;
            }
        }
    }

    public void HandlePermaDeath(string characterName)
    {
        this.gameObject.SetActive(true);
        ApplyDeadVisual(characterName);
    }

    private void ApplyDeadVisual(string characterName)
    {
        // Desactivar la imagen del personaje
        if (characterImages.TryGetValue(characterName, out GameObject characterImage))
        {
            characterImage.SetActive(false);
        }

        // Buscar un índice correspondiente (ejemplo: si Cerebrito es el #124)
        int shadowID = GetShadowID(characterName);
        if (characterShadows.TryGetValue(shadowID, out GameObject shadow))
        {
            Image shadowImage = shadow.GetComponent<Image>();
            if (shadowImage != null)
            {
                shadowImage.color = Color.red;
                MakeRevivable(shadow, shadowImage, characterName);
            }
        }

        Debug.Log($"PermaDeath aplicado a {characterName} (Sombra {shadowID})");
    }

    // ------------------------------------------------------------------
    // Life Scroll: tocar un heroe en rojo para revivirlo
    // ------------------------------------------------------------------

    private void MakeRevivable(GameObject shadow, Image shadowImage, string heroName)
    {
        if (!CharacterToShadowMap.ContainsKey(heroName)) return; // todos los heroes se pueden revivir (el costo lo decide el servidor)

        shadowImage.raycastTarget = true;
        Button button = shadow.GetComponent<Button>();
        if (button == null) button = shadow.AddComponent<Button>();
        button.transition = Selectable.Transition.None; // para que no cambie el rojo
        button.targetGraphic = shadowImage;
        button.onClick.RemoveAllListeners();
        string hero = heroName;
        button.onClick.AddListener(() => OnDeadHeroClicked(hero));
    }

    private void ApplyAliveVisual(string heroName)
    {
        if (characterImages.TryGetValue(heroName, out GameObject image) && image != null)
        {
            bool shouldShow = !HeroUnlocks.UnlockableHeroes().Contains(heroName) || HeroUnlocks.IsUnlocked(heroName);
            image.SetActive(shouldShow);
        }

        int shadowID = GetShadowID(heroName);
        if (characterShadows.TryGetValue(shadowID, out GameObject shadow) && shadow != null)
        {
            RestoreShadowColor(heroName);
            Button button = shadow.GetComponent<Button>();
            if (button != null) Destroy(button);
        }
    }

    private void OnDeadHeroClicked(string heroName)
    {
        if (reviveBusy) return;
        pendingHero = heroName;
        EnsureRevivePanel();
        revivePanel.SetActive(true);
        revivePanel.transform.SetAsLastSibling();
        reviveConfirmButton.gameObject.SetActive(false);
        SetCloseLabel("Close");
        reviveText.text = heroName + "\nChecking your Life Scrolls...";
        StartCoroutine(LoadScrollInfo(heroName));
    }

    private IEnumerator LoadScrollInfo(string heroName)
    {
        bool ok = false; int balance = 0; string expiry = "";
        yield return LifeScrollApi.GetInfo((o, b, e) => { ok = o; balance = b; expiry = e; });
        bool costOk = false; int cost = 1;
        if (ok) yield return LifeScrollApi.GetCost(heroName, (o, c) => { costOk = o; cost = c; });

        if (pendingHero != heroName || !revivePanel.activeSelf) yield break;

        if (!ok || !costOk)
        {
            reviveText.text = heroName + "\nCould not reach the server. Please try again.";
        }
        else if (balance < cost)
        {
            reviveText.text = heroName + " has fallen.\nReviving costs " + cost + (cost == 1 ? " Life Scroll" : " Life Scrolls") + ".\nYou have " + balance + ".";
        }
        else
        {
            string until = string.IsNullOrEmpty(expiry) ? "" : " (next one expires " + expiry + ")";
            reviveText.text = "Revive " + heroName + "?\nThis uses " + cost + (cost == 1 ? " Life Scroll" : " Life Scrolls") + ".\nYou have " + balance + until + ".";
            reviveConfirmButton.gameObject.SetActive(true);
            SetCloseLabel("Cancel");
        }
    }

    private void OnReviveConfirm()
    {
        if (reviveBusy || string.IsNullOrEmpty(pendingHero)) return;
        StartCoroutine(ReviveRoutine(pendingHero));
    }

    private IEnumerator ReviveRoutine(string heroName)
    {
        reviveBusy = true;
        reviveConfirmButton.gameObject.SetActive(false);
        reviveCloseButton.gameObject.SetActive(false);
        reviveText.text = "Reviving " + heroName + "...";

        // Que el servidor ya sepa que murio (por si la muerte aun no se habia subido)
        yield return CloudPrefs.UploadNow();

        string server = SaveLoadSystem.CleanServerName(GameManager.Instance != null ? GameManager.Instance.serverName : null);
        bool ok = false; string error = ""; int left = 0;
        yield return LifeScrollApi.UseScroll(server, heroName, (o, e, l) => { ok = o; error = e; left = l; });

        if (ok)
        {
            HeroPermadeath.Revive(heroName);                        // quita la marca aqui
            if (SaveLoadSystem.Instance != null)
                SaveLoadSystem.Instance.PlaceHeroAtTavern(heroName); // reaparece en su ultima taberna
            ApplyAliveVisual(heroName);
            ReviveIfActiveHero(heroName);
            reviveText.text = heroName + " is back!\nThey will wake up at their last tavern.\nLife Scrolls left: " + left;
            GameNotice.Show(heroName + " has been revived!", NoticeType.Success);
        }
        else if (error == "no_scrolls") reviveText.text = "You do not have enough Life Scrolls.";
        else if (error == "not_dead") reviveText.text = heroName + " is not dead on the server.\nPlease try again in a moment.";
        else reviveText.text = "Could not revive " + heroName + ".\nPlease try again.";

        reviveCloseButton.gameObject.SetActive(true);
        SetCloseLabel("Close");
        reviveBusy = false;
    }

    // Si el heroe revivido es el que acaba de morir (sigue en escena), lo levanta en su taberna
    private void ReviveIfActiveHero(string heroName)
    {
        if (GameManager.Instance == null) return;
        foreach (Player p in FindObjectsOfType<Player>())
        {
            if (p == null || !p.isDead) continue;
            if (p.Object == null || !p.Object.Id.IsValid || !p.HasStateAuthority) continue;
            if (SaveLoadSystem.GetHeroNameFromObject(p.gameObject) != heroName) continue;

            GameManager.Instance.RespawnAtTavern(p);
            return;
        }
    }

    private void CloseRevivePanel()
    {
        if (reviveBusy) return;
        pendingHero = null;
        if (revivePanel != null) revivePanel.SetActive(false);
    }

    private void SetCloseLabel(string label)
    {
        if (reviveCloseLabel != null) reviveCloseLabel.text = label;
    }

    private void EnsureRevivePanel()
    {
        if (revivePanel != null) return;

        Transform canvasTransform = transform;
        CharacterSelectorButton selector = FindObjectOfType<CharacterSelectorButton>(true);
        if (selector != null && selector.characterSelectionCanvas != null)
            canvasTransform = selector.characterSelectionCanvas.transform;

        revivePanel = new GameObject("LifeScrollPanel", typeof(RectTransform), typeof(Image));
        revivePanel.transform.SetParent(canvasTransform, false);
        RectTransform rect = revivePanel.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = new Vector2(560f, 300f);
        revivePanel.GetComponent<Image>().color = new Color(0.07f, 0.07f, 0.09f, 0.97f);

        GameObject textObject = new GameObject("Message", typeof(RectTransform));
        textObject.transform.SetParent(revivePanel.transform, false);
        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = new Vector2(0f, 0.3f);
        textRect.anchorMax = new Vector2(1f, 1f);
        textRect.offsetMin = new Vector2(20f, 0f);
        textRect.offsetMax = new Vector2(-20f, -15f);
        reviveText = textObject.AddComponent<TextMeshProUGUI>();
        reviveText.alignment = TextAlignmentOptions.Center;
        reviveText.fontSize = 28;
        reviveText.color = Color.white;
        reviveText.raycastTarget = false;

        reviveConfirmButton = MakeButton(revivePanel.transform, "Revive", new Vector2(-130f, 45f), new Color(0.2f, 0.55f, 0.25f, 1f), OnReviveConfirm, out _);
        reviveCloseButton = MakeButton(revivePanel.transform, "Close", new Vector2(130f, 45f), new Color(0.35f, 0.35f, 0.4f, 1f), CloseRevivePanel, out reviveCloseLabel);

        revivePanel.SetActive(false);
    }

    private static Button MakeButton(Transform parent, string label, Vector2 position, Color color, UnityAction onClick, out TextMeshProUGUI labelText)
    {
        GameObject go = new GameObject(label + "Button", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        RectTransform rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(220f, 60f);
        go.GetComponent<Image>().color = color;
        Button button = go.GetComponent<Button>();
        button.onClick.AddListener(onClick);

        GameObject textObject = new GameObject("Label", typeof(RectTransform));
        textObject.transform.SetParent(go.transform, false);
        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = textRect.offsetMax = Vector2.zero;
        labelText = textObject.AddComponent<TextMeshProUGUI>();
        labelText.text = label;
        labelText.alignment = TextAlignmentOptions.Center;
        labelText.fontSize = 28;
        labelText.color = Color.white;
        labelText.raycastTarget = false;
        return button;
    }

    private int GetShadowID(string characterName)
    {
        return CharacterToShadowMap.TryGetValue(characterName, out int shadowID) ? shadowID : -1;
    }

    // Número de silueta de cada héroe (Ejemplo: Cerebrito -> 124)
    private static readonly Dictionary<string, int> CharacterToShadowMap = new Dictionary<string, int>
        {
            { "Cerebrito", 124 },
            { "Esqueletico", 125 },
            { "Lobin", 126 },
            { "La Momia Verdulera", 127 },
            { "Pium Pium", 128 },
            { "El Soldadito Mojoncio", 129 },
            { "El Soldado del Futuro", 130 },
            { "Metamami", 131 },
            { "The Cop", 132 },
            { "El Ninja de la Oscuridad", 133 },
            { "El Soldado Bigotes", 134 },
            { "El Clerigo de la Cruz", 135 },
            { "El Guardia de Acero", 136 },
            { "Tres Deseos", 137 },
            { "La Flecha Helada", 138 },
            { "La Lumbre", 139 },
            { "La Flecha Esmeralda", 140 },
            { "El Pinshi Indio", 141 },
            { "El Tronco Verde", 142 },
            { "El Druida de la Tierra", 143 },
            { "El Mago de Agua", 144 },
            { "El Mago de Fuego", 145 },
            { "El Hechicero de Hielo", 146 },
            { "El Hechicero de la Naturaleza", 147 },
            { "El Hechicero de Luz", 148 },
            { "El Capitan Zoom Zoom", 149 },
            { "Rebeca, la Heroina", 150 },
            { "Chiquitiboom Bombita", 151 },
            { "El General Calavera", 152 },
            { "El General Comando", 153 },
            { "Guardia de la Noche", 154 },
            { "Miguel, el Rey Magico", 155 },
            { "El Caballero de la Cruz", 156 },
            { "El Caballero Carmin", 157 },
            { "El Faraon Escarabajo", 158 },
            { "Estrellita Boom Boom", 159 },
            { "Rimbombante", 160 },
            { "Rakata", 161 },
            { "Paka Pum Pim", 162 },
            { "El Patriota", 163 },
            { "El Samurai Rojo", 164 },
            { "Mushogun, el Samurai Demonio", 165 },
            { "La Reina Floripondia", 166 },
            { "General Arturus", 167 },
            { "Lola, la Coneja", 168 },
            { "La Princesa Mocosa", 169 },
            { "El Verdugo del Infierno", 170 },
            { "El Demonio Purpura", 171 },
            { "Chistosito", 172 },
            { "Bomboncito", 173 },
            { "Gaia, el Caballero Feroz", 174 },
            { "El Rey Cielo", 175 },
            { "El Guerrero de los Ojos Rojos", 176 },
            { "El Guerrero del Fuego Purpura", 177 },
            { "El Guerrero de la Luna Roja", 178 },
            { "El Rey Fantasma", 179 },
            { "El Rey Calavera", 180 },
            { "El Faraon Perro", 181 },
            { "Tutankabron", 182 },
            { "Lowsty, el Laser", 183 },
            { "Giovanni, el Ojo Rojo", 184 },
            { "Espopotanjam", 185 },
            { "El Silenciador", 186 },
            { "Parangaricutirimicuaro", 187 },
            { "Menganito", 188 },
            { "Zutanito", 189 },
            { "Fulanito", 190 },
            { "Elsa Yayin", 191 },
            { "Chiquilin", 192 },
            { "Aguijon del Desierto", 193 },
            { "Tolyn, la Pluma", 194 },
            { "El Inquisidor", 195 },
            { "El Tremendo Capitan Jurgensito", 196 },
            { "Dieguito, el Payasito", 197 },
            { "El Dieguito", 198 },
            { "Jessica, la Moñuda", 199 },
            { "La Reina Adriana", 200 },
            { "Diego, el Rey Destructor", 201 },
            { "Nekril, el Amigo del Conocido", 202 },
            { "Jurgentzu, el Noble", 203 },
            { "Emeth, el Duende Travieso", 204 },
            { "El Rey Jurgentzu", 205 },
            { "Sinkia, el Monstruo de Luz", 206 },
            { "El Diego", 207 },
            { "Jurgentzu, el Leon de Fuego", 208 },
            { "Gerardo, el Rey Dinosaurio", 209 },
            { "Delphi, Guardian Universal", 210 },
            { "Gerardo, el Angel Guardian", 211 },
            { "Delphi, Valkyria Fantasma", 212 },
            { "Delphi, el Mitologico", 213 },
            { "Jurgensaurio, el Dragon Indomable", 214 },
            { "Miriam Delphos", 215 },
            { "Delphi, el Supremo", 216 },
            { "Haken Inferno, el Apocaliptico", 217 },
            { "Delphi, el Rey de los Mundos", 218 },
            { "Martina Delphos", 219 },
            { "Delphi, Rey del Tiempo", 220 },
            { "Chispitas", 221 },
            { "Delphi, el Metamago Creador de Mundos", 222 },
            { "Delphina, la Emperatriz Fenix", 223 },
            { "Delphita, la Pinga", 224 },
            { "Luis, el Angel 666", 225 },
            { "Tao, el Generalissimo Delphi", 226 },
            { "Rayfusha, el Caballero de las Gemas", 227 },
            { "Delphi, el Liberador", 228 },
            { "Darth Ante, el Caballero Dorado", 229 },
            { "Delphi, Rey de Delphia", 230 },
            { "Delphitzu, el Amo de las Travesuras", 231 },
            { "El Destroyer", 232 },
            { "Alianza Delphi", 233 },
            { "Delphi, el Fascinante", 234 },
            { "Delphi, el Magnifico", 235 },
            { "Delphi, el Magnanimo", 236 },
            { "Delphi, la Bestia Dorada", 237 },
            { "La Quimera Delphi", 238 },
            { "Delphi, el Coleccionista de Memorias", 239 },
            { "Delphi, el Rey de los Dioses", 240 },
            { "Delphi Arceo", 241 },
            { "Delphito, el Bebito", 242 },
            { "Delphito, el Bonito", 243 },
            { "Delphi, el Infinito", 244 },
            { "Jurgentzu, Rey Hades", 245 },
            { "Delphium, el Creador del Tiempo", 246 },
        };
}
