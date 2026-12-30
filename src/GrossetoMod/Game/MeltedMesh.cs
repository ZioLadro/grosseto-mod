using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>
/// The shape of a thing that the game has melted into the map of Hyland Point, where it can only be drawn in its own
/// place. It is read back from the graphics card while the game runs: nothing of the game is in the mod.
/// </summary>
internal static class MeltedMesh
{
    /// <summary>In the space of the thing itself.</summary>
    public static Mesh Copy(MeshRenderer from, string name)
    {
        var melted = from.GetComponent<MeshFilter>().sharedMesh;
        if (melted == null) throw new InvalidOperationException($"{from.name} has no shape");
        if (!from.isPartOfStaticBatch) return melted;
        if (melted.GetVertexAttributeFormat(VertexAttribute.Position) != VertexAttributeFormat.Float32) throw new InvalidOperationException("corners in an unknown format");
        var toLocal = from.transform.worldToLocalMatrix;
        List<Vector3> corners = new(), normals = new();
        var uvs = new List<Vector2>();
        // One piece for each material, one after the other.
        var pieces = new List<int[]>();
        for (var piece = 0; piece < from.sharedMaterials.Length; piece++)
        {
            var part = melted.GetSubMesh(from.subMeshStartIndex + piece);
            if (part.topology != MeshTopology.Triangles) throw new InvalidOperationException("not made of triangles");
            var (first, corner, normal, uv) = (corners.Count, Read(melted, VertexAttribute.Position, part), Read(melted, VertexAttribute.Normal, part), Read(melted, VertexAttribute.TexCoord0, part));
            for (var i = 0; i < part.vertexCount; i++)
            {
                corners.Add(toLocal.MultiplyPoint3x4(new Vector3(corner(i, 0), corner(i, 1), corner(i, 2))));
                normals.Add(toLocal.MultiplyVector(new Vector3(normal(i, 0), normal(i, 1), normal(i, 2))).normalized);
                uvs.Add(new Vector2(uv(i, 0), uv(i, 1)));
            }
            pieces.Add(Indices(melted, part).Select(i => first + i).ToArray());
        }

        var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
        mesh.vertices = new Il2CppStructArray<Vector3>(corners.ToArray());
        mesh.uv = new Il2CppStructArray<Vector2>(uvs.ToArray());
        mesh.normals = new Il2CppStructArray<Vector3>(normals.ToArray());
        mesh.subMeshCount = pieces.Count;
        for (var i = 0; i < pieces.Count; i++) mesh.SetTriangles(new Il2CppStructArray<int>(pieces[i]), i);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        // Read from the wrong place it would still be a shape, but not this one.
        var (room, size) = (from.bounds.size, Vector3.zero);
        for (var axis = 0; axis < 3; axis++) size[axis] = Size(corners, from.transform.localToWorldMatrix, axis);
        if ((room - size).magnitude > 0.05f) throw new InvalidOperationException($"it should be {room} and is {size}");
        return mesh;
    }

    private static float Size(List<Vector3> corners, Matrix4x4 toWorld, int axis)
    {
        var along = corners.Select(c => toWorld.MultiplyPoint3x4(c)[axis]).ToList();
        return along.Max() - along.Min();
    }

    private static Func<int, int, float> Read(Mesh mesh, VertexAttribute what, SubMeshDescriptor part)
    {
        if (!mesh.HasVertexAttribute(what)) throw new InvalidOperationException($"no {what}");
        var stream = mesh.GetVertexAttributeStream(what);
        var (offset, stride, format) = (mesh.GetVertexAttributeOffset(what), mesh.GetVertexBufferStride(stream), mesh.GetVertexAttributeFormat(what));
        var data = Bytes(mesh.GetVertexBuffer(stream), part.firstVertex * stride, part.vertexCount * stride);
        return format switch
        {
            VertexAttributeFormat.Float32 => (i, axis) => BitConverter.ToSingle(data, i * stride + offset + axis * 4),
            VertexAttributeFormat.Float16 => (i, axis) => (float)BitConverter.ToHalf(data, i * stride + offset + axis * 2),
            VertexAttributeFormat.SNorm16 => (i, axis) => BitConverter.ToInt16(data, i * stride + offset + axis * 2) / 32767f,
            VertexAttributeFormat.UNorm16 => (i, axis) => BitConverter.ToUInt16(data, i * stride + offset + axis * 2) / 65535f,
            VertexAttributeFormat.SNorm8 => (i, axis) => (sbyte)data[i * stride + offset + axis] / 127f,
            _ => throw new InvalidOperationException($"{what} in an unknown format: {format}"),
        };
    }

    private static int[] Indices(Mesh mesh, SubMeshDescriptor part)
    {
        var size = mesh.indexFormat == IndexFormat.UInt16 ? 2 : 4;
        var data = Bytes(mesh.GetIndexBuffer(), part.indexStart * size, part.indexCount * size);
        var indices = new int[part.indexCount];
        for (var i = 0; i < indices.Length; i++)
        {
            indices[i] = (size == 2 ? BitConverter.ToUInt16(data, i * 2) : BitConverter.ToInt32(data, i * 4)) + part.baseVertex - part.firstVertex;
            if (indices[i] < 0 || indices[i] >= part.vertexCount) throw new InvalidOperationException("its piece of the map makes no sense");
        }
        return indices;
    }

    private static byte[] Bytes(GraphicsBuffer buffer, int from, int count)
    {
        try
        {
            // The buffer is counted in its own elements, whatever is asked for.
            var stride = buffer.stride;
            var first = from / stride;
            var data = new Il2CppStructArray<byte>((from + count + stride - 1) / stride * stride - first * stride);
            // The public method asks for something that the game has left out.
            buffer.InternalGetData(data.Cast<Il2CppSystem.Array>(), 0, first * stride, data.Length, 1);
            var bytes = new byte[count];
            for (var i = 0; i < count; i++) bytes[i] = data[from - first * stride + i];
            return bytes;
        }
        finally
        {
            buffer.Dispose();
        }
    }
}
