using System.Collections.Generic;
using UnityEngine;

public class CharacterSelectorButton : MonoBehaviour
{
    public Canvas characterSelectionCanvas;
    public Canvas selectedCharacterInfoCanvas;
    public List<DropdownBehaviour> dropdownList;
    public GearMenu gearMenu;

    /// <summary>Abre la selección (sin alternar). La usa la pantalla de muerte permanente.</summary>
    public void Open()
    {
        if (characterSelectionCanvas == null)
        {
            Debug.LogError("characterSelectionCanvas no asignado.");
            return;
        }

        if (selectedCharacterInfoCanvas != null) selectedCharacterInfoCanvas.gameObject.SetActive(false);

        characterSelectionCanvas.gameObject.SetActive(true);
        CharacterSelectionHandler.RefreshFromSave();
    }

    public void OnClick()
    {
        Debug.Log("CharacterSelectorButton.OnClick()");

        if (characterSelectionCanvas == null)
        {
            Debug.LogError("characterSelectionCanvas no asignado.");
            return;
        }

        // Si el panel de info está abierto, lo cerramos para no bloquear el selector
        if (selectedCharacterInfoCanvas != null && selectedCharacterInfoCanvas.gameObject.activeSelf)
        {
            selectedCharacterInfoCanvas.gameObject.SetActive(false);
            Debug.Log("SelectedCharacterInfo cerrado.");
        }

        bool open = !characterSelectionCanvas.gameObject.activeSelf;
        characterSelectionCanvas.gameObject.SetActive(open);
        if (open) CharacterSelectionHandler.RefreshFromSave();
        Debug.Log(open ? "CharacterSelectorCanvas ABIERTO" : "CharacterSelectorCanvas CERRADO");
    }
}