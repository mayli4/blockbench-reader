using System.Text.Json;

namespace BlockbenchReader;

public static partial class BbModelReader
{
    private static BbElement ReadElement(JsonElement el)
    {
        string type = Str(el, "type") ?? InferType(el);
        string uuid = Str(el, "uuid") ?? "";
        string name = Str(el, "name") ?? "";
        var origin = Vec3Of(el, "origin");
        var rotation = Vec3Of(el, "rotation");
        int color = Int(el, "color");
        bool export = Bool(el, "export", defaultValue: true);

        return type switch
        {
            "cube" => new BbCube(uuid, name, origin, rotation, color, export,
                Vec3Of(el, "from"), Vec3Of(el, "to"), RectFaces(el),
                Float(el, "inflate"), Bool(el, "shade", defaultValue: true)),
            "mesh" => new BbMesh(uuid, name, origin, rotation, color, export,
                ReadVertices(el), ReadMeshFaces(el), Str(el, "shading") ?? ""),
            "billboard" => new BbBillboard(uuid, name, origin, rotation, color, export,
                Get(el, "position") is null ? origin : Vec3Of(el, "position"),
                Vec2Of(el, "size"), Vec2Of(el, "offset"), RectFaces(el), Str(el, "facing_mode") ?? ""),
            "bounding_box" => new BbBoundingBox(uuid, name, origin, rotation, color, export,
                Vec3Of(el, "from"), Vec3Of(el, "to")),
            "armature_bone" => new BbArmatureBone(uuid, name, origin, rotation, color, export,
                Float(el, "length"), Float(el, "width"), ReadVertexWeights(el)),
            "armature" => new BbUnknownElement(uuid, name, origin, rotation, color, export, type, el.Clone()),
            _ => new BbUnknownElement(uuid, name, origin, rotation, color, export, type, el.Clone()),
        };
    }

    private static string InferType(JsonElement el)
    {
        if (Get(el, "vertices") is { ValueKind: JsonValueKind.Object }) return "mesh";
        if (Get(el, "position") is { ValueKind: JsonValueKind.Array }) return "billboard";
        if (Get(el, "from") is not null && Get(el, "faces") is not null) return "cube";
        return "unknown";
    }

    private static BbVertex[] ReadVertices(JsonElement el) {
        if (Get(el, "vertices") is not { ValueKind: JsonValueKind.Object } verts)
            return [];
        
        var result = new List<BbVertex>();
        foreach (var prop in verts.EnumerateObject())
        {
            var f = Floats(prop.Value, 3);
            result.Add(new BbVertex(prop.Name, new Vec3(f[0], f[1], f[2])));
        }
        return [.. result];
    }

    private static BbMeshFace[] ReadMeshFaces(JsonElement el) {
        if (Get(el, "faces") is not { ValueKind: JsonValueKind.Object } faces)
            return [];
        var result = new List<BbMeshFace>();
        foreach (var prop in faces.EnumerateObject())
        {
            var face = prop.Value;
            var keys = Arr(face, "vertices")
                .Select(v => v.ValueKind == JsonValueKind.String ? v.GetString()! : "")
                .Where(k => k.Length > 0)
                .ToArray();
            int tint = Get(face, "tint") is { ValueKind: JsonValueKind.Number } t ? t.GetInt32() : -1;
            result.Add(new BbMeshFace(prop.Name, keys, ReadMeshUvs(face), TextureRefOf(face), tint));
        }
        return [.. result];
    }

    private static BbMeshUv[] ReadMeshUvs(JsonElement face) {
        if (Get(face, "uv") is not { ValueKind: JsonValueKind.Object } uvs)
            return [];
        
        var result = new List<BbMeshUv>();
        foreach (var prop in uvs.EnumerateObject())
        {
            var f = Floats(prop.Value, 2);
            result.Add(new BbMeshUv(prop.Name, new Vec2(f[0], f[1])));
        }
        return [.. result];
    }

    private static BbVertexWeight[] ReadVertexWeights(JsonElement el) {
        if (Get(el, "vertex_weights") is not { ValueKind: JsonValueKind.Object } weights)
            return [];
        var result = new List<BbVertexWeight>();
        foreach (var prop in weights.EnumerateObject())
            result.Add(new BbVertexWeight(prop.Name,
                prop.Value.ValueKind == JsonValueKind.Number ? prop.Value.GetSingle() : 0f));
        return [.. result];
    }
}
