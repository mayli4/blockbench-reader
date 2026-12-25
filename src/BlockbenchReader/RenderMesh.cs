namespace BlockbenchReader;

public readonly record struct BbRenderVertex(Vec3 Position, Vec2 Uv, Vec3 Normal, int Tint);

public sealed record BbRenderChunk(
    string ElementUuid,
    string ElementName,
    int TextureIndex,
    string? TextureUuid,
    BbRenderVertex[] Vertices,
    int[] Indices
);

public sealed record BbRenderMesh(BbRenderChunk[] Chunks)
{
    public int VertexCount => Chunks.Sum(c => c.Vertices.Length);
    public int IndexCount => Chunks.Sum(c => c.Indices.Length);
    public Vec3 BoundsMin => Chunks.SelectMany(c => c.Vertices).DefaultIfEmpty(default)
        .Aggregate(new Vec3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity),
            (m, v) => new Vec3(MathF.Min(m.X, v.Position.X), MathF.Min(m.Y, v.Position.Y), MathF.Min(m.Z, v.Position.Z)));
    public Vec3 BoundsMax => Chunks.SelectMany(c => c.Vertices).DefaultIfEmpty(default)
        .Aggregate(new Vec3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity),
            (m, v) => new Vec3(MathF.Max(m.X, v.Position.X), MathF.Max(m.Y, v.Position.Y), MathF.Max(m.Z, v.Position.Z)));
}

public static class BbFlattener
{
    public static BbRenderMesh Flatten(BbModel model, BbFlattenOptions? options = null)
    {
        var ctx = new Context(model, options ?? BbFlattenOptions.Default);
        foreach (var node in model.Outliner)
            ctx.Walk(node, BbTransform.Identity);
        ctx.FlushOrphans();
        return new BbRenderMesh(ctx.Chunks.ToArray());
    }

    private sealed class Context(BbModel model, BbFlattenOptions options)
    {
        public readonly List<BbRenderChunk> Chunks = [];
        private readonly Dictionary<string, BbElement> elements = model.Elements.ToDictionary(e => e.Uuid);
        private readonly Dictionary<string, BbGroup> groups = model.Groups.ToDictionary(g => g.Uuid);
        private readonly HashSet<string> visitedElements = [];
        private readonly HashSet<string> visitedGroups = [];

        private readonly List<BbRenderVertex> verts = [];
        private readonly List<int> indices = [];
        private string? curElement;
        private int curTexIndex = -2;
        private string? curTexUuid;

        public void Walk(BbOutlinerNode node, BbTransform parent)
        {
            switch (node)
            {
                case OutlinerElementReference(var uuid):
                    EmitElement(uuid, parent);
                    break;
                case OutlinerNode(var uuid, _, var children):
                    if (groups.TryGetValue(uuid, out var group))
                    {
                        var local = BbTransform.AboutPivot(group.Origin, group.Rotation);
                        var t = parent.Compose(local);
                        if (visitedGroups.Add(uuid))
                        {
                            if (children.Length > 0)
                                foreach (var child in children) Walk(child, t);
                            else
                                foreach (var childUuid in group.ChildUuids) WalkUuid(childUuid, t);
                        }
                    }
                    else
                    {
                        foreach (var child in children) Walk(child, parent);
                    }
                    break;
            }
        }

        private void WalkUuid(string uuid, BbTransform parent)
        {
            if (elements.ContainsKey(uuid)) EmitElement(uuid, parent);
            else if (groups.TryGetValue(uuid, out var group))
            {
                var t = parent.Compose(BbTransform.AboutPivot(group.Origin, group.Rotation));
                if (visitedGroups.Add(uuid))
                    foreach (var c in group.ChildUuids) WalkUuid(c, t);
            }
        }

        public void FlushOrphans()
        {
            var grouped = new HashSet<string>();
            void CollectGroup(BbGroup g)
            {
                foreach (var c in g.ChildUuids)
                {
                    grouped.Add(c);
                    if (groups.TryGetValue(c, out var child)) CollectGroup(child);
                }
            }
            foreach (var g in model.Groups) CollectGroup(g);
            foreach (var e in model.Elements)
                if (!visitedElements.Contains(e.Uuid) && !grouped.Contains(e.Uuid))
                    EmitElement(e.Uuid, BbTransform.Identity);
        }

