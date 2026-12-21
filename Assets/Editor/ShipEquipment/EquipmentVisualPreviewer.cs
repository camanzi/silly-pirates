using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Edit-mode preview of the equipment level visuals. Under the visual root of every <see cref="ShipEquipment"/> in
/// the loaded scenes and in the open Prefab Mode stage it instantiates the visual prefab the starting level will
/// swap in when the equipment loads (<see cref="ShipEquipment.GetPreviewVisual"/> decides which, the same rules
/// as <c>ApplyLevel</c>). Always on, starting level only. When the starting level does not exist or has no visual
/// prefab it shows the <see cref="MissingVisualPlaceholder"/> instead, and logs one warning per configuration.
/// <para>The preview is never persisted. Every object of the instance carries <see cref="PreviewFlags"/>:
/// <c>DontSave</c> keeps it out of scene and prefab files (and out of builds), so it never becomes a prefab
/// instance override and never dirties the scene, which also means it must be created without the Undo API;
/// <c>NotEditable</c> keeps it read-only in the Inspector. It stays visible in the Hierarchy and pickable in the
/// Scene view, and picking it selects the owning equipment instead.</para>
/// <para>Its colliders are disabled, so the collider footprint (and its editor overlay) never sees them; the
/// validation reports any solid collider in a level visual as an error anyway.</para>
/// <para>Lifecycle: every trigger only schedules one debounced <see cref="Reconcile"/> (next editor update), which is
/// idempotent and rebuilds only the equipment whose expected visual changed. All previews are destroyed before
/// entering Play (so <c>ApplyLevel</c> starts from the authored hierarchy) and before an assembly reload (the
/// static bookkeeping would be lost); the objects that survive anyway (a crash, a reload that skipped the
/// callback) are found by name prefix and flags, with no runtime marker component, and swept on load.</para>
/// </summary>
[InitializeOnLoad]
internal static class EquipmentVisualPreviewer
{
    /// <summary>Name prefix of a preview instance's root: together with the flags it identifies orphans.</summary>
    internal const string NamePrefix = "[Level Preview] ";

    internal const HideFlags PreviewFlags = HideFlags.DontSave | HideFlags.NotEditable;

    private sealed class Preview
    {
        public ShipEquipment Equipment;
        public GameObject Instance;
        public EquipmentVisualOutcome Outcome;
        public GameObject Prefab; // Null for a placeholder.
        public Transform Root;
    }

    private static readonly List<Preview> Previews = new List<Preview>();

    // The placeholder warning last logged per equipment: logged again only when the configuration (and so the
    // text) changes, never on every reconcile. Reset by a domain reload, which therefore reports each once more.
    private static readonly Dictionary<ShipEquipment, string> ReportedPlaceholders = new Dictionary<ShipEquipment, string>();
    private static readonly List<ShipEquipment> ReportedBuffer = new List<ShipEquipment>();

    // Visual prefabs reimported since the last reconcile: their previews are rebuilt even if the reference is unchanged.
    private static readonly HashSet<string> StalePrefabPaths = new HashSet<string>();

    // Scratch buffers, main thread only.
    private static readonly List<ShipEquipment> Equipment = new List<ShipEquipment>();
    private static readonly List<ShipEquipment> EquipmentBuffer = new List<ShipEquipment>();
    private static readonly List<GameObject> SceneRoots = new List<GameObject>();
    private static readonly List<Transform> TransformBuffer = new List<Transform>();
    private static readonly List<Collider> ColliderBuffer = new List<Collider>();
    private static readonly List<Component> ComponentBuffer = new List<Component>();

    private static bool _scheduled;
    private static bool _sweepPending;

    static EquipmentVisualPreviewer()
    {
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        AssemblyReloadEvents.beforeAssemblyReload += DestroyAll;
        EditorSceneManager.sceneOpened += (_, _) => RequestReconcile();
        EditorSceneManager.sceneClosed += _ => RequestReconcile();
        PrefabStage.prefabStageOpened += _ => RequestReconcile();
        PrefabStage.prefabStageClosing += _ => RequestReconcile();
        EditorApplication.hierarchyChanged += RequestReconcile;
        ObjectChangeEvents.changesPublished += OnChangesPublished;
        Undo.undoRedoPerformed += RequestReconcile;
        Selection.selectionChanged += RedirectSelection;

        // After a domain reload the bookkeeping is empty: whatever preview is still in the scenes is an orphan.
        RequestReconcile(sweepOrphans: true);
    }

    #region Scheduling

    private static void RequestReconcile() => RequestReconcile(false);

