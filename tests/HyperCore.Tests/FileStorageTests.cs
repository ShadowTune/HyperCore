using Xunit;

public class FileStorageTests
{
    [Fact]
    public async Task Deleting_a_job_removes_its_files_and_leaves_others()
    {
        var root = Directory.CreateTempSubdirectory("hypercore-test-").FullName;
        try
        {
            var storage = new LocalFileStorage(root);
            Guid old = Guid.NewGuid(), kept = Guid.NewGuid();
            await storage.SaveAsync(old, "input", [1, 2, 3]);
            await storage.SaveAsync(kept, "input", [4, 5, 6]);

            storage.Delete(old);
            storage.Delete(old);   // deleting twice must be harmless

            Assert.Null(storage.Open(old, "input"));
            using var stream = storage.Open(kept, "input");
            Assert.NotNull(stream);
        }
        finally { Directory.Delete(root, recursive: true); }
    }
}
