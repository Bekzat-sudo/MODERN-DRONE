using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace ModernDrone.Core
{
    /// <summary>
    /// Draws the terrain's tree instances (windbreak trees, bushes) as ordinary renderers, so the GPU Resident Drawer
    /// batches them - instanced, GPU-culled, LOD cross-fade - instead of the terrain's tree path, which draws LOD-group
    /// prefabs one by one. Measured in the editor, Mission_01, FPV view over the tree belts: SetPass calls 1932 -> 243,
    /// CPU 14.5 -> 8.8 ms, GPU 10.3 -> 6.3 ms. Plants without LODs get a cull distance. Tree colliders stay with the terrain collider.
    /// Hierarchical LOD: each tree's last LOD is merged per 60 m cell into one mesh that takes over where the single
    /// trees drop out, so thousands of far trees become a few dozen draws per camera and shadow cascade (the GPU
    /// Resident Drawer's cost grows with instance count). Saplings and small trees just fade out there.
    ///
    /// All of this is prepared once per prototype, not once per tree: the template is trimmed of its last LOD and the
    /// mesh of that LOD is remembered, so placing a tree is one Instantiate and a matrix. Doing it per tree meant
    /// instantiating objects only to destroy them again, and a GetLODs / SetLODs pair each time - thousands of
    /// allocations in one frame. The work is also spread over frames and reported through <see cref="LoadStep"/>,
    /// so the loading screen keeps drawing instead of the game freezing on the first frame of a task.
    /// </summary>
    [RequireComponent(typeof(Terrain))]
    public sealed class TerrainTreeInstancer : MonoBehaviour
    {
        [Tooltip("Bushes and nettles (no LODs of their own) fade out below this share of the screen height. Before, "
                 + "7,000 bushes of ~2,300 triangles and 900 nettles of ~6,600 were drawn to the horizon and into every shadow cascade.")]
        [SerializeField] float smallPlantCull = 0.012f;
        [Tooltip("Cell size of the merged far-tree meshes, m. Smaller cells hand over closer to each tree's own distance.")]
        [SerializeField] float cellSize = 60f;
        [Tooltip("Trees shorter than this (saplings, garden trees) are not merged; they fade out with their last LOD.")]
        [SerializeField] float minMergedHeight = 8f;
        [Tooltip("Milliseconds of work per frame while the trees are placed. The loading screen draws in between.")]
        [SerializeField] float msPerFrame = 8f;

        sealed class Cell
        {
            public readonly Dictionary<Material, List<CombineInstance>> parts = new Dictionary<Material, List<CombineInstance>>();
            public float transition, size;
            public int count;
            public Bounds bounds;
            public bool started;
        }

        /// <summary>One submesh of a prototype's last LOD, with its place inside the tree.</summary>
        struct MergePart
        {
            public Mesh mesh;
            public int subMesh;
            public Material material;
            public Matrix4x4 local;
        }

        /// <summary>A prototype ready to be placed: its last LOD already removed and remembered.</summary>
        sealed class Template
        {
            public GameObject prefab;
            public MergePart[] parts;
            public float handover;  // screen height at which the tree's own LODs end
            public float size;      // LODGroup.size, unscaled
        }

        /// <summary>Single-LOD group so a plant without LODs is culled (cross-faded) once it is a few pixels tall; no shadows from low ones.</summary>
        void AddCull(GameObject plant)
        {
            var renderers = plant.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return;
            var b = renderers[0].bounds;
            foreach (var r in renderers) b.Encapsulate(r.bounds);
            if (b.size.y < 1.2f)
                foreach (var r in renderers) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var group = plant.AddComponent<LODGroup>();
            group.fadeMode = LODFadeMode.CrossFade;
            group.SetLODs(new[] { new LOD(smallPlantCull, renderers) });
            group.RecalculateBounds();
        }

        void Awake()
        {
            var terrain = GetComponent<Terrain>();
            if (terrain.terrainData == null || terrain.terrainData.treePrototypes.Length == 0) return;
            StartCoroutine(Place(terrain));
        }

        IEnumerator Place(Terrain terrain)
        {
            var data = terrain.terrainData;
            var protos = data.treePrototypes;
            var instances = data.treeInstances;
            LoadStep.Begin("посадки");

            // Render templates under an inactive holder (each placed tree is a copy of one).
            var holder = new GameObject("TreeTemplates");
            holder.SetActive(false);
            holder.transform.SetParent(transform, false);
            var templates = new Template[protos.Length];
            for (int i = 0; i < protos.Length; i++)
                if (protos[i].prefab != null)
                    templates[i] = Trim(Instantiate(protos[i].prefab, holder.transform));

            var root = new GameObject("Trees").transform;
            root.SetParent(transform, true);
            Vector3 origin = transform.position, size = data.size;
            var cells = new Dictionary<Vector2Int, Cell>();

            // Sort the instances by prototype, so each kind of tree is placed in one batch.
            var byProto = new List<int>[protos.Length];
            for (int i = 0; i < instances.Length; i++)
            {
                int p = instances[i].prototypeIndex;
                if (templates[p] == null) continue;
                (byProto[p] ??= new List<int>()).Add(i);
            }

            // Unity places a batch on worker threads and integrates it over several frames; a plain Instantiate
            // per tree costs about 0.18 ms here, and there are ~20,000 of them.
            AsyncInstantiateOperation.SetIntegrationTimeMS(msPerFrame);
            var clock = new System.Diagnostics.Stopwatch();
            clock.Start();
            int placed = 0;
            for (int p = 0; p < protos.Length; p++)
            {
                var list = byProto[p];
                if (list == null) continue;
                var template = templates[p];
                var positions = new Vector3[list.Count];
                var rotations = new Quaternion[list.Count];
                for (int k = 0; k < list.Count; k++)
                {
                    var t = instances[list[k]];
                    positions[k] = origin + Vector3.Scale(t.position, size);
                    rotations[k] = Quaternion.Euler(0f, t.rotation * Mathf.Rad2Deg, 0f);
                }

                var op = InstantiateAsync(template.prefab, list.Count, root, positions, rotations);
                while (!op.isDone)
                {
                    LoadStep.Report(0.8f * (placed + list.Count * op.progress) / instances.Length);
                    yield return null;
                }

                var made = op.Result;
                for (int k = 0; k < made.Length; k++)
                {
                    var t = instances[list[k]];
                    var scale = new Vector3(t.widthScale, t.heightScale, t.widthScale);
                    made[k].transform.localScale = scale;
                    Merge(template, positions[k], rotations[k], scale, cells);
                    if (clock.Elapsed.TotalMilliseconds < msPerFrame) continue;
                    yield return null;
                    clock.Restart();
                }
                placed += list.Count;
                LoadStep.Report(0.8f * placed / instances.Length);
            }

            yield return BuildCells(cells, root, clock);
            terrain.treeDistance = 0f; // the terrain stops drawing them; its tree colliders are unaffected
            LoadStep.End();
        }

        /// <summary>
        /// Prepares one prototype: strips the root colliders (the trunk capsule stays with the terrain collider),
        /// gives a plant without LODs a cull distance, and takes the last LOD off a tall tree's LOD group, keeping
        /// its meshes so every copy of this tree can go straight into its cell's merged mesh.
        /// </summary>
        Template Trim(GameObject template)
        {
            foreach (var c in template.GetComponents<Collider>()) DestroyImmediate(c);

            var group = template.GetComponent<LODGroup>();
            if (group == null)
            {
                AddCull(template);
                return new Template { prefab = template, parts = new MergePart[0] };
            }
            if (group.lodCount < 3) return new Template { prefab = template, parts = new MergePart[0] };

            var lods = group.GetLODs();
            var last = lods[lods.Length - 1];
            var trimmed = new LOD[lods.Length - 1];
            System.Array.Copy(lods, trimmed, trimmed.Length);
            group.SetLODs(trimmed);

            var parts = new List<MergePart>();
            var toRoot = template.transform.worldToLocalMatrix;
            foreach (var r in last.renderers)
            {
                if (r == null) continue;
                if (r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly
                    && r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null)
                {
                    var mats = r.sharedMaterials;
                    var local = toRoot * r.transform.localToWorldMatrix;
                    for (int sub = 0; sub < mf.sharedMesh.subMeshCount && sub < mats.Length; sub++)
                        parts.Add(new MergePart { mesh = mf.sharedMesh, subMesh = sub, material = mats[sub], local = local });
                }
                DestroyImmediate(r.gameObject == template ? (Object)r : r.gameObject);
            }

            return new Template
            {
                prefab = template,
                parts = parts.ToArray(),
                handover = lods[lods.Length - 2].screenRelativeTransitionHeight,
                size = group.size,
            };
        }

        /// <summary>Files a placed tree's last LOD in its cell, if it is tall enough to be worth merging.</summary>
        void Merge(Template template, Vector3 position, Quaternion rotation, Vector3 scale,
                   Dictionary<Vector2Int, Cell> cells)
        {
            if (template.parts.Length == 0 || template.size * scale.y < minMergedHeight) return;

            var key = new Vector2Int(Mathf.FloorToInt(position.x / cellSize), Mathf.FloorToInt(position.z / cellSize));
            if (!cells.TryGetValue(key, out var cell)) cells[key] = cell = new Cell();
            var matrix = Matrix4x4.TRS(position, rotation, scale);
            foreach (var part in template.parts)
            {
                var world = matrix * part.local;
                if (!cell.parts.TryGetValue(part.material, out var list)) cell.parts[part.material] = list = new List<CombineInstance>();
                list.Add(new CombineInstance { mesh = part.mesh, subMeshIndex = part.subMesh, transform = world });

                var b = Transformed(part.mesh.bounds, world);
                if (!cell.started) { cell.bounds = b; cell.started = true; }
                else cell.bounds.Encapsulate(b);
                cell.transition += template.handover;
                cell.size += template.size * Mathf.Max(scale.x, scale.y);
                cell.count++;
            }
        }

        /// <summary>A local bounding box placed in the world (the box around the transformed corners).</summary>
        static Bounds Transformed(Bounds b, Matrix4x4 m)
        {
            var centre = m.MultiplyPoint3x4(b.center);
            var e = b.extents;
            var size = new Vector3(
                Mathf.Abs(m.m00) * e.x + Mathf.Abs(m.m01) * e.y + Mathf.Abs(m.m02) * e.z,
                Mathf.Abs(m.m10) * e.x + Mathf.Abs(m.m11) * e.y + Mathf.Abs(m.m12) * e.z,
                Mathf.Abs(m.m20) * e.x + Mathf.Abs(m.m21) * e.y + Mathf.Abs(m.m22) * e.z) * 2f;
            return new Bounds(centre, size);
        }

        /// <summary>
        /// One mesh per cell (a submesh per material) under a LOD group whose only LOD shows it below the trees'
        /// average handover height; the group's size is the trees' average, so it switches at about the distance the
        /// single trees drop out.
        /// </summary>
        IEnumerator BuildCells(Dictionary<Vector2Int, Cell> cells, Transform root, System.Diagnostics.Stopwatch clock)
        {
            var parent = new GameObject("FarTrees").transform;
            parent.SetParent(root, false);
            int done = 0;
            foreach (var pair in cells)
            {
                done++;
                var cell = pair.Value;
                if (cell.count == 0) continue;
                var centre = cell.bounds.center;
                var subMeshes = new List<CombineInstance>();
                var materials = new List<Material>();
                foreach (var part in cell.parts)
                {
                    var merged = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                    var list = part.Value;
                    for (int i = 0; i < list.Count; i++)
                    {
                        var c = list[i];
                        c.transform = Matrix4x4.Translate(-centre) * c.transform;
                        list[i] = c;
                    }
                    merged.CombineMeshes(list.ToArray(), true, true);
                    subMeshes.Add(new CombineInstance { mesh = merged, transform = Matrix4x4.identity });
                    materials.Add(part.Key);
                }
                var mesh = new Mesh { name = $"FarTrees_{pair.Key.x}_{pair.Key.y}", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.CombineMeshes(subMeshes.ToArray(), false, false);
                foreach (var sm in subMeshes) Destroy(sm.mesh);
                mesh.RecalculateBounds();

                var go = new GameObject(mesh.name);
                go.transform.SetParent(parent, false);
                go.transform.position = centre;
                go.layer = gameObject.layer;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = materials.ToArray();
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // as the trees' own last LOD
                var group = go.AddComponent<LODGroup>();
                group.fadeMode = LODFadeMode.CrossFade;
                group.localReferencePoint = Vector3.zero;
                group.size = cell.size / cell.count;
                // LOD 0 is empty (the single trees are showing); LOD 1 is the merged mesh until it is a dot.
                group.SetLODs(new[] { new LOD(cell.transition / cell.count, new Renderer[0]), new LOD(0.002f, new Renderer[] { mr }) });

                if (clock.Elapsed.TotalMilliseconds < msPerFrame) continue;
                LoadStep.Report(0.8f + 0.2f * done / cells.Count);
                yield return null;
                clock.Restart();
            }
        }
    }
}
