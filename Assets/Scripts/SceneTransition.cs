using UnityEngine;
using Fusion;

public class SceneTransition : MonoBehaviour
{
    public string targetSceneName;
    public int targetSceneIndex;
    public Vector3 entryPosition;

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.CompareTag("Player"))
        {
            // Verifica si el jugador que colisionó es el jugador local
            NetworkObject networkObject = collision.GetComponent<NetworkObject>();
            if (networkObject != null && networkObject.HasStateAuthority)
            {
                if (GameManager.Instance != null)
                {
                    if (!GameManager.Instance.CanUsePortal) return; // ya hay un cambio de mapa en curso

                    Debug.Log($"PORTAL: {gameObject.name} -> mapa {targetSceneIndex} ({targetSceneName}) | entrada {entryPosition}");

                    // Obtener el nombre de la escena actual
                    LoadingScreenManager.Instance.ShowLoadingScreen();
                    collision.GetComponent<Player>().sceneIndex = targetSceneIndex;
                    collision.GetComponent<Player>().client.activePlayerSceneIndex = targetSceneIndex;
                    GameManager.Instance.ChangeScene(targetSceneIndex, entryPosition);
                    LoadingScreenManager.Instance.HideLoadingScreen();
                }
                else
                {
                    Debug.LogError("GameManager instance is missing.");
                }
            }
        }
    }

}