        private void EmitElement(string uuid, BbTransform parent)
        {
            if (!visitedElements.Add(uuid) || !elements.TryGetValue(uuid, out var element))
                return;

            var local = element.Rotation == Vec3.Zero
                ? parent
                : parent.Compose(BbTransform.AboutPivot(element.Origin, element.Rotation));

            switch (element)
            {
                case BbCube cube: EmitCube(cube, local); break;
                case BbMesh mesh: EmitMesh(mesh, local); break;
                case BbBillboard billboard when options.IncludeBillboards: EmitBillboard(billboard, local); break;
            }
        }

        private void Begin(string elementUuid, int texIndex, string? texUuid)
        {
            if (curElement == elementUuid && curTexIndex == texIndex && curTexUuid == texUuid) return;
            Flush();
            curElement = elementUuid; curTexIndex = texIndex; curTexUuid = texUuid;
        }

        private void Flush()
        {
            if (curElement is null || verts.Count == 0) { verts.Clear(); indices.Clear(); return; }
            var el = elements[curElement];
            Chunks.Add(new BbRenderChunk(curElement, el.Name, curTexIndex, curTexUuid,
                verts.ToArray(), indices.ToArray()));
            verts.Clear(); indices.Clear();
        }

        private int AddQuad(BbRenderVertex tl, BbRenderVertex bl, BbRenderVertex br, BbRenderVertex tr)
        {
            int b = verts.Count;
            verts.AddRange([tl, bl, br, tr]);
            indices.AddRange([b, b + 1, b + 2, b, b + 2, b + 3]);
            return b;
        }

        private (int Index, string? Uuid, int UvW, int UvH) Resolve(BbTextureRef? texRef)
        {
            int uvW = model.Resolution.Width > 0 ? model.Resolution.Width : 16;
            int uvH = model.Resolution.Height > 0 ? model.Resolution.Height : 16;
            switch (texRef)
            {
                case TextureIndexRef(var i) when i >= 0 && i < model.Textures.Length:
                    return (i, model.Textures[i].Uuid, model.Textures[i].EffectiveUvWidth, model.Textures[i].EffectiveUvHeight);
                case TextureIndexRef(var i):
                    return (i, null, uvW, uvH);
                case TextureUuidRef(var uuid):
                    int idx = Array.FindIndex(model.Textures, t => t.Uuid == uuid);
                    return idx >= 0
                        ? (idx, uuid, model.Textures[idx].EffectiveUvWidth, model.Textures[idx].EffectiveUvHeight)
                        : (-1, uuid, uvW, uvH);
                default:
                    return (-1, null, uvW, uvH);
            }
        }

        private void EmitCube(BbCube cube, BbTransform t)
        {
            float x1 = MathF.Min(cube.From.X, cube.To.X), x2 = MathF.Max(cube.From.X, cube.To.X);
            float y1 = MathF.Min(cube.From.Y, cube.To.Y), y2 = MathF.Max(cube.From.Y, cube.To.Y);
            float z1 = MathF.Min(cube.From.Z, cube.To.Z), z2 = MathF.Max(cube.From.Z, cube.To.Z);

            Vec3 P(float x, float y, float z) => t.ApplyPoint(new Vec3(x, y, z));
            Vec3 N(Vec3 n) => t.ApplyDirection(n).Normalized();

            foreach (var face in cube.Faces)
            {
                (Vec3 Normal, Vec3 TL, Vec3 TR, Vec3 BR, Vec3 BL) = face.Direction switch
                {
                    BbFaceDirection.North => (new(0, 0, -1), P(x2, y2, z1), P(x1, y2, z1), P(x1, y1, z1), P(x2, y1, z1)),
                    BbFaceDirection.South => (new(0, 0, 1),  P(x1, y2, z2), P(x2, y2, z2), P(x2, y1, z2), P(x1, y1, z2)),
                    BbFaceDirection.East  => (new(1, 0, 0),  P(x2, y2, z2), P(x2, y2, z1), P(x2, y1, z1), P(x2, y1, z2)),
                    BbFaceDirection.West  => (new(-1, 0, 0), P(x1, y2, z1), P(x1, y2, z2), P(x1, y1, z2), P(x1, y1, z1)),
                    BbFaceDirection.Up    => (new(0, 1, 0),  P(x1, y2, z1), P(x2, y2, z1), P(x2, y2, z2), P(x1, y2, z2)),
                    BbFaceDirection.Down  => (new(0, -1, 0), P(x1, y1, z2), P(x2, y1, z2), P(x2, y1, z1), P(x1, y1, z1)),
                    _ => (Vec3.Zero, Vec3.Zero, Vec3.Zero, Vec3.Zero, Vec3.Zero),
                };
                if (face.Direction == BbFaceDirection.Front) continue;

                var (texIndex, texUuid, uvW, uvH) = Resolve(face.Texture);
                Begin(cube.Uuid, texIndex, texUuid);
                var n = N(Normal);
                UvRect uv = face.Uv ?? new UvRect(0, 0, uvW, uvH);
                Vec2 U(Vec2 p) => new(p.X / uvW, p.Y / uvH);

                AddQuad(
                    new BbRenderVertex(TL, U(uv.TopLeft), n, face.Tint),
                    new BbRenderVertex(BL, U(uv.BottomLeft), n, face.Tint),
                    new BbRenderVertex(BR, U(uv.BottomRight), n, face.Tint),
                    new BbRenderVertex(TR, U(uv.TopRight), n, face.Tint));
            }
            Flush();
        }

