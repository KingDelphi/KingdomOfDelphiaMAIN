using UnityEngine;
using UnityEditor;
using System.IO;
using System.Collections.Generic;

public class MapGuideExporter : EditorWindow
{
    private SpriteRenderer mapBackground;
    private bool showColliders = true;
    private bool hideOriginalMap = false;
    private Color solidColliderColor = new Color(1f, 0.05f, 0.05f, 0.80f);    // Rojo intenso: muros y muebles bloqueados
    private Color triggerColliderColor = new Color(0.1f, 0.95f, 0.2f, 0.85f); // Verde neón: puertas/portales pequeños

    [MenuItem("Tools/Exportar Guía de Mapa")]
    public static void ShowWindow()
    {
        GetWindow<MapGuideExporter>("Exportar Guía de Mapa");
    }

    private void OnGUI()
    {
        GUILayout.Label("Generador Exacto de Guías", EditorStyles.boldLabel);
        mapBackground = (SpriteRenderer)EditorGUILayout.ObjectField("Sprite del Mapa", mapBackground, typeof(SpriteRenderer), true);
        showColliders = EditorGUILayout.Toggle("Resaltar Colliders 2D", showColliders);
        hideOriginalMap = EditorGUILayout.Toggle("Ocultar Mapa (Solo Siluetas)", hideOriginalMap);

        solidColliderColor = EditorGUILayout.ColorField("Color Muros (Sólidos)", solidColliderColor);
        triggerColliderColor = EditorGUILayout.ColorField("Color Puertas (Triggers)", triggerColliderColor);

        if (GUILayout.Button("Exportar PNG de Guía") && mapBackground != null)
        {
            ExportGuide();
        }
    }

    private void ExportGuide()
    {
        Bounds bounds = mapBackground.bounds;
        float mapArea = bounds.size.x * bounds.size.y;
        int width = Mathf.RoundToInt(mapBackground.sprite.rect.width);
        int height = Mathf.RoundToInt(mapBackground.sprite.rect.height);

        GameObject camObj = new GameObject("TempGuideCam");
        Camera cam = camObj.AddComponent<Camera>();
        cam.orthographic = true;
        cam.transform.position = new Vector3(bounds.center.x, bounds.center.y, -10f);
        cam.orthographicSize = bounds.extents.y;
        cam.aspect = (float)width / height;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.white;

        bool wasMapEnabled = mapBackground.enabled;
        if (hideOriginalMap) mapBackground.enabled = false;

        var tempVisuals = new List<GameObject>();
        var tempMeshes = new List<Mesh>();

        if (showColliders)
        {
            foreach (var col in FindObjectsByType<Collider2D>(FindObjectsSortMode.None))
            {
                if (!col.enabled || !col.gameObject.activeInHierarchy || col.gameObject == mapBackground.gameObject)
                    continue;

                if (col.usedByComposite)
                    continue;

                // Ignorar triggers gigantes (como zonas de cámara, música o clima que cubren >25% del mapa)
                float colArea = col.bounds.size.x * col.bounds.size.y;
                if (col.isTrigger && colArea > mapArea * 0.25f)
                    continue;

                Mesh mesh = col.CreateMesh(true, true);
                if (mesh == null) continue;

                tempMeshes.Add(mesh);

                GameObject vis = new GameObject("TempColliderVisual");
                // Ponemos los triggers ligeramente más adelante (-1.5f) que los muros (-1f)
                vis.transform.position = new Vector3(0f, 0f, col.isTrigger ? -1.5f : -1f);

                MeshFilter mf = vis.AddComponent<MeshFilter>();
                mf.sharedMesh = mesh;

                MeshRenderer mr = vis.AddComponent<MeshRenderer>();
                Material mat = new Material(Shader.Find("Sprites/Default"));
                mat.color = col.isTrigger ? triggerColliderColor : solidColliderColor;
                mr.sharedMaterial = mat;

                tempVisuals.Add(vis);
            }
        }

        RenderTexture rt = new RenderTexture(width, height, 24);
        cam.targetTexture = rt;
        Texture2D tex = new Texture2D(width, height, TextureFormat.RGB24, false);
        cam.Render();
        RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        tex.Apply();

        string folder = Path.Combine(Application.dataPath, "../MapGuides");
        Directory.CreateDirectory(folder);
        string suffix = hideOriginalMap ? "_Siluetas.png" : "_Guia.png";
        string path = Path.Combine(folder, mapBackground.sprite.name + suffix);
        File.WriteAllBytes(path, tex.EncodeToPNG());

        mapBackground.enabled = wasMapEnabled;
        cam.targetTexture = null;
        RenderTexture.active = null;
        DestroyImmediate(rt);
        DestroyImmediate(camObj);
        foreach (var v in tempVisuals) DestroyImmediate(v);
        foreach (var m in tempMeshes) DestroyImmediate(m);

        Debug.Log("Guía mejorada exportada en: " + path);
        EditorUtility.RevealInFinder(path);
    }
}
