using UnityEngine;

public class QuestLogButton : MonoBehaviour
{
    // Abre o cierra el diario de misiones
    public void OnClick()
    {
        QuestLogPanel.Toggle();
    }
}
