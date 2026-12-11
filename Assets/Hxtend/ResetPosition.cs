using System.Collections;
using System.Collections.Generic;
using UnityEngine;

#if MRTK3_PRESENT
using MixedReality.Toolkit.SpatialManipulation;
#endif

public class ResetSceneMRTK3 : MonoBehaviour
{
    [Header("RESET GENERAL")]
    [Tooltip("Captura automáticamente todos los objetos de la escena al iniciar.")]
    [SerializeField] private bool capturarTodaLaEscena = true;

    [Tooltip("Objetos específicos a resetear. Útil para agregar monitores manualmente si no quieres capturar toda la escena.")]
    [SerializeField] private GameObject[] objetosExtra;

    [Header("MONITORES")]
    [Tooltip("Monitores que también serán reseteados, pero con protección para no pelear con ScaleXR / Follow Me / ObjectManipulator.")]
    [SerializeField] private GameObject[] monitores;

    [Tooltip("Si está activo, los monitores vuelven a su posición/rotación/escala original.")]
    [SerializeField] private bool resetearMonitores = true;

    [Header("EXCEPCIONES - NO RESETEAR")]
    [Tooltip("Objetos que NO se deben resetear. Aquí normalmente pon XR Origin, Camera Rig, Main Camera, managers globales, etc.")]
    [SerializeField] private GameObject[] excluirRoots;

    [Tooltip("Tags que NO serán reseteados.")]
    [SerializeField] private string[] excluirTags = new string[] { "NoReset" };

    [Header("QUÉ SE RESETEA")]
    [SerializeField] private bool resetearPosicion = true;
    [SerializeField] private bool resetearRotacion = true;
    [SerializeField] private bool resetearEscala = true;
    [SerializeField] private bool resetearActivo = false;

    [Header("FÍSICAS")]
    [SerializeField] private bool limpiarVelocidadRigidbody = true;

    [Header("MRTK3 / SCRIPTS DE MOVIMIENTO")]
    [Tooltip("Desactiva temporalmente scripts de manipulación/movimiento durante el reset.")]
    [SerializeField] private bool pausarScriptsDuranteReset = true;

    [Tooltip("Nombres de scripts que se pausarán temporalmente durante el reset.")]
    [SerializeField]
    private string[] scriptsAPausar = new string[]
    {
        "ObjectManipulator",
        "BoundsControl",
        "ScaleXR",
        "FollowMe",
        "FollowMeMRTK3",
        "MonitorFollow",
        "MonitorVoiceAdapter",
        "MonitorVoiceCommandRouter"
    };

    [Tooltip("Pequeño delay para que MRTK3 suelte manipulación antes de restaurar.")]
    [SerializeField] private float delayReset = 0.03f;

    [Header("DEBUG")]
    [SerializeField] private bool mostrarLogs = true;

    private class EstadoInicial
    {
        public GameObject go;
        public Transform transform;
        public Transform parent;

        public Vector3 localPosition;
        public Quaternion localRotation;
        public Vector3 localScale;

        public Vector3 worldPosition;
        public Quaternion worldRotation;

        public bool activeSelf;
    }

    private readonly List<EstadoInicial> estados = new List<EstadoInicial>();
    private readonly HashSet<GameObject> objetosExcluidos = new HashSet<GameObject>();
    private Coroutine resetCoroutine;
    private bool estadosGuardados = false;

    private void Awake()
    {
        ConstruirListaExcluidos();
        GuardarEstadoInicial();
    }

    public void RegisterRuntimeMonitors(params GameObject[] runtimeMonitors)
    {
        if (runtimeMonitors == null || runtimeMonitors.Length == 0)
            return;

        monitores = runtimeMonitors;

        if (Application.isPlaying)
            GuardarEstadoInicial();
    }

    private void ConstruirListaExcluidos()
    {
        objetosExcluidos.Clear();

        if (excluirRoots == null) return;

        for (int i = 0; i < excluirRoots.Length; i++)
        {
            GameObject root = excluirRoots[i];

            if (root == null) continue;

            Transform[] hijos = root.GetComponentsInChildren<Transform>(true);

            for (int h = 0; h < hijos.Length; h++)
            {
                if (hijos[h] != null)
                    objetosExcluidos.Add(hijos[h].gameObject);
            }
        }
    }

    private bool EsMonitor(GameObject go)
    {
        if (go == null || monitores == null) return false;

        Transform t = go.transform;

        for (int i = 0; i < monitores.Length; i++)
        {
            if (monitores[i] == null) continue;

            Transform monitorRoot = monitores[i].transform;

            if (t == monitorRoot || t.IsChildOf(monitorRoot))
                return true;
        }

        return false;
    }