        private void EmitMesh(BbMesh mesh, BbTransform t)
        {
            var byKey = mesh.Vertices.ToDictionary(v => v.Key, v => v.Position);
            foreach (var face in mesh.Faces)
            {
                if (face.VertexKeys.Length < 3) continue;
                var (texIndex, texUuid, uvW, uvH) = Resolve(face.Texture);
                Begin(mesh.Uuid, texIndex, texUuid);

                var uvByKey = face.Uvs.ToDictionary(u => u.VertexKey, u => u.Uv);
                var pts = face.VertexKeys.Select(k => t.ApplyPoint(byKey[k])).ToArray();

                var n = Vec3.Zero;
                for (int i = 0; i < pts.Length; i++)
                {
                    var a = pts[i]; var b = pts[(i + 1) % pts.Length];
                    n += new Vec3((a.Y - b.Y) * (a.Z + b.Z), (a.Z - b.Z) * (a.X + b.X), (a.X - b.X) * (a.Y + b.Y));
                }
                n = n.Normalized();

                int baseIndex = verts.Count;
                for (int i = 0; i < pts.Length; i++)
                {
                    var key = face.VertexKeys[i];
                    var uv = uvByKey.TryGetValue(key, out var p) ? new Vec2(p.X / uvW, p.Y / uvH) : Vec2.Zero;
                    verts.Add(new BbRenderVertex(pts[i], uv, n, face.Tint));
                }
                for (int i = 1; i + 1 < pts.Length; i++)
                    indices.AddRange([baseIndex, baseIndex + i, baseIndex + i + 1]);
            }
            Flush();
        }

        private void EmitBillboard(BbBillboard billboard, BbTransform t)
        {
            float hw = billboard.Size.X / 2f, hh = billboard.Size.Y / 2f;
            var c = t.ApplyPoint(billboard.Position);
            var n = t.ApplyDirection(new Vec3(0, 0, 1)).Normalized();

            foreach (var face in billboard.Faces)
            {
                var (texIndex, texUuid, uvW, uvH) = Resolve(face.Texture);
                Begin(billboard.Uuid, texIndex, texUuid);
                UvRect uv = face.Uv ?? new UvRect(0, 0, uvW, uvH);
                Vec2 U(Vec2 p) => new(p.X / uvW, p.Y / uvH);
                Vec3 P(float x, float y) => c + t.ApplyDirection(new Vec3(x, y, 0));

                AddQuad(
                    new BbRenderVertex(P(-hw, hh), U(uv.TopLeft), n, face.Tint),
                    new BbRenderVertex(P(-hw, -hh), U(uv.BottomLeft), n, face.Tint),
                    new BbRenderVertex(P(hw, -hh), U(uv.BottomRight), n, face.Tint),
                    new BbRenderVertex(P(hw, hh), U(uv.TopRight), n, face.Tint));
            }
            Flush();
        }
    }
}
