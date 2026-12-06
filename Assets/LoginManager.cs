using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using Fusion;

public class LoginManager : MonoBehaviour
{
    public TMP_Dropdown serverDropdown;
    public TMP_InputField playerNameInput;   // ahora es el NOMBRE DE JUGADOR (solo se ve al crear cuenta)
    public TMP_InputField emailInput;        // NUEVO: correo
    public TMP_InputField passwordInput;
    public Button loginButton;               // Login o Register, segun el modo
    public Button switchModeButton;          // NUEVO: "Create account" / "Back to login"
    public TMP_Text feedbackText;
    public GameObject loginManagerCanvas;

    private NetworkRunner networkRunner; // Se mantiene privado para evitar manipulación externa

    private const string LastEmailKey = "LastLoginEmail";
    private bool registerMode = false;
    private bool busy = false;

    private static readonly Color InfoColor = new Color(0.9f, 0.9f, 0.9f);
    private static readonly Color ErrorColor = new Color(1f, 0.4f, 0.4f);

    private void Start()
    {
        loginButton.onClick.AddListener(HandleLogin);
        if (switchModeButton != null) switchModeButton.onClick.AddListener(ToggleMode);

        if (emailInput != null)
        {
            emailInput.contentType = TMP_InputField.ContentType.EmailAddress;
            emailInput.text = PlayerPrefs.GetString(LastEmailKey, "");
        }

        ApplyMode();
    }

    private void ToggleMode()
    {
        if (busy) return;
        registerMode = !registerMode;
        ShowFeedback("", false);
        ApplyMode();
    }

    // Muestra u oculta campos y cambia los textos segun el modo
    private void ApplyMode()
    {
        if (emailInput != null)
        {
            emailInput.gameObject.SetActive(true);
            SetPlaceholder(emailInput, "Email");
        }

        if (playerNameInput != null)
        {
            playerNameInput.gameObject.SetActive(registerMode);
            SetPlaceholder(playerNameInput, "Username (3-16 letters or numbers)");
        }

        SetPlaceholder(passwordInput, registerMode ? "Password (8+ characters)" : "Password");
        SetButtonText(loginButton, registerMode ? "Register" : "Login");
        if (switchModeButton != null)
            SetButtonText(switchModeButton, registerMode ? "Back to login" : "Create account");
    }

    private static void SetPlaceholder(TMP_InputField field, string text)
    {
        if (field == null) return;
        TMP_Text placeholder = field.placeholder as TMP_Text;
        if (placeholder != null) placeholder.text = text;
    }

    private static void SetButtonText(Button button, string text)
    {
        if (button == null) return;
        TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
        if (label != null) label.text = text;
    }

    private void ShowFeedback(string message, bool isError)
    {
        if (feedbackText == null) return;
        feedbackText.gameObject.SetActive(!string.IsNullOrEmpty(message));
        feedbackText.color = isError ? ErrorColor : InfoColor;
        feedbackText.text = message;
    }

    private void SetBusy(bool value)
    {
        busy = value;
        loginButton.interactable = !value;
        if (switchModeButton != null) switchModeButton.interactable = !value;
    }

    public void HandleLogin()
    {
        if (busy) return;
        StartCoroutine(registerMode ? RegisterRoutine() : LoginRoutine());
    }

    private IEnumerator RegisterRoutine()
    {
        SetBusy(true);
        ShowFeedback("Creating account...", false);

        SupabaseAuth.AuthResult result = null;
        yield return SupabaseAuth.SignUp(emailInput.text, passwordInput.text, playerNameInput.text, r => result = r);

        if (!result.ok)
        {
            ShowFeedback(result.error, true);
            SetBusy(false);
            yield break;
        }

        if (result.needsEmailConfirmation)
        {
            // Cuenta creada: falta confirmar el correo antes de entrar
            registerMode = false;
            ApplyMode();
            ShowFeedback("Account created! Check your email to confirm it, then log in.", false);
            SetBusy(false);
            yield break;
        }

        yield return EnterGameRoutine();
    }

    private IEnumerator LoginRoutine()
    {
        SetBusy(true);
        ShowFeedback("Signing in...", false);

        SupabaseAuth.AuthResult result = null;
        yield return SupabaseAuth.SignIn(emailInput.text, passwordInput.text, r => result = r);

        if (!result.ok)
        {
            ShowFeedback(result.error, true);
            SetBusy(false);
            yield break;
        }

        yield return EnterGameRoutine();
    }

    // Sesion iniciada: se baja el progreso de la nube y se conecta al servidor de juego
    private IEnumerator EnterGameRoutine()
    {
        PlayerPrefs.SetString(LastEmailKey, SupabaseAuth.Email);
        PlayerPrefs.Save();
        passwordInput.text = "";

        ShowFeedback("Loading your progress...", false);
        bool cloudOk = false;
        yield return CloudPrefs.SyncOnLogin(ok => cloudOk = ok);

        if (!cloudOk)
        {
            // Sin leer la nube no se entra: se podria pisar el progreso guardado con uno vacio
            ShowFeedback("Could not load your progress. Please try again.", true);
            GameNotice.Show("Could not load your progress. Please try again.", NoticeType.Error);
            SetBusy(false);
            yield break;
        }

        ShowFeedback("", false);

        // Mostrar la pantalla de carga si está disponible
        if (LoadingScreenManager.Instance != null)
        {
            LoadingScreenManager.Instance.ShowLoadingScreen();
        }

        // El nombre de la cuenta ahora es el nombre de jugador único del servidor
        GameManager.Instance.SetPlayerName(SupabaseAuth.Username);

        string selectedServer = serverDropdown.options[serverDropdown.value].text;
        GameManager.Instance.SetServer(selectedServer);

        // Iniciar la conexión a la red
        StartGame(selectedServer);
    }

    private async void StartGame(string roomName)
    {
        if (string.IsNullOrEmpty(roomName))
        {
            Debug.LogError("⚠️ Room name is empty! Cannot start game.");
            return;
        }

        // Buscar si ya hay un NetworkRunner en la escena
        networkRunner = FindObjectOfType<NetworkRunner>();
        if (networkRunner == null)
        {
            networkRunner = gameObject.AddComponent<NetworkRunner>();
        }

        // Buscar si ya hay un NetworkSceneManagerDefault en la escena
        NetworkSceneManagerDefault sceneManager = FindObjectOfType<NetworkSceneManagerDefault>();
        if (sceneManager == null)
        {
            sceneManager = gameObject.AddComponent<NetworkSceneManagerDefault>();
        }

        Debug.Log($"📡 Connecting to room: {roomName} as Shared Client...");

        var result = await networkRunner.StartGame(new StartGameArgs()
        {
            GameMode = GameMode.Shared,  // ✅ Equivalente a "Start Shared Client"
            SessionName = roomName,
            SceneManager = sceneManager,
        });

        if (result.Ok)
        {
            Debug.Log($"✅ Successfully connected to room: {roomName}");
        }
        else
        {
            Debug.LogError($"❌ Failed to start game: {result.ErrorMessage}");

            // Si falla la conexión, el jugador puede volver a intentar
            if (this != null)
            {
                if (LoadingScreenManager.Instance != null) LoadingScreenManager.Instance.HideLoadingScreen();
                string reason = result.ShutdownReason.ToString();
                bool serverFull = reason == "GameIsFull" || reason == "MaxCcuReached";
                string message = serverFull
                    ? "The server is full. Please try another server or try again later."
                    : "Could not connect to the game server. Please try again.";
                ShowFeedback(message, true);
                GameNotice.Show(message, NoticeType.Error);
                SetBusy(false);
            }
        }
    }
}