    private bool DebeExcluir(GameObject go)
    {
        if (go == null) return true;

        if (go == gameObject)
            return true;

        bool esMonitor = EsMonitor(go);

        // Los monitores sí se resetean si resetearMonitores está activo.
        if (esMonitor && resetearMonitores)
            return false;

        if (objetosExcluidos.Contains(go))
            return true;

        if (excluirTags != null)
        {
            for (int i = 0; i < excluirTags.Length; i++)
            {
                string tag = excluirTags[i];

                if (string.IsNullOrWhiteSpace(tag))
                    continue;

                tag = tag.Trim();
                if (!IsTagDefined(tag))
                    continue;

                if (SafeCompareTag(go, tag))
                    return true;
            }
        }

        return false;
    }

    private static bool SafeCompareTag(GameObject go, string tag)
    {
        if (go == null || string.IsNullOrWhiteSpace(tag))
            return false;

        try
        {
            return go.CompareTag(tag);
        }
        catch (UnityException)
        {
            return false;
        }
        catch
        {
            return false;
        }
    }

    private static bool IsTagDefined(string tag)
    {
        if (string.IsNullOrWhiteSpace(tag))
            return false;

#if UNITY_EDITOR
        try
        {
            string[] tags = UnityEditorInternal.InternalEditorUtility.tags;
            for (int i = 0; i < tags.Length; i++)
            {
                if (string.Equals(tags[i], tag, System.StringComparison.Ordinal))
                    return true;
            }

            return false;
        }
        catch
        {
            return false;
        }
#else
        return true;
#endif
    }

    [ContextMenu("Guardar Estado Inicial")]
    public void GuardarEstadoInicial()
    {
        ConstruirListaExcluidos();
        estados.Clear();

        if (capturarTodaLaEscena)
        {
            Transform[] todos = FindObjectsOfType<Transform>(true);

            for (int i = 0; i < todos.Length; i++)
            {
                Transform t = todos[i];

                if (t == null) continue;
                if (DebeExcluir(t.gameObject)) continue;

                RegistrarObjeto(t.gameObject);
            }
        }

        if (objetosExtra != null)
        {
            for (int i = 0; i < objetosExtra.Length; i++)
            {
                GameObject go = objetosExtra[i];

                if (go == null) continue;
                if (DebeExcluir(go)) continue;

                RegistrarObjeto(go);
            }
        }

        if (resetearMonitores && monitores != null)
        {
            for (int i = 0; i < monitores.Length; i++)
            {
                GameObject monitor = monitores[i];

                if (monitor == null) continue;

                Transform[] hijos = monitor.GetComponentsInChildren<Transform>(true);

                for (int h = 0; h < hijos.Length; h++)
                {
                    if (hijos[h] == null) continue;

                    RegistrarObjeto(hijos[h].gameObject);
                }
            }
        }

        estadosGuardados = true;

        if (mostrarLogs)
            Debug.Log($"[ResetSceneMRTK3] Estado inicial guardado. Objetos registrados: {estados.Count}");
    }

    private void RegistrarObjeto(GameObject go)
    {
        if (go == null) return;

        for (int i = 0; i < estados.Count; i++)
        {
            if (estados[i].go == go)
                return;
        }

        Transform t = go.transform;

        EstadoInicial estado = new EstadoInicial
        {
            go = go,
            transform = t,
            parent = t.parent,

            localPosition = t.localPosition,
            localRotation = t.localRotation,
            localScale = t.localScale,

            worldPosition = t.position,
            worldRotation = t.rotation,

            activeSelf = go.activeSelf
        };

        estados.Add(estado);
    }

    public void ResetearEscena()
    {
        if (resetCoroutine != null)
            StopCoroutine(resetCoroutine);

        resetCoroutine = StartCoroutine(ResetearEscenaCoroutine());
    }

    public void ResetearTodo()
    {
        ResetearEscena();
    }

    public void ResetScene()
    {
        ResetearEscena();
    }

