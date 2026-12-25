using System.Text.Json;

namespace BlockbenchReader;

public abstract record BbElement(
    string Uuid,
    string Name,
    Vec3 Origin,
    Vec3 Rotation,
    int Color,
    bool Export
);

public sealed record BbCube(
    string Uuid,
    string Name,
    Vec3 Origin,
    Vec3 Rotation,
    int Color,
    bool Export,
    Vec3 From,
    Vec3 To,
    BbFace[] Faces,
    float Inflate,
    bool Shade
) : BbElement(Uuid, Name, Origin, Rotation, Color, Export);

public sealed record BbMesh(
    string Uuid,
    string Name,
    Vec3 Origin,
    Vec3 Rotation,
    int Color,
    bool Export,
    BbVertex[] Vertices,
    BbMeshFace[] Faces,
    string Shading
) : BbElement(Uuid, Name, Origin, Rotation, Color, Export);

public sealed record BbVertex(string Key, Vec3 Position);

public sealed record BbMeshFace(
    string Id,
    string[] VertexKeys,
    BbMeshUv[] Uvs,
    BbTextureRef? Texture,
    int Tint
);

public readonly record struct BbMeshUv(string VertexKey, Vec2 Uv);

public sealed record BbBillboard(
    string Uuid,
    string Name,
    Vec3 Origin,
    Vec3 Rotation,
    int Color,
    bool Export,
    Vec3 Position,
    Vec2 Size,
    Vec2 Offset,
    BbFace[] Faces,
    string FacingMode
) : BbElement(Uuid, Name, Origin, Rotation, Color, Export);

public sealed record BbBoundingBox(
    string Uuid,
    string Name,
    Vec3 Origin,
    Vec3 Rotation,
    int Color,
    bool Export,
    Vec3 From,
    Vec3 To
) : BbElement(Uuid, Name, Origin, Rotation, Color, Export);

public sealed record BbArmatureBone(
    string Uuid,
    string Name,
    Vec3 Origin,
    Vec3 Rotation,
    int Color,
    bool Export,
    float Length,
    float Width,
    BbVertexWeight[] VertexWeights
) : BbElement(Uuid, Name, Origin, Rotation, Color, Export);

public readonly record struct BbVertexWeight(string VertexKey, float Weight);

public sealed record BbUnknownElement(
    string Uuid,
    string Name,
    Vec3 Origin,
    Vec3 Rotation,
    int Color,
    bool Export,
    string Type,
    JsonElement Raw
) : BbElement(Uuid, Name, Origin, Rotation, Color, Export);

public sealed record BbFace(
    BbFaceDirection Direction,
    UvRect? Uv,
    BbTextureRef? Texture,
    int Tint
);
