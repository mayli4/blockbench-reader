using BlockbenchReader;

string path = args.Length > 0 ? args[0]
    : File.Exists("sample.bbmodel") ? "sample.bbmodel"
    : Path.Combine(AppContext.BaseDirectory, "sample.bbmodel");

var model = BbModelReader.Load(path);
Console.WriteLine($"Model '{model.Name}' ({model.ModelIdentifier}) format={model.Meta.FormatVersion}/{model.Meta.ModelFormat} resolution={model.Resolution.Width}x{model.Resolution.Height}");
Console.WriteLine($"Elements: {model.Elements.Length}, Groups: {model.Groups.Length}, Textures: {model.Textures.Length}");

foreach (var e in model.Elements)
    Console.WriteLine($"  {e.GetType().Name,-18} {e.Name,-14} uuid={e.Uuid}");

foreach (var t in model.Textures)
    Console.WriteLine($"Texture '{t.Name}' {t.Width}x{t.Height} uv={t.EffectiveUvWidth}x{t.EffectiveUvHeight} embeddedBytes={t.EmbeddedImageData?.Length ?? 0}");

if (model.ElementByUuid(model.Elements.OfType<BbMesh>().First().Uuid) is BbMesh mesh)
    Console.WriteLine($"Mesh '{mesh.Name}': {mesh.Vertices.Length} vertices, {mesh.Faces.Length} faces");
if (model.ElementByUuid(model.Elements.OfType<BbCube>().First().Uuid) is BbCube cube)
    Console.WriteLine($"Cube '{cube.Name}': from={cube.From} to={cube.To} faces={cube.Faces.Length}");

var render = model.Flatten();
Console.WriteLine($"\nFlattened: {render.Chunks.Length} chunks, {render.VertexCount} vertices, {render.IndexCount} indices");
Console.WriteLine($"Bounds: min={render.BoundsMin} max={render.BoundsMax}");

foreach (var chunk in render.Chunks)
{
    Console.WriteLine($"  chunk element={chunk.ElementName} textureIndex={chunk.TextureIndex} textureUuid={chunk.TextureUuid} verts={chunk.Vertices.Length} indices={chunk.Indices.Length}");
    for (int i = 0; i < Math.Min(2, chunk.Vertices.Length); i++)
    {
        var v = chunk.Vertices[i];
        Console.WriteLine($"      v{i}: pos={v.Position} uv={v.Uv} normal={v.Normal} tint={v.Tint}");
    }
}
