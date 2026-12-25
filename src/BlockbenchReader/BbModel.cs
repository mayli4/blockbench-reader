namespace BlockbenchReader;

public sealed record BbModel(
    BbMeta Meta,
    string Name,
    string? ModelIdentifier,
    BbResolution Resolution,
    BbElement[] Elements,
    BbGroup[] Groups,
    BbOutlinerNode[] Outliner,
    BbTexture[] Textures
)
{
    public BbElement? ElementByUuid(string uuid) => Elements.FirstOrDefault(e => e.Uuid == uuid);
    public BbTexture? TextureByUuid(string uuid) => Textures.FirstOrDefault(t => t.Uuid == uuid);
    
    public BbRenderMesh Flatten(BbFlattenOptions? options = null) =>
        BbFlattener.Flatten(this, options ?? BbFlattenOptions.Default);
}

public sealed record BbMeta(string FormatVersion, string ModelFormat, bool BoxUv);

public sealed record BbTexture(
    string Uuid,
    string Name,
    string Id,
    string RelativePath,
    int Width,
    int Height,
    int UvWidth,
    int UvHeight,
    bool Visible,
    bool Particle,
    byte[]? EmbeddedImageData
)
{
    public int EffectiveUvWidth => UvWidth > 0 ? UvWidth : Width;
    public int EffectiveUvHeight => UvHeight > 0 ? UvHeight : Height;
}

public sealed record BbGroup(
    string Uuid,
    string Name,
    Vec3 Origin,
    Vec3 Rotation,
    string[] ChildUuids
);

public abstract record BbOutlinerNode(string Uuid);

public sealed record OutlinerElementReference(string Uuid) : BbOutlinerNode(Uuid);

public sealed record OutlinerNode(
    string Uuid,
    bool IsOpen,
    BbOutlinerNode[] Children
) : BbOutlinerNode(Uuid);

public abstract record BbTextureRef;

public sealed record TextureIndexRef(int Index) : BbTextureRef;
public sealed record TextureUuidRef(string Uuid) : BbTextureRef;

public enum BbFaceDirection { North, East, South, West, Up, Down, Front }

public readonly record struct BbFlattenOptions(bool IncludeBillboards = true)
{
    public static BbFlattenOptions Default => new(true);
}
