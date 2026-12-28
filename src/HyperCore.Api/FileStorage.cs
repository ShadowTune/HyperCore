// Images are kept as files; the database holds only job information.
// The interface lets cloud storage replace the local disk later.
public interface IFileStorage
{
    Task SaveAsync(Guid jobId, string name, byte[] data);
    Stream? Open(Guid jobId, string name);
    void Delete(Guid jobId);
}

public class LocalFileStorage(string root) : IFileStorage
{
    // Paths are built from a Guid and fixed names, never from client text, so "../" attacks cannot work.
    private string PathFor(Guid jobId, string name) => Path.Combine(root, jobId.ToString("N"), name);

    public async Task SaveAsync(Guid jobId, string name, byte[] data)
    {
        var path = PathFor(jobId, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        // Write to a temporary file, then rename: readers never see a half-written image.
        var temporary = path + "." + Guid.NewGuid().ToString("N");
        await File.WriteAllBytesAsync(temporary, data);
        File.Move(temporary, path, overwrite: true);
    }

    public Stream? Open(Guid jobId, string name) =>
        File.Exists(PathFor(jobId, name)) ? File.OpenRead(PathFor(jobId, name)) : null;

    public void Delete(Guid jobId)
    {
        var folder = Path.Combine(root, jobId.ToString("N"));
        if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
    }
}