    private IEnumerator ResetearEscenaCoroutine()
    {
        if (!estadosGuardados || estados.Count == 0)
            GuardarEstadoInicial();

        List<Behaviour> scriptsPausados = new List<Behaviour>();

        if (pausarScriptsDuranteReset)
            PausarScriptsDeMovimiento(scriptsPausados);

        if (delayReset > 0f)
            yield return new WaitForSeconds(delayReset);
        else
            yield return null;

        for (int i = 0; i < estados.Count; i++)
        {
            EstadoInicial estado = estados[i];

            if (estado == null) continue;
            if (estado.go == null) continue;
            if (estado.transform == null) continue;
            if (DebeExcluir(estado.go)) continue;

            Transform t = estado.transform;

            if (resetearActivo)
                estado.go.SetActive(estado.activeSelf);

            if (limpiarVelocidadRigidbody)
                LimpiarFisicas(estado.go);

            if (t.parent == estado.parent)
            {
                if (resetearPosicion)
                    t.localPosition = estado.localPosition;

                if (resetearRotacion)
                    t.localRotation = estado.localRotation;
            }
            else
            {
                if (resetearPosicion)
                    t.position = estado.worldPosition;

                if (resetearRotacion)
                    t.rotation = estado.worldRotation;
            }

            if (resetearEscala)
                t.localScale = estado.localScale;
        }

        yield return null;

        if (pausarScriptsDuranteReset)
            RestaurarScripts(scriptsPausados);

        resetCoroutine = null;

        if (mostrarLogs)
            Debug.Log("[ResetSceneMRTK3] Escena y monitores reseteados correctamente.");
    }

    private void PausarScriptsDeMovimiento(List<Behaviour> pausados)
    {
        if (pausados == null) return;

        MonoBehaviour[] behaviours = FindObjectsOfType<MonoBehaviour>(true);

        for (int i = 0; i < behaviours.Length; i++)
        {
            MonoBehaviour behaviour = behaviours[i];

            if (behaviour == null) continue;
            if (!behaviour.enabled) continue;
            if (behaviour.gameObject == gameObject) continue;

            string typeName = behaviour.GetType().Name;

            if (DebePausarScript(typeName))
            {
                behaviour.enabled = false;
                pausados.Add(behaviour);
            }
        }
    }

    private bool DebePausarScript(string typeName)
    {
        if (string.IsNullOrEmpty(typeName)) return false;
        if (scriptsAPausar == null) return false;

        for (int i = 0; i < scriptsAPausar.Length; i++)
        {
            string scriptName = scriptsAPausar[i];

            if (string.IsNullOrWhiteSpace(scriptName))
                continue;

            if (typeName == scriptName)
                return true;
        }

        return false;
    }

    private void RestaurarScripts(List<Behaviour> pausados)
    {
        if (pausados == null) return;

        for (int i = 0; i < pausados.Count; i++)
        {
            if (pausados[i] != null)
                pausados[i].enabled = true;
        }

        pausados.Clear();
    }

    private void LimpiarFisicas(GameObject go)
    {
        if (go == null) return;

        Rigidbody rb = go.GetComponent<Rigidbody>();

        if (rb != null)
        {
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        Rigidbody[] rbs = go.GetComponentsInChildren<Rigidbody>(true);

        for (int i = 0; i < rbs.Length; i++)
        {
            if (rbs[i] == null) continue;

            rbs[i].velocity = Vector3.zero;
            rbs[i].angularVelocity = Vector3.zero;
        }
    }

    public void ResetearSoloMonitores()
    {
        if (monitores == null) return;

        List<Behaviour> scriptsPausados = new List<Behaviour>();

        if (pausarScriptsDuranteReset)
            PausarScriptsDeMovimiento(scriptsPausados);

        for (int i = 0; i < monitores.Length; i++)
        {
            if (monitores[i] == null) continue;

            ResetearObjetoYHijos(monitores[i]);
        }

        if (pausarScriptsDuranteReset)
            RestaurarScripts(scriptsPausados);

        if (mostrarLogs)
            Debug.Log("[ResetSceneMRTK3] Solo monitores reseteados.");
    }

    private void ResetearObjetoYHijos(GameObject root)
    {
        if (root == null) return;

        Transform[] hijos = root.GetComponentsInChildren<Transform>(true);

        for (int h = 0; h < hijos.Length; h++)
        {
            if (hijos[h] == null) continue;

            ResetearObjeto(hijos[h].gameObject);
        }
    }

    public void ResetearObjeto(GameObject go)
    {
        if (go == null) return;

        for (int i = 0; i < estados.Count; i++)
        {
            EstadoInicial estado = estados[i];

            if (estado == null) continue;
            if (estado.go != go) continue;
            if (estado.transform == null) return;

            Transform t = estado.transform;

            if (limpiarVelocidadRigidbody)
                LimpiarFisicas(go);

            if (t.parent == estado.parent)
            {
                if (resetearPosicion)
                    t.localPosition = estado.localPosition;

                if (resetearRotacion)
                    t.localRotation = estado.localRotation;
            }
            else
            {
                if (resetearPosicion)
                    t.position = estado.worldPosition;

                if (resetearRotacion)
                    t.rotation = estado.worldRotation;
            }

            if (resetearEscala)
                t.localScale = estado.localScale;

            return;
        }
    }
}
