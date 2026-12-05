// Herramienta de SOLO LECTURA. Va en Assets/Editor/ (junto a ExportarDatosBalance.cs; no lo reemplaza).
// Abre una por una todas las escenas del proyecto, lee los mobs y los spawners, la cierra
// y al final deja abierto lo mismo que tenías. No guarda ni modifica escenas ni prefabs.
// Crea balance_export_mapas.txt en la raíz del proyecto (junto a la carpeta Assets).
using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ExportarBalanceTodosLosMapas
{
    [MenuItem("Tools/Delphia/Exportar balance de TODOS los mapas")]
    private static void Exportar()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Exportar balance", "Sal del modo Play antes de exportar.", "OK");
            return;
        }

        // Si hay algo sin guardar, mejor no tocar nada: se pide guardar primero
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            if (SceneManager.GetSceneAt(i).isDirty)
            {
                EditorUtility.DisplayDialog("Exportar balance",
                    "Tienes cambios sin guardar en la escena abierta.\nGuárdala (Ctrl+S) y vuelve a intentar.", "OK");
                return;
            }
        }

        SceneSetup[] original = EditorSceneManager.GetSceneManagerSetup();
        var texto = new StringBuilder();

        try
        {
            // 1) Prefabs con Player, Monsters, MonsterAttack, EnemySpawner o LootSystem
            texto.AppendLine("######## PREFABS ########");
            string[] prefabs = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" });
            for (int i = 0; i < prefabs.Length; i++)
            {
                string ruta = AssetDatabase.GUIDToAssetPath(prefabs[i]);
                EditorUtility.DisplayProgressBar("Exportar balance", "Prefab: " + ruta, (float)i / prefabs.Length * 0.4f);
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ruta);
                if (prefab != null) Revisar(prefab, "PREFAB " + ruta, texto);
            }

            // 2) Todas las escenas, una por una
            texto.AppendLine();
            texto.AppendLine("######## ESCENAS ########");
            string[] escenas = AssetDatabase.FindAssets("t:Scene", new[] { "Assets" });
            Array.Sort(escenas, (a, b) => string.CompareOrdinal(AssetDatabase.GUIDToAssetPath(a), AssetDatabase.GUIDToAssetPath(b)));

            for (int i = 0; i < escenas.Length; i++)
            {
                string ruta = AssetDatabase.GUIDToAssetPath(escenas[i]);
                EditorUtility.DisplayProgressBar("Exportar balance", "Escena: " + ruta, 0.4f + (float)i / escenas.Length * 0.6f);

                Scene escena = EditorSceneManager.OpenScene(ruta, OpenSceneMode.Additive);
                try
                {
                    foreach (GameObject raiz in escena.GetRootGameObjects())
                        Revisar(raiz, "ESCENA " + ruta, texto);
                }
                finally
                {
                    EditorSceneManager.CloseScene(escena, true);
                }
            }

            string destino = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "balance_export_mapas.txt");
            File.WriteAllText(destino, texto.ToString(), Encoding.UTF8);
            Debug.Log("Balance de todos los mapas exportado en: " + destino + " (" + escenas.Length + " escenas)");
        }
        catch (Exception e)
        {
            Debug.LogError("Exportar balance falló: " + e);
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            if (original != null && original.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(original);
        }
    }

    private static void Revisar(GameObject raiz, string origen, StringBuilder texto)
    {
        foreach (Player p in raiz.GetComponentsInChildren<Player>(true)) Escribir(p.gameObject, origen, texto);
        foreach (Monsters m in raiz.GetComponentsInChildren<Monsters>(true)) Escribir(m.gameObject, origen, texto);
        foreach (EnemySpawner e in raiz.GetComponentsInChildren<EnemySpawner>(true)) Escribir(e.gameObject, origen, texto);
    }

    // Un renglón por componente, para que el archivo sea corto y fácil de leer
    private static void Escribir(GameObject objeto, string origen, StringBuilder texto)
    {
        texto.AppendLine("=== " + origen + " | " + objeto.name + " | posicion " + objeto.transform.position);
        foreach (MonoBehaviour script in objeto.GetComponents<MonoBehaviour>())
        {
            if (script == null) continue;
            string tipo = script.GetType().Name;
            if (tipo != "Player" && tipo != "Monsters" && tipo != "MonsterAttack" && tipo != "EnemySpawner"
                && tipo != "PlayerAttack" && tipo != "LootSystem") continue;
            texto.AppendLine("  " + tipo + ": " + EditorJsonUtility.ToJson(script, false));
        }
    }
}