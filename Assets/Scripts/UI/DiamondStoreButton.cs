using UnityEngine;

/// <summary>
/// Boton "DiamondStore" de la interfaz. Abre / cierra el panel de la tienda de diamantes.
/// Conecta el OnClick del boton a este metodo (ver LEEME).
/// </summary>
public class DiamondStoreButton : MonoBehaviour
{
    public void OnClick()
    {
        DiamondStorePanel.Toggle();
    }
}