    private static void RequestReconcile(bool sweepOrphans)
    {
        _sweepPending |= sweepOrphans;
        if (_scheduled) return;
        _scheduled = true;
        // A one-shot update callback rather than delayCall: observed in this project, delayCall can stay pending
        // indefinitely while the Editor is unfocused, whereas update keeps being pumped.
        EditorApplication.update += Reconcile;
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange change)
    {
        switch (change)
        {
            case PlayModeStateChange.ExitingEditMode:
                // Before the scene is handed to Play: ApplyLevel must find only the authored hierarchy. The sweep
                // also catches untracked leftovers, once per Play.
                DestroyAll();
                SweepOrphans();
                break;
            case PlayModeStateChange.EnteredEditMode:
                RequestReconcile(sweepOrphans: true);
                break;
        }
    }

    private static void OnChangesPublished(ref ObjectChangeEventStream stream)
    {
        for (int i = 0; i < stream.length; i++)
        {
            if (IsRelevant(ref stream, i))
            {
                RequestReconcile();
                return;
            }
        }
    }

    /// <summary>
    /// Only the changes that can alter which visual an equipment shows, so that dragging an unrelated value in an
    /// Inspector does not reconcile on every frame.
    /// </summary>
    private static bool IsRelevant(ref ObjectChangeEventStream stream, int index)
    {
        switch (stream.GetEventType(index))
        {
            case ObjectChangeKind.ChangeGameObjectOrComponentProperties:
            {
                stream.GetChangeGameObjectOrComponentPropertiesEvent(index, out var data);
                Object changed = EditorUtility.EntityIdToObject(data.instanceId);
                // A GameObject change covers activation and the like; a component change must be the equipment.
                return changed is ShipEquipment
                       || (changed is GameObject go && go.TryGetComponent(out ShipEquipment _));
            }
            case ObjectChangeKind.ChangeAssetObjectProperties:
            {
                stream.GetChangeAssetObjectPropertiesEvent(index, out var data);
                return EditorUtility.EntityIdToObject(data.instanceId) is EquipmentDefinitionSO;
            }
            case ObjectChangeKind.ChangeScene:
            case ObjectChangeKind.CreateGameObjectHierarchy:
            case ObjectChangeKind.ChangeGameObjectStructureHierarchy:
            case ObjectChangeKind.ChangeGameObjectStructure:
            case ObjectChangeKind.ChangeGameObjectParent:
            case ObjectChangeKind.DestroyGameObjectHierarchy:
            case ObjectChangeKind.UpdatePrefabInstances:
                return true;
            default:
                return false;
        }
    }

    /// <summary>Called by <see cref="VisualPrefabPostprocessor"/>: a reimported visual prefab refreshes its previews.</summary>
    private static void OnAssetsImported(string[] importedAssets, string[] deletedAssets)
    {
        bool any = false;
        for (int i = 0; i < importedAssets.Length; i++)
        {
            if (!importedAssets[i].EndsWith(".prefab") && !importedAssets[i].EndsWith(".asset")) continue;
            if (importedAssets[i].EndsWith(".prefab")) StalePrefabPaths.Add(importedAssets[i]);
            any = true;
        }
        any |= deletedAssets.Length > 0;
        if (any) RequestReconcile();
    }

