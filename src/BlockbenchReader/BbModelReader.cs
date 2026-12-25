using System.Text.Json;

namespace BlockbenchReader;

public static partial class BbModelReader {
    public static BbModel Load(string path) {
        using var stream = File.OpenRead(path);
        return Load(stream);
    }

    public static BbModel Load(Stream stream) {
        using var doc = JsonDocument.Parse(stream);
        try {
            return ReadModel(doc.RootElement);
        }
        catch (InvalidDataException) {
            throw;
        }
        
        catch (Exception e) when (e is KeyNotFoundException or FormatException or InvalidOperationException) {
            throw new InvalidDataException(e.Message, e);
        }
    }

    public static BbModel Parse(string json) {
        using var doc = JsonDocument.Parse(json);
        try {
            return ReadModel(doc.RootElement);
        }
        catch (InvalidDataException) {
            throw;
        }
        catch (Exception e) when (e is KeyNotFoundException or FormatException or InvalidOperationException) {
            throw new InvalidDataException(e.Message, e);
        }
    }

    private static BbModel ReadModel(JsonElement root) {
        var metaEl = Get(root, "meta");
        var meta = metaEl is { } m
            ? new BbMeta(Str(m, "format_version") ?? "", Str(m, "model_format") ?? "", Bool(m, "box_uv"))
            : new BbMeta("", "", false);

        var resEl = Get(root, "resolution");
        var resolution = resEl is { } r
            ? new BbResolution(Int(r, "width"), Int(r, "height"))
            : new BbResolution(16, 16);

        return new BbModel(
            Meta: meta,
            Name: Str(root, "name") ?? "",
            ModelIdentifier: Str(root, "model_identifier"),
            Resolution: resolution,
            Elements: Arr(root, "elements").Select(ReadElement).ToArray(),
            Groups: Arr(root, "groups").Select(ReadGroup).ToArray(),
            Outliner: Arr(root, "outliner").Select(ReadOutlinerNode).ToArray(),
            Textures: Arr(root, "textures").Select(ReadTexture).ToArray()
        );
    }

    private static BbGroup ReadGroup(JsonElement el) {
        var children = new List<string>();
        foreach (var c in Arr(el, "children")) {
            if (c.ValueKind == JsonValueKind.String) children.Add(c.GetString()!);
            else if (Str(c, "uuid") is { } u) children.Add(u);
        }
        
        return new BbGroup(
            Uuid: Req(el, "uuid"),
            Name: Str(el, "name") ?? "",
            Origin: Vec3Of(el, "origin"),
            Rotation: Vec3Of(el, "rotation"),
            ChildUuids: [.. children]
        );
    }

    private static BbOutlinerNode ReadOutlinerNode(JsonElement el) {
        if (el.ValueKind == JsonValueKind.String)
            return new OutlinerElementReference(el.GetString()!);
        return new OutlinerNode(
            Uuid: Req(el, "uuid"),
            IsOpen: Bool(el, "isOpen"),
            Children: Arr(el, "children").Select(ReadOutlinerNode).ToArray()
        );
    }

    private static BbTexture ReadTexture(JsonElement el) {
        return new BbTexture(
            Uuid: Str(el, "uuid") ?? "",
            Name: Str(el, "name") ?? "",
            Id: ScalarString(el, "id") ?? "",
            RelativePath: Str(el, "relative_path") ?? "",
            Width: Int(el, "width"),
            Height: Int(el, "height"),
            UvWidth: Int(el, "uv_width"),
            UvHeight: Int(el, "uv_height"),
            Visible: Bool(el, "visible", defaultValue: true),
            Particle: Bool(el, "particle"),
            EmbeddedImageData: DecodeDataUri(Str(el, "source"))
        );
    }

