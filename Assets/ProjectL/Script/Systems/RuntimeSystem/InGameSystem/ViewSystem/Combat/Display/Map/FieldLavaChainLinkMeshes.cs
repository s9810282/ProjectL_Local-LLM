using System;
using System.Collections.Generic;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ProjectL.Systems.RuntimeSystem.InGameSystem.ViewSystem.Combat.Display.Map
{
    /// <summary>
    /// 몸통 메시(고리 여러 개가 한 덩어리로 들어 있음)를 고리 하나씩의 메시로 나눠 갖고 있습니다.
    /// 몸통을 한 덩어리로만 그리면 줄이 휠 수 없어, 출렁임이 덩어리 전체를 통째로 밀고 돌리게 됩니다. 고리마다 따로 놓고 돌릴 수 있게 나눕니다.
    /// 나눈 메시는 이 객체가 만들었으므로 <see cref="Release"/>에서 지웁니다.
    /// </summary>
    internal sealed class FieldLavaChainLinkMeshes
    {
        // 같은 자리로 볼 정점 간격입니다(몸통 메시 길이 대비). 각진 면마다 정점이 따로 저장돼 있어, 삼각형만 따라가면 고리 하나가 수십 조각으로 흩어집니다.
        // 자리가 같은 정점을 먼저 묶어야 맞물린 고리끼리는 떨어지고 고리 하나는 한 덩어리로 이어집니다.
        private const float WeldRatio = .00001f;

        private readonly Part[] _parts;

        /// <param name="source">머리 쪽 끝이 로컬 Z 최솟값인 몸통 메시입니다. Read/Write가 켜져 있어야 합니다(표가 DB를 만들 때 확인).</param>
        internal FieldLavaChainLinkMeshes(Mesh source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            var positions = new List<Vector3>();
            source.GetVertices(positions);
            int[] triangles = source.triangles;
            int vertexCount = positions.Count;
            Bounds bounds = source.bounds;

            // 1. 자리가 같은 정점과 삼각형으로 이어진 정점을 한 묶음으로 합칩니다.
            int[] parent = new int[vertexCount];
            for (int i = 0; i < vertexCount; i++)
                parent[i] = i;
            float cell = Mathf.Max(bounds.size.z * WeldRatio, float.Epsilon);
            var seen = new Dictionary<Vector3Int, int>(vertexCount);
            for (int i = 0; i < vertexCount; i++)
            {
                Vector3Int key = Vector3Int.RoundToInt(positions[i] / cell);
                if (seen.TryGetValue(key, out int first)) Union(parent, first, i);
                else seen.Add(key, i);
            }
            for (int t = 0; t + 2 < triangles.Length; t += 3)
            {
                Union(parent, triangles[t], triangles[t + 1]);
                Union(parent, triangles[t], triangles[t + 2]);
            }

            // 2. 묶음(고리)마다 정점과 삼각형을 모읍니다. 삼각형의 세 정점은 위에서 합쳤으므로 늘 같은 고리입니다.
            int[] groupOf = new int[vertexCount];
            int[] indexInGroup = new int[vertexCount];
            var groupOfRoot = new Dictionary<int, int>();
            var members = new List<List<int>>();
            for (int i = 0; i < vertexCount; i++)
            {
                int root = Find(parent, i);
                if (!groupOfRoot.TryGetValue(root, out int group))
                {
                    group = members.Count;
                    groupOfRoot.Add(root, group);
                    members.Add(new List<int>());
                }
                groupOf[i] = group;
                indexInGroup[i] = members[group].Count;
                members[group].Add(i);
            }
            var indices = new List<int>[members.Count];
            for (int group = 0; group < indices.Length; group++)
                indices[group] = new List<int>();
            for (int t = 0; t + 2 < triangles.Length; t += 3)
            {
                List<int> target = indices[groupOf[triangles[t]]];
                target.Add(indexInGroup[triangles[t]]);
                target.Add(indexInGroup[triangles[t + 1]]);
                target.Add(indexInGroup[triangles[t + 2]]);
            }

            // 3. 고리마다 메시를 만듭니다. 원본에 있는 정점 값(노멀·탄젠트·색·UV0 색·UV1 길이 마스크)은 그대로 옮깁니다.
            var normals = new List<Vector3>();
            var tangents = new List<Vector4>();
            var colors = new List<Color32>();
            var uv0 = new List<Vector2>();
            var uv1 = new List<Vector2>();
            source.GetNormals(normals);
            source.GetTangents(tangents);
            source.GetColors(colors);
            source.GetUVs(0, uv0);
            source.GetUVs(1, uv1);
            var pickedPositions = new List<Vector3>();
            var pickedNormals = new List<Vector3>();
            var pickedTangents = new List<Vector4>();
            var pickedColors = new List<Color32>();
            var pickedUv = new List<Vector2>();
            var parts = new List<Part>(members.Count);
            try
            {
                for (int group = 0; group < members.Count; group++)
                {
                    // 삼각형에 쓰이지 않는 정점만 모인 묶음은 그릴 것이 없습니다.
                    if (indices[group].Count == 0) continue;
                    List<int> picked = members[group];
                    Vector3 min = positions[picked[0]];
                    Vector3 max = min;
                    for (int i = 1; i < picked.Count; i++)
                    {
                        min = Vector3.Min(min, positions[picked[i]]);
                        max = Vector3.Max(max, positions[picked[i]]);
                    }
                    // 고리 가운데를 원점으로 옮겨 둡니다. 고리를 놓는 쪽이 가운데 자리와 회전만 정하면 됩니다.
                    Vector3 center = (min + max) * .5f;
                    pickedPositions.Clear();
                    for (int i = 0; i < picked.Count; i++)
                        pickedPositions.Add(positions[picked[i]] - center);

                    var mesh = new Mesh { name = $"{source.name}_Link{parts.Count}" };
                    // 만들다 실패해도 지울 수 있게 먼저 목록에 올립니다.
                    parts.Add(new Part(mesh, center, min.z - bounds.min.z, max.z - bounds.min.z));
                    mesh.SetVertices(pickedPositions);
                    if (Pick(normals, picked, pickedNormals)) mesh.SetNormals(pickedNormals);
                    if (Pick(tangents, picked, pickedTangents)) mesh.SetTangents(pickedTangents);
                    if (Pick(colors, picked, pickedColors)) mesh.SetColors(pickedColors);
                    if (Pick(uv0, picked, pickedUv)) mesh.SetUVs(0, pickedUv);
                    if (Pick(uv1, picked, pickedUv)) mesh.SetUVs(1, pickedUv);
                    mesh.SetTriangles(indices[group], 0);
                    // 다시 읽을 일이 없어 CPU 쪽 사본은 버립니다.
                    mesh.UploadMeshData(true);
                }
            }
            catch
            {
                Destroy(parts);
                throw;
            }
            if (parts.Count == 0)
                throw new InvalidOperationException("[FieldLavaChainLinkMeshes] 몸통 메시에 그릴 삼각형이 없습니다.");

            // 머리 쪽(로컬 Z가 작은 쪽) 고리부터 차례로 둡니다.
            parts.Sort((a, b) => a.Along.CompareTo(b.Along));
            _parts = parts.ToArray();
        }

        /// <summary>몸통 메시 하나에 들어 있는 고리 수입니다.</summary>
        internal int Count => _parts.Length;

        /// <param name="index">머리 쪽부터 센 고리 번호입니다.</param>
        internal Part this[int index] => _parts[index];

        /// <summary>나눠 만든 고리 메시를 지웁니다. 이 뒤에는 고리를 그릴 수 없습니다.</summary>
        internal void Release() => Destroy(_parts);

        private static void Destroy(IReadOnlyList<Part> parts)
        {
            for (int i = 0; i < parts.Count; i++)
            {
                Mesh mesh = parts[i].Mesh;
                if (mesh == null) continue;
                if (Application.isPlaying) Object.Destroy(mesh);
                else Object.DestroyImmediate(mesh);
            }
        }

        // 원본에 그 값이 없으면(빈 목록) 옮기지 않습니다.
        private static bool Pick<T>(List<T> source, List<int> picked, List<T> target)
        {
            if (source.Count == 0) return false;
            target.Clear();
            for (int i = 0; i < picked.Count; i++)
                target.Add(source[picked[i]]);
            return true;
        }

        private static int Find(int[] parent, int index)
        {
            while (parent[index] != index)
            {
                parent[index] = parent[parent[index]];
                index = parent[index];
            }
            return index;
        }

        private static void Union(int[] parent, int a, int b)
        {
            a = Find(parent, a);
            b = Find(parent, b);
            if (a != b) parent[b] = a;
        }

        /// <summary>고리 하나의 메시와, 원본 몸통 메시 안에서 그 고리가 있던 자리입니다.</summary>
        internal readonly struct Part
        {
            internal Part(Mesh mesh, Vector3 center, float near, float far)
            {
                Mesh = mesh;
                Center = center;
                Near = near;
                Far = far;
            }

            /// <summary>고리 메시입니다. 정점은 고리 가운데가 원점입니다.</summary>
            internal Mesh Mesh { get; }

            /// <summary>원본 몸통 메시 좌표에서 고리 가운데입니다.</summary>
            internal Vector3 Center { get; }

            /// <summary>몸통 메시의 머리 쪽 끝에서 이 고리가 시작하는 곳까지의 길이입니다(메시 단위).</summary>
            internal float Near { get; }

            /// <summary>몸통 메시의 머리 쪽 끝에서 이 고리가 끝나는 곳까지의 길이입니다(메시 단위).</summary>
            internal float Far { get; }

            /// <summary>몸통 메시의 머리 쪽 끝에서 고리 가운데까지의 길이입니다(메시 단위).</summary>
            internal float Along => (Near + Far) * .5f;
        }
    }
}
