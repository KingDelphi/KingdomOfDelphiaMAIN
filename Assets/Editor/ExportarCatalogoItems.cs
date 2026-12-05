// Herramienta de SOLO LECTURA. Va en Assets/Editor/ (junto a las otras herramientas de exportar).
// Recorre todos los prefabs y todas las escenas, y anota cada GearItem / LootItem que encuentre
// (GearItemManager, LootSystem, tiendas, misiones, cualquier script con listas de items).
// Abre las escenas una por una y al final deja abierto lo mismo que tenias. No guarda ni modifica nada.
// Crea catalogo_items.txt en la raiz del proyecto (junto a la carpeta Assets).
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ExportarCatalogoItems
{
    [MenuItem("Tools/Delphia/Exportar catalogo de items")]
    private static void Exportar()
    {
        if (EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("Exportar catalogo", "Sal del modo Play antes de exportar.", "OK");
            return;
        }

        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            if (SceneManager.GetSceneAt(i).isDirty)
            {
                EditorUtility.DisplayDialog("Exportar catalogo",
                    "Tienes cambios sin guardar en la escena abierta.\nGuardala (Ctrl+S) y vuelve a intentar.", "OK");
                return;
            }
        }

        SceneSetup[] original = EditorSceneManager.GetSceneManagerSetup();
        var texto = new StringBuilder();
        int total = 0;

        try
        {
            texto.AppendLine("######## PREFABS ########");
            string[] prefabs = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" });
            for (int i = 0; i < prefabs.Length; i++)
            {
                string ruta = AssetDatabase.GUIDToAssetPath(prefabs[i]);
                EditorUtility.DisplayProgressBar("Exportar catalogo", "Prefab: " + ruta, (float)i / prefabs.Length * 0.4f);
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ruta);
                if (prefab != null) total += Revisar(prefab, "PREFAB " + ruta, texto);
            }

            texto.AppendLine();
            texto.AppendLine("######## ESCENAS ########");
            string[] escenas = AssetDatabase.FindAssets("t:Scene", new[] { "Assets" });
            Array.Sort(escenas, (a, b) => string.CompareOrdinal(AssetDatabase.GUIDToAssetPath(a), AssetDatabase.GUIDToAssetPath(b)));

            for (int i = 0; i < escenas.Length; i++)
            {
                string ruta = AssetDatabase.GUIDToAssetPath(escenas[i]);
                EditorUtility.DisplayProgressBar("Exportar catalogo", "Escena: " + ruta, 0.4f + (float)i / escenas.Length * 0.6f);

                Scene escena = EditorSceneManager.OpenScene(ruta, OpenSceneMode.Additive);
                try
                {
                    foreach (GameObject raiz in escena.GetRootGameObjects())
                        total += Revisar(raiz, "ESCENA " + ruta, texto);
                }
                finally
                {
                    EditorSceneManager.CloseScene(escena, true);
                }
            }

            string destino = Path.Combine(Directory.GetParent(Application.dataPath).FullName, "catalogo_items.txt");
            File.WriteAllText(destino, texto.ToString(), Encoding.UTF8);
            Debug.Log("Catalogo de items exportado en: " + destino + " (" + total + " items encontrados)");
        }
        catch (Exception e)
        {
            Debug.LogError("Exportar catalogo fallo: " + e);
        }
        finally
        {
            EditorUtility.ClearProgressBar();
            if (original != null && original.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(original);
        }
    }

    private static int Revisar(GameObject raiz, string origen, StringBuilder texto)
    {
        int count = 0;
        foreach (MonoBehaviour script in raiz.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (script == null) continue;
            try
            {
                count += RevisarScript(script, origen, texto);
            }
            catch (Exception e)
            {
                // Un script con referencias rotas no debe detener la exportacion
                Debug.LogWarning("Catalogo: se omitio " + script.GetType().Name + " en " + origen + ": " + e.Message);
            }
        }
        return count;
    }

    // Busca campos del script que sean GearItem, LootItem, o listas/arreglos de ellos (tambien dentro de clases anidadas, un nivel)
    private static int RevisarScript(MonoBehaviour script, string origen, StringBuilder texto)
    {
        int count = 0;
        Type tipo = script.GetType();
        FieldInfo[] campos = tipo.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);

        foreach (FieldInfo campo in campos)
        {
            if (!campo.IsPublic && campo.GetCustomAttribute<SerializeField>() == null) continue;

            object valor;
            try { valor = campo.GetValue(script); } catch (Exception) { continue; }
            if (valor == null) continue;

            string etiqueta = origen + " | " + script.gameObject.name + " | " + tipo.Name + "." + campo.Name;
            count += Escribir(valor, etiqueta, texto, 0);
        }
        return count;
    }

    private static int Escribir(object valor, string etiqueta, StringBuilder texto, int nivel)
    {
        if (valor == null || nivel > 2) return 0;

        // Objetos de Unity (Transform, GameObject, prefabs...) no se recorren: algunos estan sin asignar y fallan
        if (valor is UnityEngine.Object) return 0;

        if (valor is GearItem)
        {
            texto.AppendLine("GEARITEM | " + etiqueta + " | " + JsonUtility.ToJson(valor));
            return 1;
        }
        if (valor is LootItem)
        {
            texto.AppendLine("LOOTITEM | " + etiqueta + " | " + JsonUtility.ToJson(valor));
            return 1;
        }

        // Listas y arreglos (no textos)
        IList lista = valor as IList;
        if (lista != null)
        {
            int count = 0;
            foreach (object elemento in lista) count += Escribir(elemento, etiqueta, texto, nivel + 1);
            return count;
        }

        // Clases propias del juego (por ejemplo GearCategory): se buscan sus campos
        Type t = valor.GetType();
        if (t.IsClass && t.IsDefined(typeof(SerializableAttribute), false) && t.Namespace == null)
        {
            int count = 0;
            foreach (FieldInfo f in t.GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                object sub;
                try { sub = f.GetValue(valor); } catch (Exception) { continue; }
                count += Escribir(sub, etiqueta + "." + f.Name, texto, nivel + 1);
            }
            return count;
        }
        return 0;
    }
}