    private static byte[]? DecodeDataUri(string? source) {
        if (string.IsNullOrEmpty(source) || !source.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            return null;
        int comma = source.IndexOf(',');
        if (comma < 0 || !source[..comma].Contains("base64", StringComparison.OrdinalIgnoreCase))
            return null;
        try { return Convert.FromBase64String(source[(comma + 1)..]); }
        catch (FormatException) { return null; }
    }


    private static JsonElement? Get(JsonElement el, string name) => el.ValueKind == JsonValueKind.Object && el.TryGetProperty(name, out var v) ? v : null;

    private static IEnumerable<JsonElement> Arr(JsonElement el, string name) => Get(el, name) is { ValueKind: JsonValueKind.Array } a ? a.EnumerateArray() : [];

    private static string Req(JsonElement el, string name) => Str(el, name) ?? throw new InvalidDataException($"Missing required field '{name}'");

    private static string? Str(JsonElement el, string name) => Get(el, name) is { ValueKind: JsonValueKind.String } v ? v.GetString() : null;

    private static string? ScalarString(JsonElement el, string name) => Get(el, name) switch {
        { ValueKind: JsonValueKind.String } v => v.GetString(),
        { ValueKind: JsonValueKind.Number } v => v.GetRawText(),
        _ => null,
    };

    private static int Int(JsonElement el, string name) => Get(el, name) switch {
        { ValueKind: JsonValueKind.Number } v when v.TryGetInt32(out var i) => i,
        { ValueKind: JsonValueKind.Number } v => (int)v.GetDouble(),
        { ValueKind: JsonValueKind.String } v when int.TryParse(v.GetString(), out var i) => i,
        _ => 0,
    };

    private static float Float(JsonElement el, string name) => Get(el, name) switch {
        { ValueKind: JsonValueKind.Number } v => v.GetSingle(),
        { ValueKind: JsonValueKind.String } v when float.TryParse(v.GetString(), out var f) => f,
        _ => 0f,
    };

    private static bool Bool(JsonElement el, string name, bool defaultValue = false) =>
        Get(el, name) is { } v ? v.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Number => v.GetDouble() != 0,
            _ => defaultValue,
        } : defaultValue;

    private static float[] Floats(JsonElement? el, int count) {
        var result = new float[count];
        if (el is { ValueKind: JsonValueKind.Array } a) {
            int i = 0;
            foreach (var item in a.EnumerateArray()) {
                if (i >= count) break;
                result[i++] = item.ValueKind == JsonValueKind.Number ? item.GetSingle() : 0f;
            }
        }
        return result;
    }

    private static Vec3 Vec3Of(JsonElement el, string name) {
        var f = Floats(Get(el, name), 3);
        return new Vec3(f[0], f[1], f[2]);
    }

    private static Vec2 Vec2Of(JsonElement el, string name) {
        var f = Floats(Get(el, name), 2);
        return new Vec2(f[0], f[1]);
    }

    private static UvRect? UvRectOf(JsonElement el) {
        var f = Floats(Get(el, "uv"), 4);
        return Get(el, "uv") is { ValueKind: JsonValueKind.Array } ? new UvRect(f[0], f[1], f[2], f[3]) : null;
    }

    private static BbTextureRef? TextureRefOf(JsonElement el) => Get(el, "texture") switch {
        { ValueKind: JsonValueKind.Number } v => new TextureIndexRef(v.GetInt32()),
        { ValueKind: JsonValueKind.String } v when int.TryParse(v.GetString(), out var i) => new TextureIndexRef(i),
        { ValueKind: JsonValueKind.String } v => new TextureUuidRef(v.GetString()!),
        _ => null,
    };

    private static BbFaceDirection? DirectionOf(string name) => name switch {
        "north" => BbFaceDirection.North,
        "east" => BbFaceDirection.East,
        "south" => BbFaceDirection.South,
        "west" => BbFaceDirection.West,
        "up" => BbFaceDirection.Up,
        "down" => BbFaceDirection.Down,
        "front" => BbFaceDirection.Front,
        "back" => BbFaceDirection.Front,
        _ => null,
    };

    private static BbFace[] RectFaces(JsonElement el) {
        if (Get(el, "faces") is not { ValueKind: JsonValueKind.Object } faces)
            return [];
        var result = new List<BbFace>();
        foreach (var prop in faces.EnumerateObject())
        {
            if (DirectionOf(prop.Name) is not { } dir) continue;
            int tint = prop.Value.ValueKind == JsonValueKind.Object && Get(prop.Value, "tint") is { } t
                && t.ValueKind == JsonValueKind.Number ? t.GetInt32() : -1;
            result.Add(new BbFace(dir, UvRectOf(prop.Value), TextureRefOf(prop.Value), tint));
        }
        return [.. result];
    }
}
