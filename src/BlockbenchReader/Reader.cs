namespace BlockbenchReader;

public static class Reader
{
    public static BbModel Load(string path) => BbModelReader.Load(path);
    public static BbModel Load(Stream stream) => BbModelReader.Load(stream);
    public static BbModel Parse(string json) => BbModelReader.Parse(json);
}