    private sealed class VisualPrefabPostprocessor : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets,
                                                   string[] movedAssets, string[] movedFromAssetPaths)
            => OnAssetsImported(importedAssets, deletedAssets);
    }

    #endregion

    #region Reconcile

    private static bool CanPreview => !EditorApplication.isPlayingOrWillChangePlaymode;

    /// <summary>
    /// Brings every preview in line with its equipment's configuration: creates the missing ones, rebuilds the
    /// ones whose prefab or root changed (or whose prefab was reimported), drops those of equipment that are gone.
    /// Idempotent: a second run without changes in between touches nothing.
    /// </summary>
    private static void Reconcile()
    {
        // Never touch the scenes in the middle of an import or a compilation: stay scheduled until it is over.
        if (EditorApplication.isUpdating || EditorApplication.isCompiling) return;

        EditorApplication.update -= Reconcile;
        _scheduled = false;
        if (!CanPreview) return;

        if (_sweepPending)
        {
            _sweepPending = false;
            SweepOrphans();
        }

        CollectEquipment(Equipment);

        // Equipment destroyed or unloaded (scene closed, prefab stage closed) since the last run.
        for (int i = Previews.Count - 1; i >= 0; i--)
        {
            Preview preview = Previews[i];
            if (preview.Equipment != null && Equipment.Contains(preview.Equipment)) continue;
            DestroyInstance(preview.Instance);
            Previews.RemoveAt(i);
        }

        for (int i = 0; i < Equipment.Count; i++)
            ReconcileOne(Equipment[i]);

        ForgetReportsOfMissingEquipment();
        StalePrefabPaths.Clear();
        Equipment.Clear();
    }

    private static void ReconcileOne(ShipEquipment equipment)
    {
        EquipmentVisualOutcome outcome = equipment.GetPreviewVisual(out GameObject prefab, out Transform root,
                                                                    out int resolvedLevel);
        bool placeholder = outcome.IsPlaceholder();
        bool wanted = outcome == EquipmentVisualOutcome.Visual || placeholder;
        ReportPlaceholder(equipment, placeholder ? equipment.DescribePreviewPlaceholder(outcome, resolvedLevel) : null);
        Preview preview = Find(equipment);

        bool upToDate = preview != null && wanted
                        && preview.Instance != null
                        && preview.Outcome == outcome
                        && preview.Prefab == prefab
                        && preview.Root == root
                        && preview.Instance.transform.parent == root
                        && (prefab == null || !StalePrefabPaths.Contains(AssetDatabase.GetAssetPath(prefab)));

        if (!upToDate)
        {
            if (preview != null)
            {
                DestroyInstance(preview.Instance);
                Previews.Remove(preview);
                preview = null;
            }

            if (wanted)
            {
                preview = new Preview
                {
                    Equipment = equipment, Outcome = outcome, Prefab = prefab, Root = root,
                    Instance = placeholder ? CreatePlaceholder(root) : Create(prefab, root)
                };
                Previews.Add(preview);
            }
        }

        // Strays under the current root: a preview left behind by a previous domain or a duplicated equipment
        // (duplicating does not copy DontSave children, but a script could have copied them).
        if (root != null) DestroyStrays(root, preview?.Instance);
    }

    private static Preview Find(ShipEquipment equipment)
    {
        for (int i = 0; i < Previews.Count; i++)
            if (Previews[i].Equipment == equipment) return Previews[i];
        return null;
    }

    /// <summary>
    /// Logs the placeholder warning of <paramref name="equipment"/> once per configuration: only when
    /// <paramref name="message"/> differs from the last one logged. A null message (no placeholder) clears it,
    /// so the same problem coming back is reported again.
    /// </summary>
    private static void ReportPlaceholder(ShipEquipment equipment, string message)
    {
        if (message == null)
        {
            ReportedPlaceholders.Remove(equipment);
            return;
        }

        if (ReportedPlaceholders.TryGetValue(equipment, out string reported) && reported == message) return;

        ReportedPlaceholders[equipment] = message;
        Debug.LogWarning($"[{nameof(EquipmentVisualPreviewer)}] '{equipment.name}': {message}", equipment);
    }

    /// <summary>Drops the reports of equipment no longer collected (destroyed, or its scene/stage closed).</summary>
    private static void ForgetReportsOfMissingEquipment()
    {
        foreach (ShipEquipment reported in ReportedPlaceholders.Keys)
            if (reported == null || !Equipment.Contains(reported)) ReportedBuffer.Add(reported);

        for (int i = 0; i < ReportedBuffer.Count; i++) ReportedPlaceholders.Remove(ReportedBuffer[i]);
        ReportedBuffer.Clear();
    }

    /// <summary>Every equipment of the loaded scenes and of the open Prefab Mode stage, inactive ones included.</summary>
    private static void CollectEquipment(List<ShipEquipment> results)
    {
        results.Clear();
        for (int s = 0; s < SceneManager.sceneCount; s++)
            CollectEquipment(SceneManager.GetSceneAt(s), results);

        PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
        if (stage != null) CollectEquipment(stage.scene, results);
    }

    private static void CollectEquipment(Scene scene, List<ShipEquipment> results)
    {
        if (!scene.IsValid() || !scene.isLoaded) return;

        scene.GetRootGameObjects(SceneRoots);
        for (int r = 0; r < SceneRoots.Count; r++)
        {
            SceneRoots[r].GetComponentsInChildren(true, EquipmentBuffer);
            results.AddRange(EquipmentBuffer);
        }
        SceneRoots.Clear();
        EquipmentBuffer.Clear();
    }

    #endregion

    #region Instances

    private static GameObject Create(GameObject prefab, Transform root)
    {
        // Plain Instantiate, never PrefabUtility.InstantiatePrefab nor the Undo API: the preview is a throwaway
        // copy with no link to its prefab and no trace in the undo history.
        GameObject instance = Object.Instantiate(prefab, root, false);
        instance.name = NamePrefix + prefab.name;
        MakePreview(instance);
        return instance;
    }

    /// <summary>The same placeholder <c>ApplyLevel</c> swaps in, as a preview (it already has no collider).</summary>
    private static GameObject CreatePlaceholder(Transform root)
    {
        GameObject instance = MissingVisualPlaceholder.Create(root);
        instance.name = NamePrefix + MissingVisualPlaceholder.Name;
        MakePreview(instance);
        return instance;
    }

    /// <summary>Preview flags on every object and component of the instance, and its colliders disabled.</summary>
    private static void MakePreview(GameObject instance)
    {
        instance.GetComponentsInChildren(true, TransformBuffer);
        for (int i = 0; i < TransformBuffer.Count; i++)
        {
            GameObject node = TransformBuffer[i].gameObject;
            node.hideFlags = PreviewFlags;
            node.GetComponents(ComponentBuffer);
            for (int c = 0; c < ComponentBuffer.Count; c++)
                if (ComponentBuffer[c] != null) ComponentBuffer[c].hideFlags = PreviewFlags;
        }
        TransformBuffer.Clear();
        ComponentBuffer.Clear();

        // The footprint is the equipment root's business: a preview must never add cells to it.
        instance.GetComponentsInChildren(true, ColliderBuffer);
        for (int i = 0; i < ColliderBuffer.Count; i++) ColliderBuffer[i].enabled = false;
        ColliderBuffer.Clear();
    }

    private static void DestroyInstance(GameObject instance)
    {
        if (instance != null) Object.DestroyImmediate(instance);
    }

    /// <summary>Destroys every preview root directly under <paramref name="root"/> except <paramref name="keep"/>.</summary>
    private static void DestroyStrays(Transform root, GameObject keep)
    {
        for (int i = root.childCount - 1; i >= 0; i--)
        {
            GameObject child = root.GetChild(i).gameObject;
            if (child != keep && IsPreviewRoot(child)) Object.DestroyImmediate(child);
        }
    }

    /// <summary>Destroys every tracked preview. Safe to call at any time, including during a reload.</summary>
    private static void DestroyAll()
    {
        for (int i = 0; i < Previews.Count; i++) DestroyInstance(Previews[i].Instance);
        Previews.Clear();
    }

    /// <summary>
    /// Full walk of the loaded scenes and the prefab stage for preview roots nobody tracks. Only run when the
    /// bookkeeping may have been lost (domain reload, back from Play), never on ordinary edits.
    /// </summary>
    private static void SweepOrphans()
    {
        for (int s = 0; s < SceneManager.sceneCount; s++) SweepOrphans(SceneManager.GetSceneAt(s));
        PrefabStage stage = PrefabStageUtility.GetCurrentPrefabStage();
        if (stage != null) SweepOrphans(stage.scene);
    }

    private static void SweepOrphans(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded) return;

        scene.GetRootGameObjects(SceneRoots);
        for (int r = 0; r < SceneRoots.Count; r++)
        {
            SceneRoots[r].GetComponentsInChildren(true, TransformBuffer);
            for (int i = 0; i < TransformBuffer.Count; i++)
            {
                // A parent destroyed earlier in this loop takes its children with it.
                Transform node = TransformBuffer[i];
                if (node != null && IsPreviewRoot(node.gameObject) && Find(node.gameObject) == null)
                    Object.DestroyImmediate(node.gameObject);
            }
        }
        SceneRoots.Clear();
        TransformBuffer.Clear();
    }

    private static Preview Find(GameObject instance)
    {
        for (int i = 0; i < Previews.Count; i++)
            if (Previews[i].Instance == instance) return Previews[i];
        return null;
    }

    /// <summary>The root of a preview instance: the name prefix plus the flags (a saved object never has DontSave).</summary>
    internal static bool IsPreviewRoot(GameObject go)
        => HasPreviewFlags(go) && go.name.StartsWith(NamePrefix, System.StringComparison.Ordinal);

    private static bool HasPreviewFlags(GameObject go) => (go.hideFlags & PreviewFlags) == PreviewFlags;

    #endregion

    #region Selection

    /// <summary>Picking a preview in the Scene view selects its equipment: the preview itself is read-only.</summary>
    private static void RedirectSelection()
    {
        GameObject[] selected = Selection.gameObjects;
        bool redirected = false;
        for (int i = 0; i < selected.Length; i++)
        {
            GameObject owner = OwnerOf(selected[i]);
            if (owner == null) continue;
            selected[i] = owner;
            redirected = true;
        }

        if (redirected) Selection.objects = selected;
    }

    /// <summary>The equipment that owns <paramref name="go"/> when it is part of a preview, otherwise null.</summary>
    private static GameObject OwnerOf(GameObject go)
    {
        if (go == null || !HasPreviewFlags(go)) return null;

        for (Transform node = go.transform; node != null; node = node.parent)
        {
            if (!IsPreviewRoot(node.gameObject)) continue;
            ShipEquipment equipment = node.parent != null ? node.parent.GetComponentInParent<ShipEquipment>(true) : null;
            return equipment != null ? equipment.gameObject : null;
        }
        return null;
    }

    #endregion
}
