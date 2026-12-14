using UnityEngine;

public class SettingsButton : MonoBehaviour
{
    // Abre o cierra la ventana de ajustes
    public void OnClick()
    {
        SettingsPanel.Toggle();
    }
}
